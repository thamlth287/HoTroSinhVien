using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Notifications;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Notifications;

public class NotificationService : INotificationService
{
    private const int MaxPageSize = 50;

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public NotificationService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<NotificationListResponse> ListAsync(string userId, bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        var unread = await _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

        return new NotificationListResponse(items.Select(ToResponse).ToList(), total, unread, page, pageSize);
    }

    public async Task<UnreadCountResponse> UnreadCountAsync(string userId, CancellationToken cancellationToken = default) =>
        new(await _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken));

    public async Task<NotificationResponse> MarkReadAsync(string userId, long id, CancellationToken cancellationToken = default)
    {
        // Thông báo của người khác cũng báo "không tìm thấy"
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == id && x.UserId == userId, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy thông báo.");
        if (!n.IsRead)
        {
            n.IsRead = true;
            n.ReadAt = _timeProvider.GetVietnamNow();
            await _db.SaveChangesAsync(cancellationToken);
        }
        return ToResponse(n);
    }

    public async Task<UnreadCountResponse> MarkAllReadAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now), cancellationToken);
        return new UnreadCountResponse(0);
    }

    internal static NotificationResponse ToResponse(Notification n) =>
        new(n.NotificationId, n.NotificationType, n.Title, n.Content, n.ItemKind, n.StartsAt,
            n.Channel, n.DeliveryStatus, n.IsRead, n.CreatedAt, n.SentAt);
}
