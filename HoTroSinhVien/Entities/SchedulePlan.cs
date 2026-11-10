namespace HoTroSinhVien.Entities;

/// <summary>
/// Một phương án thời khoá biểu (TKB ảo) của sinh viên trong một học kỳ (bảng schedule_plans) - D4.
/// Sinh viên tạo nhiều phương án để so sánh, chọn một phương án làm chính.
/// </summary>
public class SchedulePlan
{
    public int PlanId { get; set; }

    /// <summary>Mã sinh viên = users.user_id. Luôn lấy từ token, không nhận từ client.</summary>
    public string StudentId { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>VD "Phương án A". Không trùng trong cùng học kỳ của một sinh viên.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Phương án chính: mỗi sinh viên tối đa 1 phương án chính trong một học kỳ.</summary>
    public bool IsPrimary { get; set; }

    public string? Note { get; set; }

    /// <summary>
    /// MANUAL (sinh viên tự lập) | QLDT (hệ thống tạo từ các lớp đã đăng ký trên QLĐT - D4.5).
    /// Phương án QLDT: mỗi SV tối đa 1 cái / học kỳ; lớp do QLĐT quyết định nên sinh viên không thêm/bỏ lớp.
    /// </summary>
    public string Source { get; set; } = "MANUAL";

    /// <summary>Lần đồng bộ QLĐT gần nhất (chỉ phương án QLDT).</summary>
    public DateTime? SyncedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public User Student { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public List<PlanSection> Sections { get; set; } = new();

    /// <summary>Môn cá nhân (D4b).</summary>
    public List<PlanCustomCourse> CustomCourses { get; set; } = new();
}
