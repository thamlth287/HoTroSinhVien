namespace HoTroSinhVien.Entities;

/// <summary>Bảng giả lập GPA của một sinh viên: bản sao bảng điểm để thử sửa điểm, thêm môn dự kiến (bảng simulation_plans).</summary>
public class SimulationPlan
{
    public long SimulationPlanId { get; set; }

    /// <summary>Mỗi SV một bảng giả lập.</summary>
    public string StudentId { get; set; } = string.Empty;

    /// <summary>Bảng điểm lúc tạo (JSON) để "Khôi phục bản gốc".</summary>
    public string? InitialSnapshotJson { get; set; }

    public decimal TargetGpa { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public User Student { get; set; } = null!;

    public List<SimulationCourse> Courses { get; set; } = [];
}
