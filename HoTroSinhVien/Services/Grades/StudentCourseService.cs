using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Bảng điểm do quản trị viên nhập tay (sinh viên chỉ xem). Chuyển từ StudentCoursesController của bản GPA-Nhaphockma.</summary>
public class StudentCourseService : IStudentCourseService
{
    private const int MaxCourseOptions = 100;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<StudentCourseService> _logger;

    public StudentCourseService(AppDbContext db, TimeProvider timeProvider, ILogger<StudentCourseService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<CourseOptionItem>> GetCourseOptionsAsync(string? search, CancellationToken cancellationToken = default)
    {
        var courses = _db.Courses.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            courses = courses.Where(c => c.Name.Contains(keyword) || (c.Code != null && c.Code.Contains(keyword)));
        }

        return await courses
            .OrderBy(c => c.Name)
            .Take(MaxCourseOptions)
            .Select(c => new CourseOptionItem(c.CourseId, c.Code, c.Name, c.Credits, false))
            .ToListAsync(cancellationToken);
    }

    public async Task<string> EnsureStudentAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var code = (studentId ?? string.Empty).Trim().ToUpperInvariant();
        var exists = code.Length > 0 && await _db.Users.AsNoTracking()
            .AnyAsync(u => u.UserId == code && u.Role == UserRoles.Student, cancellationToken);
        return exists ? code : throw new NotFoundException("Không tìm thấy sinh viên.");
    }

    public async Task<StudentCourseSavedResponse> CreateAsync(string studentId, SaveStudentCourseRequest request, CancellationToken cancellationToken = default, string? adminId = null)
    {
        var item = new StudentCourse { StudentId = studentId };
        await ApplyAsync(item, request, cancellationToken);
        _db.StudentCourses.Add(item);
        await SaveAsync(cancellationToken);

        _logger.LogInformation("Admin {AdminId} thêm môn {StudentCourseId} vào bảng điểm SV {StudentId}", adminId ?? "(seed)", item.StudentCourseId, studentId);
        return new StudentCourseSavedResponse("Thêm học phần thành công.", item.StudentCourseId);
    }

    public async Task<StudentCourseSavedResponse> UpdateAsync(string studentId, long id, SaveStudentCourseRequest request, CancellationToken cancellationToken = default, string? adminId = null)
    {
        var item = await FindOwnAsync(studentId, id, cancellationToken);
        var fromPdf = item.LastImportBatchId;
        await ApplyAsync(item, request, cancellationToken);
        if (fromPdf is not null)
        {
            // Admin sửa tay môn lấy từ PDF: thành điểm nhập tay, tính lại từ TP1 / TP2 / Thi.
            // Bỏ liên kết đợt nhập -> "Huỷ ghi điểm và xoá đợt" sẽ giữ nguyên bản admin đã sửa.
            item.OfficialCourseScore = null;
            item.OfficialLetterGrade = null;
            item.OfficialResultCode = null;
            item.LastImportBatchId = null;
        }
        await SaveAsync(cancellationToken);

        _logger.LogInformation("Admin {AdminId} sửa môn {StudentCourseId} của SV {StudentId}{FromPdf}", adminId, item.StudentCourseId, studentId,
            fromPdf is null ? "" : $" (trước đó lấy từ đợt nhập #{fromPdf})");
        return new StudentCourseSavedResponse("Cập nhật điểm thành công.", item.StudentCourseId);
    }

    public async Task<MessageResponse> DeleteAsync(string studentId, long id, CancellationToken cancellationToken = default, string? adminId = null)
    {
        var item = await FindOwnAsync(studentId, id, cancellationToken);

        // Bảng giả lập đang chép môn này: bỏ liên kết trước (khoá ngoại không xoá dây chuyền được)
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.SimulationCourses
            .Where(c => c.SourceStudentCourseId == item.StudentCourseId)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.SourceStudentCourseId, (long?)null), cancellationToken);
        _db.StudentCourses.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Admin {AdminId} xoá môn {StudentCourseId} của SV {StudentId}", adminId, id, studentId);
        return new MessageResponse("Đã xóa học phần khỏi bảng điểm.");
    }

    // Hàm dùng chung

    /// <summary>Chỉ tìm trong bảng điểm của SV trên đường dẫn: môn của SV khác coi như không tồn tại (404).</summary>
    private async Task<StudentCourse> FindOwnAsync(string studentId, long id, CancellationToken cancellationToken) =>
        await _db.StudentCourses.FirstOrDefaultAsync(sc => sc.StudentCourseId == id && sc.StudentId == studentId, cancellationToken)
        ?? throw new NotFoundException("Không tìm thấy học phần.");

    private async Task ApplyAsync(StudentCourse item, SaveStudentCourseRequest request, CancellationToken cancellationToken)
    {
        if (!await _db.Semesters.AnyAsync(s => s.SemesterId == request.SemesterId, cancellationToken))
        {
            throw new BusinessRuleException("Học kỳ chưa tồn tại. Tạo học kỳ ở trang Học kỳ trước.");
        }

        // Xác định môn: danh mục hay môn cá nhân
        Course? catalog = null;
        if (request.CourseId is { } courseId)
        {
            catalog = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseId == courseId, cancellationToken)
                      ?? throw new BusinessRuleException("Môn học không có trong danh mục.");
        }
        else
        {
            // Bảng điểm Khảo thí chỉ có TÊN môn -> ghép với danh mục khi trùng đúng 1 môn và môn đó đã có tín chỉ
            var name = CourseRules.NormalizeName(request.CourseName!);
            var matches = await _db.Courses.AsNoTracking()
                .Where(c => c.Name == name && c.Credits != null)
                .Take(2)
                .ToListAsync(cancellationToken);
            if (matches.Count == 1)
            {
                catalog = matches[0];
            }
        }

        if (catalog is not null)
        {
            item.CourseId = catalog.CourseId;
            item.CustomCode = null;
            item.CustomName = null;
            item.CustomCredits = null;
            item.CustomCountsTowardGpa = null;
        }
        else
        {
            if (request.Credits is null)
            {
                throw new BusinessRuleException("Môn không có trong danh mục phải nhập số tín chỉ (1-15).");
            }

            var name = CourseRules.NormalizeName(request.CourseName!);
            item.CourseId = null;
            item.CustomCode = null;
            item.CustomName = name;
            item.CustomCredits = request.Credits;
            item.CustomCountsTowardGpa = !GradeRules.LooksNonGpa(name); // GDTC, GDQP không tính GPA
        }

        // Không trùng môn trong cùng học kỳ
        var id = item.StudentCourseId; // 0 khi thêm mới
        var duplicate = await _db.StudentCourses.AnyAsync(sc =>
            sc.StudentId == item.StudentId
            && sc.SemesterId == request.SemesterId
            && sc.StudentCourseId != id
            && (item.CourseId != null ? sc.CourseId == item.CourseId : sc.CourseId == null && sc.CustomName == item.CustomName),
            cancellationToken);
        if (duplicate)
        {
            throw new ConflictException("Môn học đã tồn tại trong học kỳ này.");
        }

        // Điểm
        var special = string.IsNullOrWhiteSpace(request.SpecialGradeCode)
            ? null
            : request.SpecialGradeCode.Trim().ToUpperInvariant();

        item.SemesterId = request.SemesterId;
        item.ComponentScore1 = request.TP1;
        item.ComponentScore2 = request.TP2;
        item.FinalExamScore = request.FinalExam;
        item.SpecialGradeCode = special;
        item.StudyStatus = DetermineStatus(request.TP1, request.TP2, request.FinalExam, special);

        var now = _timeProvider.GetVietnamNow();
        item.UpdatedAt = now;
        if (id == 0)
        {
            item.CreatedAt = now;
        }
    }

    /// <summary>Giống bản cũ: có mã N -> đang học; đủ 3 điểm -> hoàn thành; có 1-2 điểm -> đang học; chưa có gì -> dự định.</summary>
    private static string DetermineStatus(decimal? tp1, decimal? tp2, decimal? exam, string? special)
    {
        if (special is not null)
        {
            return StudyStatuses.Studying;
        }

        if (tp1 is not null && tp2 is not null && exam is not null)
        {
            return StudyStatuses.Completed;
        }

        return tp1 is not null || tp2 is not null || exam is not null
            ? StudyStatuses.Studying
            : StudyStatuses.Planned;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("Môn học đã tồn tại trong học kỳ này."); // 2 request cùng lúc
        }
    }
}
