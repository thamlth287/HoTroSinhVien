using System.Globalization;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Import;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

/// <summary>
/// Đọc file "Lịch học toàn khóa" của phòng Đào tạo KMA (VD TKB-ACD-K1-26.27.xls):
/// - Tiêu đề: "... HỌC KỲ 1 NĂM HỌC 2026_2027" -> học kỳ 2026_2027_1 (phải có sẵn trong hệ thống).
/// - Mỗi sheet là một nhóm khóa (AT21-CT9-DT8...) -> cohort_group.
/// - Cột: TT | Mã HP | Số TC | LL | Lớp học phần | Hình thức học | ST/tuần | Thứ | Tiết học | Phòng học | Ngày BĐ | Ngày KT | Giáo Viên.
/// - Một lớp chiếm nhiều dòng: dòng có Mã HP mở lớp mới; dòng có Ngày BĐ mở khoảng ngày mới; dòng có Thứ là một buổi.
/// Ngày -> tuần: tuần = (ngày - ngày đầu học kỳ) / 7 + 1. Các buổi giống nhau ở các tuần liền nhau được gộp.
/// Lớp đã có (cùng học kỳ + tên lớp) -> cập nhật và thay toàn bộ buổi học; chưa có -> thêm. Không xoá lớp nào.
/// Mã HP chưa có trong danh mục -> thêm môn (tên tách từ tên lớp, VD "Kiến trúc máy tính-1-26 (A21C901)" -> "Kiến trúc máy tính").
/// Còn 1 lỗi thì không lưu gì.
/// </summary>
public partial class SectionImportService : ISectionImportService
{
    private const int MaxRowsPerSheet = 3000;
    private const int HeaderSearchRows = 10;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SectionImportService> _logger;

    public SectionImportService(AppDbContext db, TimeProvider timeProvider, ILogger<SectionImportService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    [GeneratedRegex(@"HỌC\s*KỲ\s*(\d)\s*NĂM\s*HỌC\s*(\d{4})\s*[_-]\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^\s*(\d{1,2})\s*-\s*>\s*(\d{1,2})\s*$")]
    private static partial Regex PeriodRegex();

    /// <summary>"Kiến trúc máy tính-1-26 (A21C901)" -> "Kiến trúc máy tính".</summary>
    [GeneratedRegex(@"^(.*?)-\d+-\d+\s*\(.*\)\s*$")]
    private static partial Regex SectionNameRegex();

    private sealed class Columns
    {
        public int Header;
        public int Code = -1, Credits = -1, Section = -1, Type = -1, Day = -1, Period = -1, Room = -1, From = -1, To = -1, Lecturer = -1;
    }

    private sealed class ParsedSection
    {
        public required string Sheet { get; init; }
        public required int RowNumber { get; init; }
        public required string CourseCode { get; init; }
        public required int? Credits { get; init; }
        public required string SectionCode { get; init; }
        public required string SessionType { get; init; }
        public string? Lecturer { get; set; }
        public List<SectionSession> Sessions { get; } = new();
    }

    public async Task<SectionImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default)
    {
        var sheets = await ExcelTableReader.ReadAllSheetsAsync(file, MaxRowsPerSheet, cancellationToken);
        var errors = new List<SectionImportError>();
        var warnings = new List<string>();

        // ---- 1. Học kỳ từ tiêu đề ----
        var semesterName = sheets
            .SelectMany(s => s.Rows.Take(HeaderSearchRows))
            .SelectMany(r => r)
            .Select(c => c is null ? null : TitleRegex().Match(c))
            .Where(m => m is { Success: true })
            .Select(m => $"{m!.Groups[2].Value}_{m.Groups[3].Value}_{m.Groups[1].Value}")
            .FirstOrDefault()
            ?? throw new BusinessRuleException("Không thấy dòng tiêu đề \"... HỌC KỲ x NĂM HỌC yyyy_yyyy\" để biết học kỳ. Hãy dùng đúng file lịch học toàn khóa của phòng Đào tạo.");

        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.Name == semesterName, cancellationToken)
                       ?? throw new BusinessRuleException($"Chưa có học kỳ {semesterName} ({SemesterRules.DisplayNameOf(semesterName)}). Tạo học kỳ ở trang Học kỳ trước.");
        var weeks = SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate);

        // ---- 2. Đọc từng sheet ----
        var parsed = new List<ParsedSection>();
        var sheetSummaries = new List<SheetSummary>();
        foreach (var sheet in sheets)
        {
            var columns = FindHeader(sheet);
            if (columns is null)
            {
                if (sheet.Rows.Any(r => r.Any(c => c is not null)))
                {
                    warnings.Add($"Bỏ qua sheet \"{sheet.Name}\": không có dòng tiêu đề Mã HP / Lớp học phần / Thứ.");
                }
                continue;
            }

            var before = parsed.Count;
            ParseSheet(sheet, columns, semester.StartDate, weeks, parsed, errors);
            var sheetSections = parsed.Skip(before).ToList();
            sheetSummaries.Add(new SheetSummary(sheet.Name, sheetSections.Count, sheetSections.Sum(p => p.Sessions.Count)));
        }

        if (parsed.Count == 0 && errors.Count == 0)
        {
            throw new BusinessRuleException("File không có lớp học phần nào.");
        }

        // ---- 3. Kiểm tra từng lớp: trùng tên giữa các sheet, số buổi, buổi chồng nhau ----
        var byCode = new Dictionary<string, ParsedSection>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in parsed)
        {
            if (byCode.TryGetValue(p.SectionCode, out var first))
            {
                errors.Add(new SectionImportError(p.Sheet, p.RowNumber,
                    $"Lớp \"{p.SectionCode}\" đã có ở sheet {first.Sheet} dòng {first.RowNumber}."));
                continue;
            }
            byCode[p.SectionCode] = p;

            MergeConsecutiveWeeks(p.Sessions);
            if (p.Sessions.Count == 0)
            {
                errors.Add(new SectionImportError(p.Sheet, p.RowNumber, $"Lớp \"{p.SectionCode}\" không có buổi học nào."));
            }
            else if (p.Sessions.Count > SectionRules.MaxSessions)
            {
                errors.Add(new SectionImportError(p.Sheet, p.RowNumber,
                    $"Lớp \"{p.SectionCode}\" có {p.Sessions.Count} buổi khác nhau, tối đa {SectionRules.MaxSessions}."));
            }

            for (var i = 0; i < p.Sessions.Count; i++)
            {
                for (var j = 0; j < i; j++)
                {
                    if (Overlaps(p.Sessions[i], p.Sessions[j]))
                    {
                        errors.Add(new SectionImportError(p.Sheet, p.RowNumber,
                            $"Lớp \"{p.SectionCode}\": hai buổi {SectionRules.DayName(p.Sessions[i].DayOfWeek)} trùng tiết và tuần."));
                        i = p.Sessions.Count; // một lỗi mỗi lớp là đủ
                        break;
                    }
                }
            }
        }

        // ---- 4. Môn học: thêm môn chưa có, điền tín chỉ còn trống ----
        var codes = byCode.Values.Select(p => p.CourseCode).Distinct().ToList();
        var courses = await _db.Courses.Where(c => codes.Contains(c.Code)).ToDictionaryAsync(c => c.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var coursesCreated = new List<ImportedCourse>();
        var now = _timeProvider.GetVietnamNow();
        foreach (var p in byCode.Values.GroupBy(p => p.CourseCode).Select(g => g.First()))
        {
            if (courses.TryGetValue(p.CourseCode, out var existing))
            {
                if (existing.Credits is null && p.Credits is not null)
                {
                    existing.Credits = (byte)p.Credits;
                    existing.UpdatedAt = now;
                    warnings.Add($"Môn {existing.Code}: điền số tín chỉ {p.Credits} (trước đây chưa có).");
                }
                else if (existing.Credits is not null && p.Credits is not null && existing.Credits != p.Credits)
                {
                    warnings.Add($"Môn {existing.Code}: file ghi {p.Credits} tín chỉ, danh mục đang là {existing.Credits}. Giữ theo danh mục.");
                }
                continue;
            }

            var nameMatch = SectionNameRegex().Match(p.SectionCode);
            var name = CourseRules.NormalizeName(nameMatch.Success ? nameMatch.Groups[1].Value : p.SectionCode);
            if (name.Length > CourseRules.NameMaxLength)
            {
                name = name[..CourseRules.NameMaxLength];
            }

            var course = new Course
            {
                Code = p.CourseCode,
                Name = name,
                Credits = p.Credits is { } c ? (byte)c : null,
                CountsTowardGpa = !GradeRules.LooksNonGpa(name),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Courses.Add(course);
            courses[p.CourseCode] = course;
            coursesCreated.Add(new ImportedCourse(course.Code, course.Name, course.Credits));
        }

        // ---- 5. Lớp học phần: thêm / cập nhật ----
        var existingSections = await _db.CourseSections
            .Include(s => s.Sessions)
            .Where(s => s.SemesterId == semester.SemesterId)
            .ToListAsync(cancellationToken);
        var existingByCode = existingSections.ToDictionary(s => s.SectionCode, StringComparer.OrdinalIgnoreCase);

        int created = 0, updated = 0;
        foreach (var p in byCode.Values)
        {
            if (!existingByCode.TryGetValue(p.SectionCode, out var section))
            {
                section = new CourseSection
                {
                    SemesterId = semester.SemesterId,
                    SectionCode = p.SectionCode,
                    Status = SectionRules.Statuses.Planned,
                    CreatedAt = now
                };
                _db.CourseSections.Add(section);
                created++;
            }
            else
            {
                updated++;
            }

            section.Course = courses[p.CourseCode];
            section.Source = SectionRules.Sources.Admin;   // file của phòng Đào tạo do Admin nhập: lớp thuộc quản lý của Admin
            section.CohortGroup = p.Sheet.Length <= SectionRules.CohortGroupMaxLength ? p.Sheet.ToUpperInvariant() : null;
            if (p.Lecturer is not null)
            {
                section.LecturerName = p.Lecturer; // file để trống giảng viên thì giữ tên Admin đã nhập
            }
            section.UpdatedAt = now;
            section.Sessions.Clear();
            section.Sessions.AddRange(p.Sessions);
        }

        var notInFile = existingSections.Count(s => !byCode.ContainsKey(s.SectionCode));
        if (notInFile > 0)
        {
            warnings.Add($"{notInFile} lớp của học kỳ {semesterName} có trong hệ thống nhưng không có trong file - giữ nguyên, không xoá.");
        }

        // ---- 6. Lưu: một lần SaveChanges = một transaction ----
        var saved = false;
        if (!dryRun && errors.Count == 0)
        {
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw new ConflictException("Có lớp hoặc môn vừa được người khác thêm. Hãy kiểm tra lại rồi nhập lại.");
            }
            saved = true;
            _logger.LogInformation("Admin {ActorId} nhập lịch {Semester}: {Created} lớp mới, {Updated} lớp cập nhật, {Courses} môn mới",
                actorId, semesterName, created, updated, coursesCreated.Count);
        }

        return new SectionImportResponse(saved, semesterName, created, updated,
            byCode.Values.Sum(p => p.Sessions.Count), notInFile, sheetSummaries, coursesCreated, warnings,
            errors.OrderBy(e => e.Sheet).ThenBy(e => e.RowNumber).ToList());
    }

    // ===================== Đọc sheet =====================

    private static Columns? FindHeader(ExcelSheet sheet)
    {
        for (var r = 0; r < Math.Min(HeaderSearchRows, sheet.Rows.Count); r++)
        {
            var h = sheet.Rows[r].Select(ExcelTableReader.NormalizeHeader).ToArray();
            int Find(params string[] names) => Array.FindIndex(h, x => names.Contains(x));

            var cols = new Columns
            {
                Header = r,
                Code = Find("mahp", "mahocphan"),
                Credits = Find("sotc", "sotinchi"),
                Section = Find("lophocphan", "lophp"),
                Type = Find("hinhthuchoc", "hinhthuc"),
                Day = Find("thu"),
                Period = Find("tiethoc", "tiet"),
                Room = Find("phonghoc", "phong"),
                From = Find("ngaybd", "ngaybatdau"),
                To = Find("ngaykt", "ngayketthuc"),
                Lecturer = Find("giaovien", "giangvien")
            };
            if (cols.Code >= 0 && cols.Section >= 0 && cols.Day >= 0 && cols.Period >= 0 && cols.From >= 0 && cols.To >= 0)
            {
                return cols;
            }
        }
        return null;
    }

    private static string? Cell(string?[] row, int col) => col >= 0 && col < row.Length ? row[col] : null;

    private static void ParseSheet(ExcelSheet sheet, Columns c, DateOnly semesterStart, int weeks,
        List<ParsedSection> parsed, List<SectionImportError> errors)
    {
        ParsedSection? current = null;
        (byte From, byte To)? range = null;

        for (var r = c.Header + 1; r < sheet.Rows.Count; r++)
        {
            var row = sheet.Rows[r];
            var rowNumber = r + 1;
            if (row.All(x => x is null))
            {
                continue;
            }

            void Error(string message) => errors.Add(new SectionImportError(sheet.Name, rowNumber, message));

            // Dòng mở lớp mới
            var code = Cell(row, c.Code);
            if (code is not null)
            {
                var sectionCode = Cell(row, c.Section);
                var normalizedCode = CourseRules.NormalizeCode(code);
                if (!Regex.IsMatch(normalizedCode, CourseRules.CodePattern))
                {
                    Error($"Mã HP \"{code}\" không hợp lệ.");
                }
                if (sectionCode is null)
                {
                    Error("Thiếu tên lớp học phần.");
                    current = null;
                    continue;
                }

                int? credits = null;
                var rawCredits = Cell(row, c.Credits);
                if (rawCredits is not null)
                {
                    if (int.TryParse(rawCredits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tc)
                        && tc is >= CourseRules.MinCredits and <= CourseRules.MaxCredits)
                    {
                        credits = tc;
                    }
                    else
                    {
                        Error($"Số TC \"{rawCredits}\" không hợp lệ (1-15).");
                    }
                }

                var name = SectionRules.Normalize(sectionCode);
                if (name.Length > SectionRules.CodeMaxLength)
                {
                    Error("Tên lớp học phần dài quá 150 ký tự.");
                }

                var type = (Cell(row, c.Type) ?? "LT").ToUpperInvariant();
                current = new ParsedSection
                {
                    Sheet = sheet.Name,
                    RowNumber = rowNumber,
                    CourseCode = normalizedCode,
                    Credits = credits,
                    SectionCode = name,
                    SessionType = type == "TH" ? SectionRules.SessionTypes.Practice : SectionRules.SessionTypes.Theory,
                    Lecturer = Truncate(Cell(row, c.Lecturer), SectionRules.LecturerMaxLength)
                };
                parsed.Add(current);
                range = null;
            }

            if (current is null)
            {
                Error("Dòng buổi học nằm trước dòng mở lớp (thiếu Mã HP).");
                continue;
            }

            current.Lecturer ??= Truncate(Cell(row, c.Lecturer), SectionRules.LecturerMaxLength);

            // Dòng mở khoảng ngày mới
            var from = Cell(row, c.From);
            if (from is not null)
            {
                var to = Cell(row, c.To);
                if (!TryParseDate(from, out var fromDate) || to is null || !TryParseDate(to, out var toDate))
                {
                    Error($"Ngày BĐ/KT \"{from}\" - \"{to}\" không đúng dạng dd/MM/yy.");
                    range = null;
                }
                else if (fromDate.DayOfWeek != DayOfWeek.Monday || toDate.DayOfWeek != DayOfWeek.Sunday || toDate < fromDate)
                {
                    Error($"Khoảng ngày {from} - {to} phải từ thứ Hai đến Chủ nhật.");
                    range = null;
                }
                else
                {
                    var w1 = (fromDate.DayNumber - semesterStart.DayNumber) / 7 + 1;
                    var w2 = (toDate.DayNumber - semesterStart.DayNumber) / 7 + 1;
                    if (fromDate < semesterStart || w2 > weeks)
                    {
                        Error($"Khoảng ngày {from} - {to} nằm ngoài học kỳ (tuần {w1}-{w2}, học kỳ có {weeks} tuần).");
                        range = null;
                    }
                    else
                    {
                        range = ((byte)w1, (byte)w2);
                    }
                }
            }

            // Dòng buổi học
            var day = Cell(row, c.Day);
            if (day is null)
            {
                continue;
            }

            if (range is null)
            {
                if (from is null)
                {
                    Error("Buổi học chưa có Ngày BĐ - Ngày KT ở dòng trên.");
                }
                continue;
            }

            byte dayOfWeek;
            if (day.Equals("CN", StringComparison.OrdinalIgnoreCase))
            {
                dayOfWeek = SectionRules.MaxDay;
            }
            else if (byte.TryParse(day, out var d) && d is >= SectionRules.MinDay and <= 7)
            {
                dayOfWeek = d;
            }
            else
            {
                Error($"Thứ \"{day}\" không hợp lệ (2-7 hoặc CN).");
                continue;
            }

            var period = PeriodRegex().Match(Cell(row, c.Period) ?? string.Empty);
            if (!period.Success
                || !byte.TryParse(period.Groups[1].Value, out var p1) || !byte.TryParse(period.Groups[2].Value, out var p2)
                || p1 < SectionRules.MinPeriod || p2 > SectionRules.MaxPeriod || p2 < p1)
            {
                Error($"Tiết học \"{Cell(row, c.Period)}\" không hợp lệ (dạng 1->3, tiết 1-16).");
                continue;
            }

            current.Sessions.Add(new SectionSession
            {
                DayOfWeek = dayOfWeek,
                StartPeriod = p1,
                EndPeriod = p2,
                Room = Truncate(Cell(row, c.Room), SectionRules.RoomMaxLength),
                SessionType = current.SessionType,
                StartWeek = range.Value.From,
                EndWeek = range.Value.To
            });
        }
    }

    /// <summary>File của trường ghi ngày dạng chữ "07/09/26"; nếu Excel tự đổi sang ngày thì ô thành "2026-09-07".</summary>
    private static bool TryParseDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text, ["dd/MM/yy", "d/M/yy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string? Truncate(string? value, int max) =>
        value is null ? null : SectionRules.Normalize(value) is var v && v.Length > max ? v[..max] : SectionRules.Normalize(value);

    /// <summary>Buổi giống nhau (thứ, tiết, phòng, loại) ở các tuần liền nhau -> một buổi. VD tuần 1-4 + tuần 5-8 -> tuần 1-8.</summary>
    internal static void MergeConsecutiveWeeks(List<SectionSession> sessions)
    {
        var ordered = sessions
            .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartPeriod).ThenBy(s => s.EndPeriod)
            .ThenBy(s => s.Room).ThenBy(s => s.StartWeek)
            .ToList();
        var merged = new List<SectionSession>();
        foreach (var s in ordered)
        {
            var last = merged.LastOrDefault();
            if (last is not null && last.DayOfWeek == s.DayOfWeek && last.StartPeriod == s.StartPeriod
                && last.EndPeriod == s.EndPeriod && last.Room == s.Room && last.SessionType == s.SessionType
                && s.StartWeek <= last.EndWeek + 1)
            {
                last.EndWeek = Math.Max(last.EndWeek, s.EndWeek);
            }
            else
            {
                merged.Add(s);
            }
        }
        sessions.Clear();
        sessions.AddRange(merged);
    }

    internal static bool Overlaps(SectionSession a, SectionSession b) =>
        a.DayOfWeek == b.DayOfWeek
        && a.StartPeriod <= b.EndPeriod && b.StartPeriod <= a.EndPeriod
        && a.StartWeek <= b.EndWeek && b.StartWeek <= a.EndWeek;
}
