namespace HoTroSinhVien.Entities;

/// <summary>
/// Trình duyệt đang mở trang web (bảng visitor_presences) - chức năng H6, BR-24.
/// Mỗi trình duyệt có một VisitorId ngẫu nhiên; heartbeat cập nhật LastSeenAt.
/// </summary>
public class VisitorPresence
{
    public Guid VisitorId { get; set; }

    /// <summary>Null = khách chưa đăng nhập.</summary>
    public string? UserId { get; set; } = string.Empty;

    public string? UserAgent { get; set; }

    public DateTime FirstSeenAt { get; set; }

    public DateTime LastSeenAt { get; set; }
}