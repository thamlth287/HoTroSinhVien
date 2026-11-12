namespace HoTroSinhVien.Entities;

/// <summary>Thông báo trong hộp thông báo trên web + trạng thái gửi email (bảng notifications) - UC17.</summary>
public class Notification
{
    public long NotificationId { get; set; }

    public string UserId { get; set; } = string.Empty;

    /// <summary>SCHEDULE_REMINDER | SYSTEM | ANNOUNCEMENT | FEEDBACK.</summary>
    public string NotificationType { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    /// <summary>SECTION | PERSONAL (chỉ với SCHEDULE_REMINDER).</summary>
    public string? ItemKind { get; set; }

    /// <summary>section_id hoặc event_id của lịch cá nhân.</summary>
    public int? ItemId { get; set; }

    /// <summary>Giờ bắt đầu buổi được nhắc (giờ VN).</summary>
    public DateTime? StartsAt { get; set; }

    /// <summary>WEB | EMAIL | BOTH.</summary>
    public string Channel { get; set; } = string.Empty;

    /// <summary>NOT_REQUIRED | PENDING | SENT | FAILED.</summary>
    public string DeliveryStatus { get; set; } = string.Empty;

    public byte RetryCount { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>Thời điểm cần gửi.</summary>
    public DateTime ScheduledAt { get; set; }

    public DateTime? SentAt { get; set; }

    public bool IsRead { get; set; }

    public DateTime? ReadAt { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Thông báo chung gốc (chỉ với ANNOUNCEMENT).</summary>
    public int? AnnouncementId { get; set; }

    public User User { get; set; } = null!;

    public Announcement? Announcement { get; set; }
}
