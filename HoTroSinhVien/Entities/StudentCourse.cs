namespace HoTroSinhVien.Entities;

public class StudentCourse
{
    public long StudentCourseId { get; set; }

    /// <summary>Mã sinh viên = users.user_id.</summary>
    public string StudentId { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>Môn trong danh mục; null = môn cá nhân.</summary>
    public int? CourseId { get; set; }

    /// <summary>Môn cá nhân: mã HP nếu biết (in hoa).</summary>
    public string? CustomCode { get; set; }

    /// <summary>Môn cá nhân: tên môn (bắt buộc).</summary>
    public string? CustomName { get; set; }

    /// <summary>Môn cá nhân: số tín chỉ (bắt buộc).</summary>
    public byte? CustomCredits { get; set; }

    /// <summary>Môn cá nhân: có tính GPA không (máy chủ tự đặt theo tên môn GDTC/GDQP).</summary>
    public bool? CustomCountsTowardGpa { get; set; }

    /// <summary>PLANNED | STUDYING | COMPLETED - máy chủ tự xác định theo điểm đã nhập.</summary>
    public string StudyStatus { get; set; } = "PLANNED";

    public decimal? ComponentScore1 { get; set; }

    public decimal? ComponentScore2 { get; set; }

    public decimal? FinalExamScore { get; set; }

    /// <summary>N100, N25… thay cho điểm thi.</summary>
    public string? SpecialGradeCode { get; set; }

    /// <summary>Điểm quá trình - cột tính toán của SQL Server (chỉ đọc).</summary>
    public decimal? ComponentScore { get; private set; }

    /// <summary>Điểm học phần - cột tính toán của SQL Server (chỉ đọc).</summary>
    public decimal? CourseScore { get; private set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public User Student { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public Course? Course { get; set; }
}
