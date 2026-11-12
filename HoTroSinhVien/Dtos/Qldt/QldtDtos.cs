using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Qldt;

/// <summary>Mã sinh viên + mật khẩu QLĐT do sinh viên nhập MỖI lần kết nối (giống ô đăng nhập của QLĐT).</summary>
public class QldtLoginRequest
{
    [Required(ErrorMessage = "Nhập mã sinh viên.")]
    [StringLength(20, ErrorMessage = "Mã sinh viên tối đa {1} ký tự.")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập mật khẩu QLĐT.")]
    [StringLength(100, ErrorMessage = "Mật khẩu QLĐT tối đa {1} ký tự.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Kết quả kết nối thử: chỉ mã SV và họ tên đọc được từ QLĐT.</summary>
public record QldtCheckResponse(string StudentCode, string FullName, string Message);

/// <summary>Một môn được đăng ký.</summary>
public record RegistrationCourseItem(
    string Name,
    byte? Credits,
    int? CourseId,
    string? CourseCode,
    int SectionCount,
    string? RegisteredSectionCode);

/// <summary>Danh sách môn được đăng ký của sinh viên trong một học kỳ.</summary>
public record RegistrationCoursesResponse(
    int SemesterId,
    string SemesterName,
    string SemesterDisplayName,
    DateTime? SyncedAt,
    IReadOnlyList<RegistrationCourseItem> Courses,
    string? Message,
    SectionSyncSummary? Sync);

/// <summary>Kết quả đọc lớp từ QLĐT.</summary>
public record SectionSyncSummary(
    int ClassesRead,
    int Created,
    int Updated,
    int Kept,
    IReadOnlyList<string> CoursesWithoutClasses,
    IReadOnlyList<string> CoursesCreated,
    IReadOnlyList<string> Warnings,
    int? RegisteredPlanId = null,
    bool RegisteredPlanCreated = false,
    int RegisteredSections = 0,
    int DeletedPlans = 0,
    int MovedCustomCourses = 0);

/// <summary>Kết quả lấy thời khoá biểu học kỳ hiện tại từ QLĐT.</summary>
public record TimetableSyncResponse(
    int SemesterId,
    string SemesterName,
    string SemesterDisplayName,
    int ClassesRead,
    int Created,
    int Updated,
    int Kept,
    int TimetableId,
    int Sections,
    IReadOnlyList<string> CoursesCreated,
    IReadOnlyList<string> Warnings,
    string Message);
