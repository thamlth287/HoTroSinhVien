using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Programs;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Import;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Programs;

public interface IProgramImportService
{
    Task<ProgramImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default);
}

/// <summary>Nhập file kế hoạch giảng dạy (mỗi sheet một chương trình).
/// Ghép môn: có mã -> theo mã; mã chưa có trong danh mục mà có đúng 1 môn CHƯA MÃ cùng tên -> điền mã cho môn đó;
/// không ghi mã -> chỉ ghép với môn chưa mã cùng tên (không ghép với môn đã có mã của ngành khác).
/// Một mã ghi cho nhiều tên chỉ khác số cuối (Giáo dục thể chất 1..4) -> một môn, TC = tổng, đặt ở học kỳ đầu tiên.
/// Chương trình đã có (trùng tên sheet) -> thay toàn bộ môn và nhóm; chương trình không có trong file giữ nguyên.
/// Còn lỗi thì không lưu gì.</summary>
public class ProgramImportService : IProgramImportService
{
    public const int MaxRows = 2000;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProgramImportService> _logger;

    public ProgramImportService(AppDbContext db, TimeProvider timeProvider, ILogger<ProgramImportService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ProgramImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default)
    {
        var sheets = await ExcelTableReader.ReadAllSheetsAsync(file, MaxRows, cancellationToken);
        var parsed = ProgramSheetParser.Parse(sheets);
        if (parsed.Programs.Count == 0)
        {
            throw new BusinessRuleException(
                "Không có sheet nào có đủ các cột Học kỳ, Mã HP, Tên học phần, Số TC, Loại. Hãy dùng file Kế hoạch giảng dạy theo kỳ.");
        }

        var errors = parsed.Errors;
        var warnings = parsed.Warnings;
        var now = _timeProvider.GetVietnamNow();

        // 1. Một mã - một môn trong toàn file
        var merged = CheckCodes(parsed.Programs, errors, warnings);

        // 2. Ghép với danh mục
        var catalog = await _db.Courses.ToListAsync(cancellationToken);
        var byCode = catalog.Where(c => c.Code != null).ToDictionary(c => c.Code!, StringComparer.OrdinalIgnoreCase);
        var codedByName = catalog.Where(c => c.Code != null).ToLookup(c => CourseRules.NameKey(c.Name));
        var uncodedByName = catalog.Where(c => c.Code == null).GroupBy(c => CourseRules.NameKey(c.Name)).ToDictionary(g => g.Key, g => g.ToList());
        var createdUncoded = new Dictionary<string, Course>();
        var coursesCreated = new List<ProgramImportCourse>();
        var codesFilled = new List<string>();
        var nameWarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Course Resolve(ProgramSheetParser.Program program, ProgramSheetParser.Entry entry)
        {
            var name = entry.Code is not null && merged.TryGetValue(entry.Code, out var m) ? m.Name : entry.Name;
            var credits = entry.Code is not null && merged.TryGetValue(entry.Code, out var m2) ? m2.Credits : entry.Credits;
            var key = CourseRules.NameKey(name);

            if (entry.Code is null)
            {
                if (createdUncoded.TryGetValue(key, out var made)) return made;
                if (uncodedByName.TryGetValue(key, out var list))
                {
                    if (list.Count > 1)
                    {
                        warnings.Add(new ProgramImportIssue(program.Sheet, entry.Row, $"Danh mục có {list.Count} môn \"{name}\" chưa có mã, dùng môn đầu tiên."));
                    }
                    FillCredits(list[0], credits);
                    return list[0];
                }
                var course = NewCourse(null, name, credits);
                createdUncoded[key] = course;
                return course;
            }

            if (byCode.TryGetValue(entry.Code, out var existing))
            {
                if (CourseRules.NameKey(existing.Name) != key && nameWarned.Add(entry.Code))
                {
                    warnings.Add(new ProgramImportIssue(program.Sheet, entry.Row,
                        $"Mã {entry.Code}: file ghi \"{name}\", danh mục ghi \"{existing.Name}\". Giữ tên trong danh mục."));
                }
                if (existing.Credits is not null && credits is not null && existing.Credits != credits && nameWarned.Add("TC:" + entry.Code))
                {
                    warnings.Add(new ProgramImportIssue(program.Sheet, entry.Row,
                        $"Mã {entry.Code}: file ghi {credits} TC, danh mục ghi {existing.Credits} TC. Giữ theo danh mục."));
                }
                FillCredits(existing, credits);
                return existing;
            }

            // Danh mục có đúng 1 môn chưa mã cùng tên -> điền mã
            if (uncodedByName.TryGetValue(key, out var uncoded) && uncoded.Count == 1)
            {
                var course = uncoded[0];
                uncodedByName.Remove(key);
                course.Code = entry.Code;
                course.UpdatedAt = now;
                FillCredits(course, credits);
                byCode[entry.Code] = course;
                codesFilled.Add($"{entry.Code} - {course.Name}");
                return course;
            }

            var created = NewCourse(entry.Code, name, credits);
            byCode[entry.Code] = created;
            var sameName = codedByName[key].ToList();
            if (sameName.Count > 0)
            {
                warnings.Add(new ProgramImportIssue(program.Sheet, entry.Row,
                    $"Thêm môn mới {entry.Code} - {name}, nhưng danh mục đã có môn cùng tên mã {string.Join(", ", sameName.Select(c => c.Code))}. Nếu là một môn, hãy gộp ở trang Môn học."));
            }
            return created;
        }

        void FillCredits(Course course, byte? credits)
        {
            if (course.Credits is null && credits is not null)
            {
                course.Credits = credits;
                course.UpdatedAt = now;
            }
        }

        Course NewCourse(string? code, string name, byte? credits)
        {
            var course = new Course
            {
                Code = code,
                Name = name,
                Credits = credits,
                CountsTowardGpa = !GradeRules.LooksNonGpa(name),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Courses.Add(course);
            coursesCreated.Add(new ProgramImportCourse(code, name, credits));
            return course;
        }

        // 3. Dựng chương trình
        var existingPrograms = await _db.TrainingPrograms.ToDictionaryAsync(p => p.Name, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var built = new List<(ProgramSheetParser.Program Parsed, TrainingProgram Entity, List<ElectiveGroup> Groups, List<ProgramCourse> Courses)>();
        var summaries = new List<ProgramImportSummary>();

        foreach (var program in parsed.Programs)
        {
            var groups = program.Groups.ToDictionary(g => g, g => new ElectiveGroup
            {
                SemesterNo = g.SemesterNo,
                Title = g.Title,
                GroupCode = g.GroupCode,
                CreditsRequired = g.CreditsRequired,
                Note = g.Note
            });

            var rows = new List<ProgramCourse>();
            var seen = new Dictionary<(Course, string?), int>();
            foreach (var entry in program.Entries)
            {
                var course = Resolve(program, entry);
                if (seen.TryGetValue((course, entry.Track), out var firstRow))
                {
                    if (entry.Code is not null && merged.ContainsKey(entry.Code))
                    {
                        continue; // GDTC 2, 3, 4: đã gộp vào dòng đầu
                    }
                    errors.Add(new ProgramImportIssue(program.Sheet, entry.Row, $"Môn \"{entry.Name}\" đã có ở dòng {firstRow} của chương trình này."));
                    continue;
                }
                seen[(course, entry.Track)] = entry.Row;
                rows.Add(new ProgramCourse
                {
                    Course = course,
                    SemesterNo = entry.SemesterNo,
                    Requirement = entry.Group is null ? ProgramRules.Requirements.Required : ProgramRules.Requirements.Elective,
                    Group = entry.Group is null ? null : groups[entry.Group],
                    Track = entry.Track,
                    SortOrder = (short)entry.Row
                });
            }

            var entity = existingPrograms.GetValueOrDefault(program.Name)
                         ?? new TrainingProgram { Name = program.Name, CreatedAt = now };
            built.Add((program, entity, groups.Values.ToList(), rows));

            var required = rows.Where(r => r.Group is null).ToList();
            var total = required.Where(r => r.Track is null or ProgramRules.Tracks.Thesis).Sum(r => r.Course.Credits ?? 0)
                        + groups.Values.Sum(g => g.CreditsRequired);
            summaries.Add(new ProgramImportSummary(program.Sheet, program.Name, entity.ProgramId == 0 ? "CREATE" : "REPLACE",
                required.Count, groups.Count, rows.Count - required.Count, total));
        }

        var saved = false;
        if (!dryRun && errors.Count == 0)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            foreach (var (program, entity, groups, rows) in built)
            {
                if (entity.ProgramId != 0)
                {
                    // Thay toàn bộ: xoá môn trước (FK group_id NO ACTION), rồi nhóm
                    await _db.ProgramCourses.Where(pc => pc.ProgramId == entity.ProgramId).ExecuteDeleteAsync(cancellationToken);
                    await _db.ElectiveGroups.Where(g => g.ProgramId == entity.ProgramId).ExecuteDeleteAsync(cancellationToken);
                }
                else
                {
                    _db.TrainingPrograms.Add(entity);
                }
                entity.Note = program.Note;
                entity.UpdatedAt = now;
                foreach (var group in groups) { group.Program = entity; _db.ElectiveGroups.Add(group); }
                foreach (var row in rows) { row.Program = entity; _db.ProgramCourses.Add(row); }
            }

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw new ConflictException("Có môn hoặc chương trình vừa được người khác thêm cùng lúc. Hãy nhập lại.");
            }
            await transaction.CommitAsync(cancellationToken);
            saved = true;
            _logger.LogInformation("Admin {ActorId} nhập kế hoạch giảng dạy: {Programs} chương trình, {Created} môn mới, {Filled} môn được điền mã",
                actorId, built.Count, coursesCreated.Count, codesFilled.Count);
        }

        return new ProgramImportResponse(saved, summaries, coursesCreated, codesFilled,
            warnings.OrderBy(w => w.Sheet).ThenBy(w => w.Row).ToList(),
            errors.OrderBy(e => e.Sheet).ThenBy(e => e.Row).ToList(),
            parsed.Skipped);
    }

    /// <summary>Mã ghi cho tên khác nhau: chỉ khác số cuối -> gộp (trả về tên gốc + tổng TC trong sheet đầu tiên); khác hẳn -> lỗi.</summary>
    public static Dictionary<string, (string Name, byte? Credits)> CheckCodes(
        IReadOnlyList<ProgramSheetParser.Program> programs, List<ProgramImportIssue> errors, List<ProgramImportIssue> warnings)
    {
        var merged = new Dictionary<string, (string, byte?)>(StringComparer.OrdinalIgnoreCase);
        var uses = programs
            .SelectMany(p => p.Entries.Where(e => e.Code is not null).Select(e => (Program: p, Entry: e)))
            .GroupBy(x => x.Entry.Code!, StringComparer.OrdinalIgnoreCase);

        foreach (var use in uses)
        {
            var names = use.Select(x => CourseRules.NameKey(x.Entry.Name)).Distinct().ToList();
            if (names.Count == 1) continue;

            var bases = use.Select(x => CourseRules.NameKey(ProgramSheetParser.BaseName(x.Entry.Name))).Distinct().ToList();
            var first = use.First();
            if (bases.Count == 1)
            {
                var inFirstSheet = use.Where(x => x.Program == first.Program).ToList();
                var sum = inFirstSheet.Sum(x => x.Entry.Credits ?? 0);
                byte? credits = sum is >= CourseRules.MinCredits and <= CourseRules.MaxCredits ? (byte)sum : first.Entry.Credits;
                var baseName = ProgramSheetParser.BaseName(first.Entry.Name);
                merged[use.Key] = (baseName, credits);
                warnings.Add(new ProgramImportIssue(first.Program.Sheet, first.Entry.Row,
                    $"Mã {use.Key} ghi cho {string.Join(", ", use.Select(x => x.Entry.Name).Distinct())}: gộp thành một môn \"{baseName}\" ({credits} TC), đặt ở học kỳ {first.Entry.SemesterNo}."));
                continue;
            }

            foreach (var x in use.Where(x => CourseRules.NameKey(x.Entry.Name) != CourseRules.NameKey(first.Entry.Name)))
            {
                errors.Add(new ProgramImportIssue(x.Program.Sheet, x.Entry.Row,
                    $"Mã {use.Key} dùng cho hai môn khác nhau: \"{first.Entry.Name}\" (sheet {first.Program.Sheet}, dòng {first.Entry.Row}) và \"{x.Entry.Name}\"."));
            }
        }
        return merged;
    }
}
