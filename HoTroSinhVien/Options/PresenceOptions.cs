using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>Cấu hình đếm người đang mở trang (mục "Presence") - H6, BR-24.</summary>
public class PresenceOptions
{
    public const string SectionName = "Presence";

    /// <summary>Trình duyệt gửi heartbeat bao lâu một lần (giây).</summary>
    [Range(10, 300)]
    public int HeartbeatIntervalSeconds { get; set; } = 30;

    /// <summary>Có heartbeat trong bao nhiêu giây gần nhất thì tính là "đang mở trang".</summary>
    [Range(20, 900)]
    public int OnlineWindowSeconds { get; set; } = 60;
}