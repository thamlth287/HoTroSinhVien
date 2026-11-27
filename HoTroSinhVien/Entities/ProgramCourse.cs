namespace HoTroSinhVien.Entities;

/// <summary>Môn thuộc chương trình đào tạo (bảng program_courses).
/// Bắt buộc / tự chọn là thuộc tính của môn TRONG chương trình, không phải của môn.</summary>
public class ProgramCourse
{
    public int ProgramCourseId { get; set; }

    public int ProgramId { get; set; }

    public int CourseId { get; set; }

    /// <summary>Học kỳ theo kế hoạch (1..12).</summary>
    public byte SemesterNo { get; set; }

    /// <summary>REQUIRED | ELECTIVE.</summary>
    public string Requirement { get; set; } = "REQUIRED";

    /// <summary>Nhóm tự chọn; bắt buộc có khi Requirement = ELECTIVE, null khi REQUIRED.</summary>
    public int? GroupId { get; set; }

    /// <summary>Hướng tốt nghiệp: null = chung; DO_AN | THI_TN cho học kỳ cuối.</summary>
    public string? Track { get; set; }

    /// <summary>Thứ tự trong học kỳ (cột TT của file).</summary>
    public short SortOrder { get; set; }

    public TrainingProgram Program { get; set; } = null!;

    public Course Course { get; set; } = null!;

    public ElectiveGroup? Group { get; set; }
}
