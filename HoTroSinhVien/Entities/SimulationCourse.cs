namespace HoTroSinhVien.Entities;

/// <summary>Một môn trong bảng giả lập GPA (bảng simulation_courses).</summary>
public class SimulationCourse
{
    public long SimulationCourseId { get; set; }

    public long SimulationPlanId { get; set; }

    public int SemesterId { get; set; }

    /// <summary>Môn chép từ bảng điểm thật; null = môn dự kiến SV tự thêm.</summary>
    public long? SourceStudentCourseId { get; set; }

    public string? CourseCode { get; set; }

    public string CourseName { get; set; } = string.Empty;

    public byte? Credits { get; set; }

    public decimal? ComponentScore1 { get; set; }

    public decimal? ComponentScore2 { get; set; }

    public decimal? FinalExamScore { get; set; }

    public decimal? CourseScore { get; set; }

    public string? LetterGrade { get; set; }

    public string? ResultCode { get; set; }

    public bool IncludeInGpa { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public SimulationPlan Plan { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public StudentCourse? SourceStudentCourse { get; set; }
}
