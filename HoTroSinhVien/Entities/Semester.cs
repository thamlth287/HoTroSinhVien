namespace HoTroSinhVien.Entities;

/// <summary>
/// Học kỳ (bảng semesters) - D1. Danh mục dùng chung do Admin quản lý.
/// Luôn bắt đầu thứ Hai, kết thúc Chủ nhật -> tuần học = (ngày - StartDate) / 7 + 1.
/// Module D (lớp học phần, lịch) và Module E (điểm, GPA) cùng tham chiếu bảng này.
/// </summary>
public class Semester
{
    public int SemesterId { get; set; }

    /// <summary>Tên hiển thị, VD "HK1 2026-2027". Duy nhất.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Ngày bắt đầu (thứ Hai của tuần 1).</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Ngày kết thúc (Chủ nhật của tuần cuối).</summary>
    public DateOnly EndDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}