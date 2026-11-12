namespace HoTroSinhVien.Entities;

/// <summary>Thông báo chung do quản trị viên gửi (bảng announcements).
/// Khi gửi, mỗi sinh viên nhận được một dòng trong notifications trỏ về thông báo này.</summary>
public class Announcement
{
    public int AnnouncementId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    /// <summary>ALL | MAJOR | COHORT.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Mã ngành (CT) hoặc khóa (CT8); null khi gửi tất cả.</summary>
    public string? TargetValue { get; set; }

    /// <summary>Số sinh viên nhận lúc gửi.</summary>
    public int RecipientCount { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public User Creator { get; set; } = null!;

    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
