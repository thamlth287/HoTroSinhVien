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
public partial class GradeImportService : IGradeImportService
{
    private const int MaxRowsInResponse = 500;

    /// <summary>Đợt hơn 10.000 dòng: kiểm tra lại / ghi điểm cập nhật cả đợt, 30 giây mặc định không đủ.</summary>
    private static readonly TimeSpan LongCommandTimeout = TimeSpan.FromMinutes(5);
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

        // Lưu đợt bằng EF, các dòng (tới hơn 10.000) bằng SqlBulkCopy, cùng một giao dịch.
        // Trước đây EF chèn từng gói 42 dòng: file lớn vượt 30 giây -> "Execution Timeout Expired".
        var rows = batch.Rows.ToList();
        batch.Rows.Clear();
        _db.Database.SetCommandTimeout(LongCommandTimeout);
        await using (var transaction = await _db.Database.BeginTransactionAsync(cancellationToken))
        {
            _db.GradeImportBatches.Add(batch);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw new ConflictException("File này vừa được tải lên ở một yêu cầu khác.");
            }

            rows.ForEach(r => r.GradeImportBatchId = batch.GradeImportBatchId);
            await _db.BulkInsertAsync(rows, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        _logger.LogInformation("QTV {AdminId} tải lên PDF điểm {FileName}: đợt #{BatchId}, {Rows} dòng",
            adminId, fileName, batch.GradeImportBatchId, batch.Rows.Count);
        return await GetAsync(batch.GradeImportBatchId, new GradeImportRowQuery(), cancellationToken);
    }

    // ===== 2. Xem, kiểm tra lại, xoá =====

    public async Task<List<GradeImportBatchItem>> ListAsync(CancellationToken cancellationToken = default) =>
        await BatchItemsAsync(_db.GradeImportBatches.AsNoTracking().OrderByDescending(b => b.CreatedAt).Take(100), cancellationToken);

    public async Task<GradeImportDetailResponse> GetAsync(long id, GradeImportRowQuery query, CancellationToken cancellationToken = default)
    {
        var batch = (await BatchItemsAsync(_db.GradeImportBatches.AsNoTracking().Where(b => b.GradeImportBatchId == id), cancellationToken))
                        .FirstOrDefault()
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
            // Gõ mã SV (VD "CT0802", "AT170125"): tìm theo đầu mã -> dùng được chỉ mục (batch, student_code).
            // Chữ khác (tên SV, tên môn): tìm chứa chuỗi trong các dòng của đợt.
            rows = StudentCodePrefixRegex().IsMatch(q)
                ? rows.Where(r => r.StudentCode.StartsWith(q.ToUpperInvariant()))
                : rows.Where(r => (r.StudentName != null && r.StudentName.Contains(q)) || r.CourseName.Contains(q));
        }

        var total = await rows.CountAsync(cancellationToken);
        // Dòng lỗi lên đầu: lấy riêng dòng lỗi rồi lấy tiếp các dòng khác theo trang/số thứ tự.
        // Trước đây sắp xếp theo biểu thức CASE -> SQL Server phải đọc và sắp cả 10.000 dòng của đợt cho mỗi lần xem.
        List<GradeImportRowItem> items;
        if (string.IsNullOrWhiteSpace(query.Status))
        {
            items = await RowItems(rows.Where(r => r.Status == GradeImportRules.RowStatuses.Invalid), MaxRowsInResponse, cancellationToken);
            if (items.Count < MaxRowsInResponse)
            {
                items.AddRange(await RowItems(rows.Where(r => r.Status != GradeImportRules.RowStatuses.Invalid),
                    MaxRowsInResponse - items.Count, cancellationToken));
            }
        }
        else
        {
            items = await RowItems(rows, MaxRowsInResponse, cancellationToken);
        }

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
        _db.Database.SetCommandTimeout(LongCommandTimeout);
        var batch = await LoadAsync(id, cancellationToken);
        EnsureNotImported(batch);
        await ValidateAsync(batch, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, new GradeImportRowQuery(), cancellationToken);
    }

    public async Task<MessageResponse> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        _db.Database.SetCommandTimeout(LongCommandTimeout);   // xoá dây chuyền hơn 10.000 dòng
        var batch = await _db.GradeImportBatches.FirstOrDefaultAsync(b => b.GradeImportBatchId == id, cancellationToken)
                    ?? throw new NotFoundException("Không tìm thấy đợt nhập.");
        if (batch.Status == GradeImportRules.Statuses.Imported)
        {
            return await UndoAndDeleteAsync(batch, cancellationToken);
        }

        _db.GradeImportBatches.Remove(batch);   // các dòng xoá dây chuyền
        await _db.SaveChangesAsync(cancellationToken);
        return new MessageResponse($"Đã xoá đợt nhập #{id}.");
    }

    /// <summary>Trạng thái môn lưu trong nhật ký (khớp Snapshot()).</summary>
    private sealed record SnapshotData(
        decimal? ComponentScore1, decimal? ComponentScore2, decimal? FinalExamScore, string? SpecialGradeCode,
        decimal? OfficialCourseScore, string? OfficialLetterGrade, string? OfficialResultCode, string StudyStatus,
        bool IsRetakeResult, long? LastImportBatchId);

    /// <summary>Huỷ một đợt đã ghi: trả bảng điểm SV về trạng thái trước khi ghi (theo grade_change_logs) rồi xoá đợt.
    /// Môn do đợt này thêm mới -> xoá môn; môn đã có -> khôi phục điểm cũ. Dòng còn chờ SV tạo tài khoản bị xoá theo đợt.
    /// Chặn khi có môn đã bị đợt khác ghi đè SAU đợt này: phải huỷ đợt sau trước (huỷ ngược thứ tự).</summary>
    private async Task<MessageResponse> UndoAndDeleteAsync(GradeImportBatch batch, CancellationToken cancellationToken)
    {
        var id = batch.GradeImportBatchId;
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var logs = await _db.GradeChangeLogs.Where(l => l.GradeImportBatchId == id).ToListAsync(cancellationToken);
        var courseIds = logs.Select(l => l.StudentCourseId).Distinct().ToList();

        // Lần thay đổi cuối của mỗi môn phải thuộc đợt này
        var allLogs = await _db.GradeChangeLogs.AsNoTracking()
            .Where(l => courseIds.Contains(l.StudentCourseId))
            .Select(l => new { l.StudentCourseId, l.GradeChangeLogId, l.GradeImportBatchId })
            .ToListAsync(cancellationToken);
        var laterBatches = allLogs.GroupBy(l => l.StudentCourseId)
            .Select(g => g.MaxBy(l => l.GradeChangeLogId)!.GradeImportBatchId)
            .Where(b => b != id).Distinct().ToList();
        if (laterBatches.Count > 0)
        {
            throw new BusinessRuleException(
                $"Có môn đã được đợt sau ghi đè (đợt #{string.Join(", #", laterBatches)}). Huỷ các đợt đó trước rồi mới huỷ đợt #{id}.");
        }

        var courses = await _db.StudentCourses.Where(sc => courseIds.Contains(sc.StudentCourseId)).ToDictionaryAsync(sc => sc.StudentCourseId, cancellationToken);
        var now = _timeProvider.GetVietnamNow();
        int removed = 0, restored = 0, kept = 0;
        // Mỗi môn: lấy trạng thái TRƯỚC lần ghi đầu tiên của đợt này
        foreach (var group in logs.GroupBy(l => l.StudentCourseId))
        {
            if (!courses.TryGetValue(group.Key, out var course)) continue;   // môn đã bị xoá
            if (course.LastImportBatchId != id)
            {
                // Admin đã sửa tay môn này sau khi ghi (sửa tay bỏ liên kết đợt): giữ bản admin sửa
                kept++;
                continue;
            }
            var first = group.OrderBy(l => l.GradeChangeLogId).First();
            var before = first.BeforeJson is null ? null : JsonSerializer.Deserialize<SnapshotData>(first.BeforeJson, Json);
            if (before is null)
            {
                // Môn do đợt này thêm: bỏ liên kết giả lập GPA rồi xoá (nhật ký xoá dây chuyền)
                await _db.SimulationCourses.Where(c => c.SourceStudentCourseId == course.StudentCourseId)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.SourceStudentCourseId, (long?)null), cancellationToken);
                _db.StudentCourses.Remove(course);
                removed++;
                continue;
            }

            course.ComponentScore1 = before.ComponentScore1;
            course.ComponentScore2 = before.ComponentScore2;
            course.FinalExamScore = before.FinalExamScore;
            course.SpecialGradeCode = before.SpecialGradeCode;
            course.OfficialCourseScore = before.OfficialCourseScore;
            course.OfficialLetterGrade = before.OfficialLetterGrade;
            course.OfficialResultCode = before.OfficialResultCode;
            course.StudyStatus = before.StudyStatus;
            course.IsRetakeResult = before.IsRetakeResult;
            course.LastImportBatchId = before.LastImportBatchId;
            course.UpdatedAt = now;
            restored++;
        }

        await _db.SaveChangesAsync(cancellationToken);

        // Môn còn trỏ tới đợt này mà không có nhật ký (phòng hờ) -> bỏ liên kết, rồi xoá đợt (dòng PDF xoá dây chuyền)
        await _db.StudentCourses.Where(sc => sc.LastImportBatchId == id)
            .ExecuteUpdateAsync(u => u.SetProperty(sc => sc.LastImportBatchId, (long?)null), cancellationToken);
        await _db.GradeChangeLogs.Where(l => l.GradeImportBatchId == id).ExecuteDeleteAsync(cancellationToken);
        await _db.GradeImportBatches.Where(b => b.GradeImportBatchId == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogWarning("Huỷ đợt nhập điểm đã ghi #{BatchId} ({File}): xoá {Removed} môn, khôi phục {Restored} môn, giữ {Kept} môn admin sửa tay",
            id, batch.FileName, removed, restored, kept);
        return new MessageResponse(
            $"Đã huỷ đợt #{id}: xoá {removed} môn do đợt này thêm, khôi phục điểm cũ cho {restored} môn, xoá các dòng chờ SV tạo tài khoản."
            + (kept > 0 ? $" Giữ nguyên {kept} môn quản trị viên đã sửa tay sau khi ghi." : ""));
    }

    // ===== 3. Ghi điểm =====

    public async Task<GradeImportCommitResponse> CommitAsync(string adminId, long id, GradeImportCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        _db.Database.SetCommandTimeout(LongCommandTimeout);
        // ReadCommitted thay cho Serializable: Serializable giữ khoá phạm vi trên users, courses, student_courses suốt
        // 20-90 giây ghi điểm, làm các trang khác (thống kê, người dùng) phải chờ. Hai lần ghi cùng một đợt đã được
        // chặn bằng row_version của đợt (lần sau gặp DbUpdateConcurrencyException -> 409).
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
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

        // Môn danh mục chưa có mã được ghép theo tên -> điền mã theo PDF
        var codesToFill = valid.Where(r => r.MatchedCourseId != null && r.CourseCode != null)
            .GroupBy(r => r.MatchedCourseId!.Value)
            .ToDictionary(g => g.Key, g => g.First().CourseCode!);
        if (codesToFill.Count > 0)
        {
            var ids = codesToFill.Keys.ToList();
            var usedCodes = codesToFill.Values.ToList();
            var taken = (await _db.Courses.Where(c => c.Code != null && usedCodes.Contains(c.Code)).Select(c => c.Code!).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var course in await _db.Courses.Where(c => ids.Contains(c.CourseId) && c.Code == null).ToListAsync(cancellationToken))
            {
                var code = CourseRules.NormalizeCode(codesToFill[course.CourseId]);
                if (taken.Add(code))
                {
                    course.Code = code;
                    course.UpdatedAt = now;
                }
            }
        }

        // Môn chưa có trong danh mục -> thêm (mã, tên, tín chỉ theo PDF)
        // Thêm tất cả rồi lưu MỘT lần (trước đây lưu sau từng môn: mỗi lần EF phải quét hơn 10.000 dòng đang theo dõi)
        var created = valid.Where(r => r.MatchedCourseId is null).GroupBy(r => r.CourseCode!)
            .Select(group =>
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
                return (Course: course, Rows: group.ToList());
            })
            .ToList();
        var newCourses = created.Count;
        if (newCourses > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
            foreach (var (course, rows) in created)
            {
                rows.ForEach(r => r.MatchedCourseId = course.CourseId);
            }
        }

        // Bảng điểm hiện có của các SV trong đợt (cùng học kỳ)
        var studentIds = valid.Where(r => r.MatchedStudentId != null).Select(r => r.MatchedStudentId!).Distinct().ToList();
        var byStudent = ByStudent(await _db.StudentCourses
            .Where(sc => sc.SemesterId == batch.SemesterId && studentIds.Contains(sc.StudentId))
            .ToListAsync(cancellationToken));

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

            Apply(batch, row, row.MatchedStudentId, byStudent, now);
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
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Đợt này vừa được ghi điểm ở một yêu cầu khác. Tải lại trang để xem kết quả.");
        }
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("QTV {AdminId} ghi điểm đợt #{BatchId}: {Imported} ghi, {Waiting} chờ, {Skipped} bỏ qua, {New} môn mới",
            adminId, id, imported, waiting, skipped, newCourses);
        return new GradeImportCommitResponse(
            $"Đã ghi điểm cho {imported} dòng; {waiting} dòng chờ sinh viên tạo tài khoản; {skipped} dòng bỏ qua.",
            imported, waiting, skipped, newCourses);
    }

    public async Task<int> ApplyWaitingRowsAsync(string studentId, CancellationToken cancellationToken = default)
    {
        _db.Database.SetCommandTimeout(LongCommandTimeout);
        var rows = await _db.GradeImportRows.Include(r => r.Batch)
            .Where(r => r.StudentCode == studentId
                        && r.Status == GradeImportRules.RowStatuses.Waiting
                        && r.Batch.Status == GradeImportRules.Statuses.Imported)
            // Áp theo thứ tự thời gian học, KHÔNG theo lúc QTV bấm ghi: học kỳ trước -> sau; trong một kỳ
            // bảng điểm gốc -> thi lại -> phúc khảo/đính chính (đợt gốc đến sau sẽ bị bỏ qua vì môn đã có điểm)
            .OrderBy(r => r.Batch.Semester.StartDate)
            .ThenBy(r => r.Batch.ImportType == GradeImportRules.Types.Original ? 0 : r.Batch.ImportType == GradeImportRules.Types.Retake ? 1 : 2)
            .ThenBy(r => r.Batch.ImportedAt).ThenBy(r => r.GradeImportBatchId).ThenBy(r => r.GradeImportRowId)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var byStudent = ByStudent(await _db.StudentCourses.Where(sc => sc.StudentId == studentId).ToListAsync(cancellationToken));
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
            Apply(row.Batch, row, studentId, byStudent, now);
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
    /// <summary>Gom bảng điểm hiện có theo mã SV: mỗi dòng PDF chỉ duyệt môn của đúng SV đó (đợt 10.000 dòng không còn quét lặp toàn bộ).</summary>
    private static Dictionary<string, List<StudentCourse>> ByStudent(IEnumerable<StudentCourse> rows) =>
        rows.GroupBy(sc => sc.StudentId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

    private void Apply(GradeImportBatch batch, GradeImportRow row, string studentId, Dictionary<string, List<StudentCourse>> byStudent, DateTime now)
    {
        var parsed = Parsed(row.RawDataJson) ?? new ParsedGradeRow();
        var courseId = row.MatchedCourseId!.Value;
        var nameKey = CourseAttemptRules.NameKey(row.CourseName);
        if (!byStudent.TryGetValue(studentId, out var studentRows))
        {
            studentRows = [];
            byStudent[studentId] = studentRows;
        }
        var inSemester = studentRows.Where(sc => sc.SemesterId == batch.SemesterId).ToList();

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

    private sealed record CatalogCourse(int CourseId, string? Code, string Name, byte? Credits);

    /// <summary>Ứng viên ghép theo tên cho các dòng không ghi mã, kèm ngành của chương trình và lịch sử ghi điểm
    /// (chỉ nạp thêm dữ liệu cho tên có nhiều môn trong danh mục).</summary>
    private async Task<Dictionary<string, List<CourseMajorMatcher.Candidate>>> NameCandidatesAsync(
        GradeImportBatch batch, List<CatalogCourse> catalog, CancellationToken cancellationToken)
    {
        var neededNames = batch.Rows.Where(r => string.IsNullOrWhiteSpace(r.CourseCode))
            .Select(r => CourseRules.NameKey(r.CourseName)).ToHashSet();
        var groups = catalog.Where(c => neededNames.Contains(CourseRules.NameKey(c.Name)))
            .GroupBy(c => CourseRules.NameKey(c.Name)).ToList();
        var ambiguousIds = groups.Where(g => g.Count() > 1).SelectMany(g => g.Select(c => c.CourseId)).ToList();

        var programMajors = new Dictionary<int, HashSet<string>>();
        var programIds = new Dictionary<int, HashSet<int>>();
        var history = new Dictionary<int, Dictionary<string, int>>();
        if (ambiguousIds.Count > 0)
        {
            var programs = await _db.ProgramCourses.AsNoTracking()
                .Where(pc => ambiguousIds.Contains(pc.CourseId))
                .Select(pc => new { pc.CourseId, pc.ProgramId, pc.Program.Name, pc.Program.Note })
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var p in programs)
            {
                (programIds.TryGetValue(p.CourseId, out var ids) ? ids : programIds[p.CourseId] = []).Add(p.ProgramId);
                if (CourseMajorMatcher.MajorOfProgram(p.Name, p.Note) is { } major)
                {
                    (programMajors.TryGetValue(p.CourseId, out var set) ? set : programMajors[p.CourseId] = []).Add(major);
                }
            }

            var used = await _db.GradeImportRows.AsNoTracking()
                .Where(r => r.MatchedCourseId != null && ambiguousIds.Contains(r.MatchedCourseId.Value)
                            && r.GradeImportBatchId != batch.GradeImportBatchId
                            && (r.Status == GradeImportRules.RowStatuses.Imported || r.Status == GradeImportRules.RowStatuses.Waiting))
                .GroupBy(r => new { CourseId = r.MatchedCourseId!.Value, Prefix = r.StudentCode.Substring(0, 2) })
                .Select(g => new { g.Key.CourseId, g.Key.Prefix, Count = g.Count() })
                .ToListAsync(cancellationToken);
            foreach (var u in used)
            {
                var byMajor = history.TryGetValue(u.CourseId, out var d) ? d : history[u.CourseId] = new(StringComparer.OrdinalIgnoreCase);
                byMajor[u.Prefix] = byMajor.GetValueOrDefault(u.Prefix) + u.Count;
            }
        }

        return groups.ToDictionary(g => g.Key, g => g.Select(c => new CourseMajorMatcher.Candidate(
            c.CourseId, c.Code, c.Name, c.Credits,
            programMajors.GetValueOrDefault(c.CourseId) ?? [],
            history.GetValueOrDefault(c.CourseId) ?? new Dictionary<string, int>(),
            programIds.GetValueOrDefault(c.CourseId) ?? [])).ToList());
    }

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

        // Nạp cả danh mục: bảng điểm từ năm 2024-2025 chỉ ghi "Môn thi: <tên>", không có mã và số TC -> ghép theo tên
        var catalog = await _db.Courses.AsNoTracking()
            .Select(c => new CatalogCourse(c.CourseId, c.Code, c.Name, c.Credits))
            .ToListAsync(cancellationToken);
        var byCode = catalog.Where(c => c.Code != null).ToDictionary(c => c.Code!, StringComparer.OrdinalIgnoreCase);
        var byName = catalog.ToLookup(c => CourseRules.NameKey(c.Name));
        var nameCandidates = await NameCandidatesAsync(batch, catalog, cancellationToken);
        // Chương trình SV đã chọn (dòng không mã ưu tiên môn trong chương trình của chính SV đó)
        var noCodeStudents = batch.Rows.Where(r => string.IsNullOrWhiteSpace(r.CourseCode)).Select(r => r.StudentCode).Distinct().ToList();
        var studentPrograms = noCodeStudents.Count == 0
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : await _db.StudentProfiles.AsNoTracking()
                .Where(p => p.ProgramId != null && noCodeStudents.Contains(p.UserId))
                .ToDictionaryAsync(p => p.UserId, p => p.ProgramId!.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);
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
                // PDF không ghi mã: tìm môn cùng tên trong danh mục, lấy mã và số TC theo danh mục
                var match = CourseMajorMatcher.Choose(
                    nameCandidates.GetValueOrDefault(CourseRules.NameKey(row.CourseName)) ?? [], row.StudentCode,
                    studentPrograms.TryGetValue(row.StudentCode, out var programId) ? programId : null, out var problem);
                if (match is null)
                {
                    errors.Add(problem!);
                }
                else
                {
                    row.MatchedCourseId = match.CourseId;
                    row.CourseCode = match.Code;
                    row.Credits ??= match.Credits;
                    if (match.Credits is null)
                    {
                        errors.Add($"Môn \"{match.Name}\" trong danh mục chưa có số tín chỉ. Bổ sung ở trang Môn học rồi bấm Kiểm tra lại.");
                    }
                }
            }
            else if (!byCode.ContainsKey(row.CourseCode)
                     && byName[CourseRules.NameKey(row.CourseName)].Where(c => c.Code == null).ToList() is { Count: 1 } uncoded)
            {
                // Mã chưa có trong danh mục nhưng có đúng 1 môn CHƯA MÃ cùng tên (VD nhập từ kế hoạch giảng dạy):
                // ghép vào môn đó, khi ghi điểm sẽ điền mã cho môn
                row.MatchedCourseId = uncoded[0].CourseId;
                row.Credits ??= uncoded[0].Credits;
                if (uncoded[0].Credits is { } catalogCredits && row.Credits != catalogCredits)
                {
                    errors.Add($"Số tín chỉ trong PDF ({row.Credits}) khác danh mục ({catalogCredits}).");
                }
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

    private static Task<List<GradeImportRowItem>> RowItems(IQueryable<GradeImportRow> rows, int take, CancellationToken cancellationToken) =>
        rows.OrderBy(r => r.PageNumber).ThenBy(r => r.RowNumber)
            .Take(take)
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

    /// <summary>Thông tin đợt + số dòng theo trạng thái. Đếm bằng 2 câu GROUP BY trên chỉ mục (batch, status) INCLUDE matched_student_id,
    /// thay cho 7 câu đếm con cho MỖI đợt (trước đây: bảng vài chục nghìn dòng có JSON gốc -> danh sách đợt quá 30 giây).</summary>
    private async Task<List<GradeImportBatchItem>> BatchItemsAsync(IQueryable<GradeImportBatch> batches, CancellationToken cancellationToken)
    {
        var items = await batches.Select(b => new GradeImportBatchItem
        {
            Id = b.GradeImportBatchId,
            FileName = b.FileName,
            SemesterId = b.SemesterId,
            SemesterName = b.Semester.Name,
            ImportType = b.ImportType,
            Status = b.Status,
            CreatedBy = b.CreatedBy,
            CreatedAt = b.CreatedAt,
            ImportedAt = b.ImportedAt
        }).ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return items;
        }

        var ids = items.Select(i => i.Id).ToList();
        var byStatus = await _db.GradeImportRows.AsNoTracking()
            .Where(r => ids.Contains(r.GradeImportBatchId))
            .GroupBy(r => new { r.GradeImportBatchId, r.Status })
            .Select(g => new { g.Key.GradeImportBatchId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var noAccount = await _db.GradeImportRows.AsNoTracking()
            .Where(r => ids.Contains(r.GradeImportBatchId) && r.Status == GradeImportRules.RowStatuses.Valid && r.MatchedStudentId == null)
            .GroupBy(r => r.GradeImportBatchId)
            .Select(g => new { BatchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BatchId, x => x.Count, cancellationToken);

        foreach (var item in items)
        {
            int Count(string status) => byStatus.Where(x => x.GradeImportBatchId == item.Id && x.Status == status).Sum(x => x.Count);
            item.TotalRows = byStatus.Where(x => x.GradeImportBatchId == item.Id).Sum(x => x.Count);
            item.ValidRows = Count(GradeImportRules.RowStatuses.Valid);
            item.InvalidRows = Count(GradeImportRules.RowStatuses.Invalid);
            item.WaitingRows = Count(GradeImportRules.RowStatuses.Waiting);
            item.ImportedRows = Count(GradeImportRules.RowStatuses.Imported);
            item.SkippedRows = Count(GradeImportRules.RowStatuses.Skipped);
            item.NoAccountRows = noAccount.GetValueOrDefault(item.Id);
        }
        return items;
    }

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

    [System.Text.RegularExpressions.GeneratedRegex(@"^[A-Za-z]{2}\d{2,}$")]
    private static partial System.Text.RegularExpressions.Regex StudentCodePrefixRegex();
}
