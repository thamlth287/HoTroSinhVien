using HoTroSinhVien.Dtos.Presence;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>H6 - theo dõi số người đang mở trang web bằng heartbeat (BR-24).</summary>
public interface IPresenceService
{
    /// <summary>Ghi nhận trình duyệt còn đang mở trang. userId = null nếu là khách.</summary>
    Task<HeartbeatResponse> RecordHeartbeatAsync(Guid visitorId, string? userId, string? userAgent,
        CancellationToken cancellationToken = default);

    /// <summary>Đếm người đang mở trang trong cửa sổ OnlineWindowSeconds.</summary>
    Task<OnlineStatsResponse> GetOnlineStatsAsync(CancellationToken cancellationToken = default);
}