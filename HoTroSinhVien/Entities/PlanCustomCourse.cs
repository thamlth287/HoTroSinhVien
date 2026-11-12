namespace HoTroSinhVien.Entities;

/// <summary>Môn cá nhân sinh viên tự thêm vào phương án để xem cùng các lớp của trường (bảng plan_custom_courses).</summary>
public class PlanCustomCourse
{
    public int CustomCourseId { get; set; }

    public int PlanId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }

    public SchedulePlan Plan { get; set; } = null!;

    public List<PlanCustomSession> Sessions { get; set; } = new();
}
