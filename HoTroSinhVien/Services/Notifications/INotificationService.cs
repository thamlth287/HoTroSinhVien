using HoTroSinhVien.Dtos.Notifications;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>Hộp thông báo trên web của người dùng đang đăng nhập (chỉ thông báo của chính mình).</summary>
public interface INotificationService
{
    Task<NotificationListResponse> ListAsync(string userId, bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<UnreadCountResponse> UnreadCountAsync(string userId, CancellationToken cancellationToken = default);

    Task<NotificationResponse> MarkReadAsync(string userId, long id, CancellationToken cancellationToken = default);

    Task<UnreadCountResponse> MarkAllReadAsync(string userId, CancellationToken cancellationToken = default);
}
