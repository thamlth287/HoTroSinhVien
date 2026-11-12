namespace HoTroSinhVien.Entities;

/// <summary>Trình duyệt đang mở trang web (bảng visitor_presences) - chức năng H6, BR-24.</summary>
public class VisitorPresence
{
    public Guid VisitorId { get; set; }

    /// <summary>Null = khách chưa đăng nhập.</summary>
    public string? UserId { get; set; }

    public string? UserAgent { get; set; }

    public DateTime FirstSeenAt { get; set; }

    public DateTime LastSeenAt { get; set; }
}
