using System.Security.Cryptography;
using System.Text.Json;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.GradeImport;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Grades.Import;

/// <summary>Quản trị viên nhập điểm chính thức từ file PDF của Khảo thí.</summary>
public interface IGradeImportService
{
    Task<GradeImportDetailResponse> UploadAsync(string adminId, Stream pdf, string fileName, long length, CancellationToken cancellationToken = default);
    Task<List<GradeImportBatchItem>> ListAsync(CancellationToken cancellationToken = default);
    Task<GradeImportDetailResponse> GetAsync(long id, GradeImportRowQuery query, CancellationToken cancellationToken = default);
    Task<GradeImportDetailResponse> RevalidateAsync(long id, CancellationToken cancellationToken = default);
    Task<GradeImportCommitResponse> CommitAsync(string adminId, long id, GradeImportCommitRequest request, CancellationToken cancellationToken = default);
    Task<MessageResponse> DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>SV vừa xác thực email: ghi các dòng điểm đang chờ của SV đó. Trả số dòng đã ghi.</summary>
    Task<int> ApplyWaitingRowsAsync(string studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Viết lại GradeImportService của bản GPA-Nhaphockma (18/11/2026) theo project chính:
/// đọc PDF -> lưu bảng tạm (grade_import_rows) -> QTV xem, kiểm tra lại -> ghi điểm chính thức + nhật ký.
/// Khác bản gốc (người dùng chốt 20/11/2026): dòng của SV chưa có tài khoản KHÔNG chặn cả đợt mà được lưu chờ (WAITING),
/// ghi vào bảng điểm khi SV đó xác thực email; môn chưa có trong danh mục được thêm tự động khi ghi.
/// </summary>
public class GradeImportService : IGradeImportService
{
    private const int MaxRowsInResponse = 500;
    private static readonly JsonSerializerOptions Json = new();

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GradeImportService> _logger;

    public GradeImportService(AppDbContext db, TimeProvider timeProvider, ILogger<GradeImportService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // ===== 1. Tải PDF lên =====

    public async Task<GradeImportDetailResponse> UploadAsync(string adminId, Stream pdf, string fileName, long length,
        CancellationToken cancellationToken = default)
    {
        fileName = Path.GetFileName(fileName);
        if (!fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException("Chỉ nhận file PDF.");
        }

        if (length <= 0 || length > GradeImportRules.MaxFileBytes)
        {
            throw new BusinessRuleException($"File PDF phải nhỏ hơn {GradeImportRules.MaxFileBytes / 1_000_000} MB.");
        }

        using var buffer = new MemoryStream();
        await pdf.CopyToAsync(buffer, cancellationToken);
        var sha = Convert.ToHexString(SHA256.HashData(buffer.ToArray()));

        var duplicate = await _db.GradeImportBatches.AsNoTracking()
            .Where(b => b.FileSha256 == sha)
            .Select(b => new { b.GradeImportBatchId, b.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (duplicate is not null)
        {
            throw new ConflictException($"File này đã được tải lên ở đợt #{duplicate.GradeImportBatchId} ({duplicate.Status}).");
        }

        ParsedGradeFile parsed;
        try
        {
            buffer.Position = 0;
            parsed = GradePdfParser.Parse(GradePdfParser.ReadWords(buffer), fileName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not AppException)
        {
            _logger.LogWarning(ex, "Không đọc được file PDF {FileName}", fileName);
            throw new BusinessRuleException("Không đọc được file PDF (file hỏng hoặc có mật khẩu).");
        }

        if (parsed.Rows.Count == 0)
        {
            throw new BusinessRuleException(string.Join(" ", parsed.Warnings.Take(5)));
        }

        if (parsed.Rows.Count > GradeImportRules.MaxRows)
        {
            throw new BusinessRuleException($"Một file tối đa {GradeImportRules.MaxRows} dòng điểm. Hãy tách file.");
        }

        if (parsed.AcademicYear is null || parsed.TermNo is null)
        {
            throw new BusinessRuleException(
                "Không xác định được học kỳ: PDF không có dòng \"HỌC KỲ x NĂM HỌC yyyy_yyyy\" và tên file không có dạng nam-23-24-hk2-....pdf.");
        }

        var semesterName = $"{parsed.AcademicYear.Replace('-', '_')}_{parsed.TermNo}";
        var semesterId = await _db.Semesters.Where(s => s.Name == semesterName).Select(s => (int?)s.SemesterId)
                             .FirstOrDefaultAsync(cancellationToken)
                         ?? throw new BusinessRuleException($"Học kỳ {semesterName} chưa có. Tạo học kỳ ở trang Quản trị, Học kỳ trước.");

        var batch = new GradeImportBatch
        {
            FileName = fileName,
            FileSha256 = sha,
            SemesterId = semesterId,
            ImportType = parsed.ImportType,
            Status = GradeImportRules.Statuses.Draft,
            CreatedBy = adminId,
            CreatedAt = _timeProvider.GetVietnamNow(),
            ErrorMessage = parsed.Warnings.Count == 0 ? null : Limit(string.Join("\n", parsed.Warnings), GradeImportRules.ErrorMaxLength)
        };
        batch.Rows.AddRange(parsed.Rows
            // Trùng trang + số thứ tự (PDF in lặp): đánh lại số thứ tự để khoá duy nhất không lỗi
            .GroupBy(r => (r.Page, r.RowNumber))
            .SelectMany(g => g.Select((r, i) => (Row: r, No: i == 0 ? r.RowNumber : r.RowNumber * 1000 + i)))
            .Select(x => new GradeImportRow
            {
                PageNumber = x.Row.Page,
                RowNumber = x.No,
                StudentCode = x.Row.StudentCode,
                StudentName = x.Row.StudentName,
                ClassName = Limit(x.Row.ClassName, 50),
                CourseCode = x.Row.CourseCode is null ? null : CourseRules.NormalizeCode(x.Row.CourseCode),
                CourseName = x.Row.CourseName,
                Credits = x.Row.Credits,
                ComponentScore1 = x.Row.ComponentScore1,
                ComponentScore2 = x.Row.ComponentScore2,
                FinalExamScore = x.Row.FinalExamScore,
                CourseScore = x.Row.CourseScore,
                LetterGrade = x.Row.LetterGrade,
                ResultCode = x.Row.ResultCode,
                Status = GradeImportRules.RowStatuses.Pending,
                RawDataJson = JsonSerializer.Serialize(x.Row, Json)
            }));

        await ValidateAsync(batch, cancellationToken);
        _db.GradeImportBatches.Add(batch);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("File này vừa được tải lên ở một yêu cầu khác.");
        }

        _logger.LogInformation("QTV {AdminId} tải lên PDF điểm {FileName}: đợt #{BatchId}, {Rows} dòng",
            adminId, fileName, batch.GradeImportBatchId, batch.Rows.Count);
        return await GetAsync(batch.GradeImportBatchId, new GradeImportRowQuery(), cancellationToken);
    }

    // ===== 2. Xem, kiểm tra lại, xoá =====

    public async Task<List<GradeImportBatchItem>> ListAsync(CancellationToken cancellationToken = default) =>
        await BatchItems(_db.GradeImportBatches.AsNoTracking())
            .OrderByDescending(b => b.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

    public async Task<GradeImportDetailResponse> GetAsync(long id, GradeImportRowQuery query, CancellationToken cancellationToken = default)
    {
        var batch = await BatchItems(_db.GradeImportBatches.AsNoTracking().Where(b => b.GradeImportBatchId == id))
                        .FirstOrDefaultAsync(cancellationToken)
                    ?? throw new NotFoundException("Không tìm thấy đợt nhập.");
        var warnings = await _db.GradeImportBatches.Where(b => b.GradeImportBatchId == id)
            .Select(b => b.ErrorMessage).FirstAsync(cancellationToken);

        var rows = _db.GradeImportRows.AsNoTracking().Where(r => r.GradeImportBatchId == id);
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            rows = rows.Where(r => r.Status == query.Status);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var q = query.Q.Trim();
            rows = rows.Where(r => r.StudentCode.Contains(q) || (r.StudentName != null && r.StudentName.Contains(q)) || r.CourseName.Contains(q));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await rows
            // Dòng lỗi lên đầu
            .OrderBy(r => r.Status == GradeImportRules.RowStatuses.Invalid ? 0 : 1)
            .ThenBy(r => r.PageNumber).ThenBy(r => r.RowNumber)
            .Take(MaxRowsInResponse)
            .Select(r => new GradeImportRowItem
            {
                Id = r.GradeImportRowId,
                Page = r.PageNumber,
                RowNumber = r.RowNumber,
                StudentCode = r.StudentCode,
                StudentName = r.StudentName,
                ClassName = r.ClassName,
                HasAccount = r.MatchedStudentId != null,
                CourseCode = r.CourseCode,
                CourseName = r.CourseName,
                Credits = r.Credits,
                NewCourse = r.MatchedCourseId == null,
                TP1 = r.ComponentScore1,
                TP2 = r.ComponentScore2,
                FinalExam = r.FinalExamScore,
                CourseScore = r.CourseScore,
                LetterGrade = r.LetterGrade,
                ResultCode = r.ResultCode,
                Status = r.Status,
                Note = r.ValidationErrors,
                ExamBeforeReview = null
            })
            .ToListAsync(cancellationToken);

        // Điểm thi lần 1 (phúc khảo) chỉ nằm trong dữ liệu gốc
        var raw = await _db.GradeImportRows.AsNoTracking()
            .Where(r => items.Select(i => i.Id).Contains(r.GradeImportRowId))
            .Select(r => new { r.GradeImportRowId, r.RawDataJson })
            .ToDictionaryAsync(r => r.GradeImportRowId, r => r.RawDataJson, cancellationToken);
        foreach (var item in items)
        {
            item.ExamBeforeReview = Parsed(raw[item.Id])?.ExamBeforeReview;
        }

        return new GradeImportDetailResponse
        {
            Batch = batch,
            Warnings = string.IsNullOrEmpty(warnings) ? [] : [.. warnings.Split('\n')],
            RowsTotal = total,
            Rows = items
        };
    }

    public async Task<GradeImportDetailResponse> RevalidateAsync(long id, CancellationToken cancellationToken = default)
    {
        var batch = await LoadAsync(id, cancellationToken);
        EnsureNotImported(batch);
        await ValidateAsync(batch, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, new GradeImportRowQuery(), cancellationToken);
    }

    public async Task<MessageResponse> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        var batch = await _db.GradeImportBatches.FirstOrDefaultAsync(b => b.GradeImportBatchId == id, cancellationToken)
                    ?? throw new NotFoundException("Không tìm thấy đợt nhập.");
        EnsureNotImported(batch);
        _db.GradeImportBatches.Remove(batch);   // các dòng xoá dây chuyền
        await _db.SaveChangesAsync(cancellationToken);
        return new MessageResponse($"Đã xoá đợt nhập #{id}.");
    }

    // ===== 3. Ghi điểm =====

    public async Task<GradeImportCommitResponse> CommitAsync(string adminId, long id, GradeImportCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var batch = await LoadAsync(id, cancellationToken);
        EnsureNotImported(batch);

        await ValidateAsync(batch, cancellationToken);
        var invalid = batch.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Invalid);
        if (invalid > 0 && !request.SkipInvalid)
        {
            throw new BusinessRuleException(
                $"Còn {invalid} dòng lỗi. Sửa danh mục/học kỳ rồi bấm \"Kiểm tra lại\", hoặc chọn bỏ qua dòng lỗi.");
        }

        var now = _timeProvider.GetVietnamNow();
        var valid = batch.Rows.Where(r => r.Status == GradeImportRules.RowStatuses.Valid).ToList();

        // Môn chưa có trong danh mục -> thêm (mã, tên, tín chỉ theo PDF)
        var newCourses = 0;
        foreach (var group in valid.Where(r => r.MatchedCourseId is null).GroupBy(r => r.CourseCode!))
        {
            var first = group.First();
            var course = new Course
            {
                Code = group.Key,
                Name = first.CourseName,
                Credits = first.Credits,
                CountsTowardGpa = !GradeRules.LooksNonGpa(first.CourseName),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Courses.Add(course);
            await _db.SaveChangesAsync(cancellationToken);
            newCourses++;
            foreach (var row in group)
            {
                row.MatchedCourseId = course.CourseId;
            }
        }

        // Bảng điểm hiện có của các SV trong đợt (cùng học kỳ)
        var studentIds = valid.Where(r => r.MatchedStudentId != null).Select(r => r.MatchedStudentId!).Distinct().ToList();
        var existing = await _db.StudentCourses
            .Where(sc => sc.SemesterId == batch.SemesterId && studentIds.Contains(sc.StudentId))
            .ToListAsync(cancellationToken);

        int imported = 0, waiting = 0, skipped = 0;
        foreach (var row in batch.Rows)
        {
            if (row.Status == GradeImportRules.RowStatuses.Invalid)
            {
                row.Status = GradeImportRules.RowStatuses.Skipped;
                skipped++;
                continue;
            }

            if (row.MatchedStudentId is null)
            {
                row.Status = GradeImportRules.RowStatuses.Waiting;
                waiting++;
                continue;
            }

            Apply(batch, row, row.MatchedStudentId, existing, now);
            if (row.Status == GradeImportRules.RowStatuses.Imported)
            {
                imported++;
            }
            else
            {
                skipped++;
            }
        }

        batch.Status = GradeImportRules.Statuses.Imported;
        batch.ImportedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("QTV {AdminId} ghi điểm đợt #{BatchId}: {Imported} ghi, {Waiting} chờ, {Skipped} bỏ qua, {New} môn mới",
            adminId, id, imported, waiting, skipped, newCourses);
        return new GradeImportCommitResponse(
            $"Đã ghi điểm cho {imported} dòng; {waiting} dòng chờ sinh viên tạo tài khoản; {skipped} dòng bỏ qua.",
            imported, waiting, skipped, newCourses);
    }

    public async Task<int> ApplyWaitingRowsAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var rows = await _db.GradeImportRows.Include(r => r.Batch)
            .Where(r => r.StudentCode == studentId
                        && r.Status == GradeImportRules.RowStatuses.Waiting
                        && r.Batch.Status == GradeImportRules.Statuses.Imported)
            .OrderBy(r => r.Batch.ImportedAt).ThenBy(r => r.GradeImportBatchId).ThenBy(r => r.GradeImportRowId)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await _db.StudentCourses.Where(sc => sc.StudentId == studentId).ToListAsync(cancellationToken);
        var now = _timeProvider.GetVietnamNow();
        var imported = 0;
        foreach (var row in rows)
        {
            // Môn đã bị xoá khỏi danh mục sau khi nhập
            if (row.MatchedCourseId is null || !await _db.Courses.AnyAsync(c => c.CourseId == row.MatchedCourseId, cancellationToken))
            {
                row.Status = GradeImportRules.RowStatuses.Skipped;
                row.ValidationErrors = "Môn không còn trong danh mục.";
                continue;
            }

            row.MatchedStudentId = studentId;
            Apply(row.Batch, row, studentId, existing, now);
            if (row.Status == GradeImportRules.RowStatuses.Imported)
            {
                imported++;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Ghi {Count} dòng điểm đang chờ cho SV {StudentId}", imported, studentId);
        return imported;
    }

    /// <summary>Ghi một dòng PDF vào bảng điểm của SV (thêm môn nếu chưa có) và ghi nhật ký.</summary>
    private void Apply(GradeImportBatch batch, GradeImportRow row, string studentId, List<StudentCourse> studentRows, DateTime now)
    {
        var parsed = Parsed(row.RawDataJson) ?? new ParsedGradeRow();
        var courseId = row.MatchedCourseId!.Value;
        var nameKey = CourseAttemptRules.NameKey(row.CourseName);
        var inSemester = studentRows.Where(sc => sc.StudentId == studentId && sc.SemesterId == batch.SemesterId).ToList();

        var item = inSemester.FirstOrDefault(sc => sc.CourseId == courseId)
                   // SV đã tự thêm môn cá nhân cùng tên -> chuyển thành môn danh mục
                   ?? inSemester.FirstOrDefault(sc => sc.CourseId == null && CourseAttemptRules.NameKey(sc.CustomName) == nameKey);
        var code = GpaCalculator.NormalizeCode(row.ResultCode);
        var letter = string.IsNullOrWhiteSpace(row.LetterGrade) ? null : row.LetterGrade;

        if (item?.LastImportBatchId is { } previous && batch.ImportType == GradeImportRules.Types.Original)
        {
            var same = item.OfficialCourseScore == row.CourseScore
                       && string.Equals(item.OfficialLetterGrade, letter, StringComparison.OrdinalIgnoreCase)
                       && GpaCalculator.NormalizeCode(item.OfficialResultCode) == code;
            row.Status = GradeImportRules.RowStatuses.Skipped;
            row.ValidationErrors = same
                ? "Điểm không đổi."
                : $"Đã có điểm chính thức khác từ đợt #{previous}. Dùng file phúc khảo / đính chính để sửa.";
            return;
        }

        if (batch.ImportType == GradeImportRules.Types.Retake && code == GpaCalculator.WaitingCode)
        {
            row.Status = GradeImportRules.RowStatuses.Skipped;
            row.ValidationErrors = "Thi lại vẫn vắng (V): giữ kết quả cũ.";
            return;
        }

        var before = item is null ? null : Snapshot(item);
        if (item is null)
        {
            item = new StudentCourse { StudentId = studentId, SemesterId = batch.SemesterId, CourseId = courseId, CreatedAt = now };
            _db.StudentCourses.Add(item);
            studentRows.Add(item);
        }
        else if (item.CourseId is null)
        {
            item.CourseId = courseId;
            item.CustomCode = null;
            item.CustomName = null;
            item.CustomCredits = null;
            item.CustomCountsTowardGpa = null;
        }

        // Phúc khảo không in TP1/TP2: giữ điểm thành phần đang có
        if (parsed.Layout != GradePageLayouts.Review)
        {
            item.ComponentScore1 = row.ComponentScore1;
            item.ComponentScore2 = row.ComponentScore2;
        }

        item.FinalExamScore = code.Length > 0 ? null : row.FinalExamScore;
        item.SpecialGradeCode = null;   // mã của Khảo thí lưu ở official_result_code
        item.OfficialCourseScore = row.CourseScore;
        item.OfficialLetterGrade = letter;
        item.OfficialResultCode = code.Length > 0 ? code : null;
        item.LastImportBatchId = batch.GradeImportBatchId;
        item.IsRetakeResult = batch.ImportType == GradeImportRules.Types.Retake;
        item.StudyStatus = item.ComponentScore1 is not null && item.ComponentScore2 is not null && item.FinalExamScore is not null
            ? StudyStatuses.Completed
            : StudyStatuses.Studying;
        item.UpdatedAt = now;

        _db.GradeChangeLogs.Add(new GradeChangeLog
        {
            StudentCourse = item,
            Batch = batch,
            ChangeType = batch.ImportType switch
            {
                GradeImportRules.Types.Retake => GradeImportRules.ChangeTypes.Retake,
                GradeImportRules.Types.Correction => GradeImportRules.ChangeTypes.Correction,
                _ => GradeImportRules.ChangeTypes.Import
            },
            BeforeJson = before,
            AfterJson = Snapshot(item),
            ChangedAt = now
        });

        row.MatchedStudentId = studentId;
        row.Status = GradeImportRules.RowStatuses.Imported;
        row.ValidationErrors = null;
    }

    // ===== Kiểm tra dữ liệu =====

    /// <summary>Đối chiếu từng dòng với tài khoản SV, danh mục môn, bảng quy đổi điểm.</summary>
    private async Task ValidateAsync(GradeImportBatch batch, CancellationToken cancellationToken)
    {
        var codes = batch.Rows.Select(r => r.StudentCode).Distinct().ToList();
        // Chỉ tài khoản SV đã xác thực email (ACTIVE/LOCKED) mới được ghi điểm ngay
        var accounts = await _db.Users.AsNoTracking()
            .Where(u => codes.Contains(u.UserId) && u.Role == UserRoles.Student && u.Status != UserStatuses.Pending)
            .Select(u => u.UserId)
            .ToListAsync(cancellationToken);
        var accountSet = accounts.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var courseCodes = batch.Rows.Where(r => r.CourseCode != null).Select(r => r.CourseCode!).Distinct().ToList();
        var catalog = await _db.Courses.AsNoTracking()
            .Where(c => courseCodes.Contains(c.Code))
            .Select(c => new { c.CourseId, c.Code, c.Credits })
            .ToListAsync(cancellationToken);
        var byCode = catalog.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        var letters = (await _db.GradeConversions.AsNoTracking().Select(g => g.LetterGrade).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var duplicates = batch.Rows
            .GroupBy(r => (r.StudentCode, r.CourseCode ?? r.CourseName))
            .Where(g => g.Count() > 1)
            .SelectMany(g => g)
            .ToHashSet();

        foreach (var row in batch.Rows)
        {
            var errors = new List<string>(Parsed(row.RawDataJson)?.Errors ?? []);
            row.MatchedStudentId = accountSet.Contains(row.StudentCode) ? row.StudentCode : null;
            row.MatchedCourseId = null;

            if (string.IsNullOrWhiteSpace(row.CourseCode))
            {
                errors.Add("Thiếu mã học phần.");
            }
            else if (byCode.TryGetValue(row.CourseCode, out var course))
            {
                row.MatchedCourseId = course.CourseId;
                if (row.Credits is null)
                {
                    row.Credits = course.Credits;
                }
                else if (course.Credits is { } catalogCredits && catalogCredits != row.Credits)
                {
                    errors.Add($"Số tín chỉ trong PDF ({row.Credits}) khác danh mục ({catalogCredits}).");
                }
            }

            if (row.Credits is null or < CourseRules.MinCredits or > CourseRules.MaxCredits)
            {
                errors.Add("Thiếu số tín chỉ hoặc ngoài khoảng 1-15.");
            }

            var code = GpaCalculator.NormalizeCode(row.ResultCode);
            var knownCode = code.Length > 0
                            && (GpaCalculator.IsDebtCode(code) || GpaCalculator.IsFailCode(code) || code == GpaCalculator.WaitingCode);
            if (code.Length > 0 && !knownCode)
            {
                errors.Add($"Mã \"{row.ResultCode}\" chưa có quy tắc tính.");
            }

            if (row.LetterGrade is { } letter && letter != "I" && !letters.Contains(letter))
            {
                errors.Add($"Điểm chữ \"{letter}\" không có trong bảng quy đổi.");
            }

            if (code.Length == 0 && (row.LetterGrade is null || row.CourseScore is null))
            {
                errors.Add("Thiếu điểm học phần hoặc điểm chữ.");
            }

            if (duplicates.Contains(row))
            {
                errors.Add("Sinh viên có 2 dòng cùng môn trong file.");
            }

            row.ValidationErrors = errors.Count == 0 ? null : Limit(string.Join(" ", errors.Distinct()), GradeImportRules.ErrorMaxLength);
            row.Status = errors.Count == 0 ? GradeImportRules.RowStatuses.Valid : GradeImportRules.RowStatuses.Invalid;
        }

        batch.Status = batch.Rows.All(r => r.Status == GradeImportRules.RowStatuses.Valid)
            ? GradeImportRules.Statuses.Validated
            : GradeImportRules.Statuses.Draft;
    }

    // ===== Hàm phụ =====

    private async Task<GradeImportBatch> LoadAsync(long id, CancellationToken cancellationToken) =>
        await _db.GradeImportBatches.Include(b => b.Rows).FirstOrDefaultAsync(b => b.GradeImportBatchId == id, cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy đợt nhập.");

    private static void EnsureNotImported(GradeImportBatch batch)
    {
        if (batch.Status == GradeImportRules.Statuses.Imported)
        {
            throw new ConflictException("Đợt này đã ghi điểm, không sửa hay xoá được nữa.");
        }
    }

    private static IQueryable<GradeImportBatchItem> BatchItems(IQueryable<GradeImportBatch> batches) =>
        batches.Select(b => new GradeImportBatchItem
        {
            Id = b.GradeImportBatchId,
            FileName = b.FileName,
            SemesterId = b.SemesterId,
            SemesterName = b.Semester.Name,
            ImportType = b.ImportType,
            Status = b.Status,
            CreatedBy = b.CreatedBy,
            CreatedAt = b.CreatedAt,
            ImportedAt = b.ImportedAt,
            TotalRows = b.Rows.Count,
            ValidRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Valid),
            InvalidRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Invalid),
            WaitingRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Waiting),
            NoAccountRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Valid && r.MatchedStudentId == null),
            ImportedRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Imported),
            SkippedRows = b.Rows.Count(r => r.Status == GradeImportRules.RowStatuses.Skipped)
        });

    private static ParsedGradeRow? Parsed(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ParsedGradeRow>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Snapshot(StudentCourse item) => JsonSerializer.Serialize(new
    {
        item.ComponentScore1,
        item.ComponentScore2,
        item.FinalExamScore,
        item.SpecialGradeCode,
        item.OfficialCourseScore,
        item.OfficialLetterGrade,
        item.OfficialResultCode,
        item.StudyStatus,
        item.IsRetakeResult,
        item.LastImportBatchId
    }, Json);

    private static string? Limit(string? text, int max) => text is null || text.Length <= max ? text : text[..max];
}
