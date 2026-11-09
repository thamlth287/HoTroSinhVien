namespace HoTroSinhVien.Entities;

/// <summary>Lớp học phần sinh viên chọn vào một phương án (bảng plan_sections) - D4.</summary>
public class PlanSection
{
    public int PlanId { get; set; }

    public int SectionId { get; set; }

    public DateTime AddedAt { get; set; }

    public SchedulePlan Plan { get; set; } = null!;

    public CourseSection Section { get; set; } = null!;
}
