namespace HoTroSinhVien.Entities;

/// <summary>Học kỳ (bảng semesters).</summary>
public class Semester
{
    public int SemesterId { get; set; }

    /// <summary>Tên hiển thị, VD "HK1 2026-2027".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Ngày bắt đầu (thứ Hai của tuần 1).</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Ngày kết thúc (Chủ nhật của tuần cuối).</summary>
    public DateOnly EndDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
