namespace HoTroSinhVien.Entities;

/// <summary>Nhóm học phần tự chọn của một chương trình (bảng elective_groups).
/// Dòng "Lựa chọn (chọn 1)" trong file là một nhóm, KHÔNG phải môn học.</summary>
public class ElectiveGroup
{
    public int GroupId { get; set; }

    public int ProgramId { get; set; }

    /// <summary>Học kỳ theo kế hoạch (1..12).</summary>
    public byte SemesterNo { get; set; }

    /// <summary>VD "Lựa chọn (chọn 1)", "Tự chọn cơ sở ngành".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Mã nhóm nếu tài liệu có ghi (VD LLLM2). Lưu riêng, không đụng mã môn.</summary>
    public string? GroupCode { get; set; }

    /// <summary>Số tín chỉ phải tích luỹ trong nhóm.</summary>
    public byte CreditsRequired { get; set; }

    public string? Note { get; set; }

    public TrainingProgram Program { get; set; } = null!;

    public List<ProgramCourse> Courses { get; set; } = new();
}
