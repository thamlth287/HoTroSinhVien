using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Qldt;

/// <summary>
/// Mã sinh viên + mật khẩu QLĐT do sinh viên nhập MỖI lần kết nối (giống ô đăng nhập của QLĐT).
/// Mật khẩu không lưu, không ghi log, không trả lại.
/// Mã sinh viên KHÔNG được tin: máy chủ bắt buộc nó trùng mã SV trong token (chống dùng tài khoản QLĐT người khác).
/// </summary>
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

/// <summary>Một môn được đăng ký (D4.3).</summary>
/// <param name="CourseId">Môn trong danh mục; null = danh mục chưa có (chưa có lớp để chọn).</param>
/// <param name="SectionCount">Số lớp của môn trong học kỳ (theo danh sách lớp Admin đã nhập).</param>
/// <param name="RegisteredSectionCode">Lớp đã đăng ký trên QLĐT, nếu có.</param>
public record RegistrationCourseItem(
    string Name,
    byte? Credits,
    int? CourseId,
    string? CourseCode,
    int SectionCount,
    string? RegisteredSectionCode);

/// <summary>Danh sách môn được đăng ký của sinh viên trong một học kỳ (D4.3).</summary>
/// <param name="SyncedAt">Lần đồng bộ gần nhất; null = chưa đồng bộ.</param>
/// <param name="Message">Thông báo kết quả (chỉ có khi vừa đồng bộ).</param>
/// <param name="Sync">Chi tiết lớp đọc được từ QLĐT (chỉ có khi vừa đồng bộ).</param>
public record RegistrationCoursesResponse(
    int SemesterId,
    string SemesterName,
    string SemesterDisplayName,
    DateTime? SyncedAt,
    IReadOnlyList<RegistrationCourseItem> Courses,
    string? Message,
    SectionSyncSummary? Sync);

/// <summary>Kết quả đọc lớp từ QLĐT (D4.4).</summary>
/// <param name="ClassesRead">Số lớp đọc được (bảng lớp của từng môn + lớp đã đăng ký).</param>
/// <param name="Created">Lớp mới thêm vào hệ thống (nguồn QLDT).</param>
/// <param name="Updated">Lớp nguồn QLDT được cập nhật lịch.</param>
/// <param name="Kept">Lớp Admin đã nhập: giữ nguyên lịch.</param>
/// <param name="CoursesWithoutClasses">Môn mà QLĐT không hiển thị lớp (thường do ngoài đợt đăng ký).</param>
/// <param name="CoursesCreated">Môn mới thêm vào danh mục.</param>
/// <param name="Warnings">Lớp bị bỏ qua và lý do.</param>
/// <param name="RegisteredPlanId">Phương án "Đã đăng ký trên QLĐT" (D4.5); null = QLĐT chưa ghi nhận lớp nào bạn đã đăng ký.</param>
/// <param name="RegisteredPlanCreated">true = phương án vừa được tạo lần đầu (và được đặt làm phương án chính).</param>
/// <param name="RegisteredSections">Số lớp trong phương án đó.</param>
/// <param name="DeletedPlans">Số phương án thử bị xoá vì đã đăng ký thật trên QLĐT.</param>
/// <param name="MovedCustomCourses">Số môn cá nhân chuyển từ phương án thử sang lịch đã đăng ký.</param>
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

/// <summary>Kết quả lấy thời khoá biểu học kỳ hiện tại từ QLĐT (D5).</summary>
/// <param name="ClassesRead">Số lớp đọc được trong thời khoá biểu.</param>
/// <param name="Created">Lớp mới thêm vào hệ thống (nguồn QLDT).</param>
/// <param name="Updated">Lớp nguồn QLDT được cập nhật lịch.</param>
/// <param name="Kept">Lớp Admin đã nhập: giữ nguyên lịch.</param>
/// <param name="TimetableId">Thời khoá biểu của SV trong học kỳ (bảng student_timetables, riêng của Lịch học).</param>
/// <param name="Sections">Số lớp trong thời khoá biểu.</param>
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
