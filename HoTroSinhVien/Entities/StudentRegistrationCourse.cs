namespace HoTroSinhVien.Entities;

/// <summary>
/// Môn sinh viên được đăng ký trong một học kỳ, đọc từ trang Đăng ký học của QLĐT (bảng student_registration_courses) - D4.3.
/// Mỗi lần đồng bộ thay TOÀN BỘ danh sách của sinh viên trong học kỳ đó.
/// </summary>
public class StudentRegistrationCourse
{
    public int RegistrationCourseId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>Tên môn như QLĐT ghi.</summary>
    public string CourseName { get; set; } = string.Empty;

    public byte? Credits { get; set; }

    /// <summary>Môn tương ứng trong danh mục (khớp theo mã HP hoặc tên). NULL = danh mục chưa có môn này.</summary>
    public int? CourseId { get; set; }

    /// <summary>Mã nội bộ (GUID) của môn trên QLĐT - dùng ở bước đọc lớp của từng môn (D4.4).</summary>
    public string QldtValue { get; set; } = string.Empty;

    /// <summary>Lớp sinh viên ĐÃ đăng ký cho môn này trên QLĐT (nếu có) - dùng ở D4.5.</summary>
    public string? RegisteredSectionCode { get; set; }

    public DateTime SyncedAt { get; set; }

    public User Student { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public Course? Course { get; set; }
}
