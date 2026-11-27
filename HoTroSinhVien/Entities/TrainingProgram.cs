namespace HoTroSinhVien.Entities;

/// <summary>Chương trình đào tạo / kế hoạch giảng dạy theo kỳ của một chuyên ngành hoặc định hướng
/// (bảng training_programs). Mỗi sheet của file kế hoạch giảng dạy là một chương trình.</summary>
public class TrainingProgram
{
    public int ProgramId { get; set; }

    /// <summary>Tên chương trình, VD "CNTT - Trí tuệ nhân tạo ứng dụng". Duy nhất.</summary>
    public string Name { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public List<ElectiveGroup> ElectiveGroups { get; set; } = new();

    public List<ProgramCourse> Courses { get; set; } = new();
}
