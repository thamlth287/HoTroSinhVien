namespace HoTroSinhVien.Entities;

/// <summary>Lớp học phần dự kiến mở trong một học kỳ (bảng course_sections).</summary>
public class CourseSection
{
    public int SectionId { get; set; }

    public int SemesterId { get; set; }

    public int CourseId { get; set; }

    /// <summary>Tên lớp học phần như trên lịch của trường.</summary>
    public string SectionCode { get; set; } = string.Empty;

    public string? LecturerName { get; set; }

    /// <summary>Sĩ số tối đa, null = chưa rõ.</summary>
    public short? Capacity { get; set; }

    /// <summary>PLANNED | CANCELLED.</summary>
    public string Status { get; set; } = "PLANNED";

    /// <summary>Nhóm khóa theo tên sheet trong file lịch toàn khóa, VD "AT21-CT9-DT8".</summary>
    public string? CohortGroup { get; set; }

    public string? Note { get; set; }

    /// <summary>ADMIN (Admin nhập tay / từ file) | QLDT (tự lấy từ QLĐT khi sinh viên đồng bộ - ).</summary>
    public string Source { get; set; } = "ADMIN";

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Semester Semester { get; set; } = null!;

    public Course Course { get; set; } = null!;

    public List<SectionSession> Sessions { get; set; } = new();
}
