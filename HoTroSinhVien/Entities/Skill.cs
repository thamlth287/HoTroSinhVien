namespace HoTroSinhVien.Entities;

public class Skill
{
    public int SkillId { get; set; }
    public string SkillCode { get; set; } = "";
    public string SkillName { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
}

public class CourseSkillWeight
{
    public int CourseId { get; set; }
    public int SkillId { get; set; }
    public decimal Weight { get; set; }
    public string Source { get; set; } = "";
    public bool IsVerified { get; set; }
    public DateTime UpdatedAt { get; set; }
}
