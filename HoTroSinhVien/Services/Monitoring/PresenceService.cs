using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Presence;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Options;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>
/// Mỗi trình duyệt = 1 dòng visitor_presences (khoá chính = VisitorId).
/// Heartbeat chỉ cập nhật last_seen_at -> bảng không phình theo số lần gọi.
/// </summary>
public class PresenceService : IPresenceService
{
    private const int MaxListedUsers = 100;

    private readonly AppDbContext _db;
    private readonly PresenceOptions _options;
    private readonly TimeProvider _timeProvider;

    public PresenceService(AppDbContext db, IOptions<PresenceOptions> options, TimeProvider timeProvider)
    {
        _db = db;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public async Task<HeartbeatResponse> RecordHeartbeatAsync(Guid visitorId, string? userId, string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        userAgent = userAgent is { Length: > 255 } ? userAgent[..255] : userAgent;

        // Thường gặp nhất: trình duyệt đã có -> 1 câu UPDATE, không cần tải dòng lên
        var updated = await UpdateExistingAsync(visitorId, userId, userAgent, now, cancellationToken);

        if (updated == 0)
        {
            // Lần đầu thấy trình duyệt này -> INSERT
            _db.VisitorPresences.Add(new VisitorPresence
            {
                VisitorId = visitorId,
                UserId = userId,
                UserAgent = userAgent,
                FirstSeenAt = now,
                LastSeenAt = now
            });

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // 2 tab cùng gửi heartbeat đầu tiên cùng lúc -> tab kia đã INSERT trước, chỉ cần UPDATE
                _db.ChangeTracker.Clear();
                await UpdateExistingAsync(visitorId, userId, userAgent, now, cancellationToken);
            }
        }

        return new HeartbeatResponse(_options.HeartbeatIntervalSeconds);
    }

    public async Task<OnlineStatsResponse> GetOnlineStatsAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var since = now.AddSeconds(-_options.OnlineWindowSeconds);

        var online = _db.VisitorPresences.AsNoTracking().Where(v => v.LastSeenAt >= since);

        var onlineBrowsers = await online.CountAsync(cancellationToken);
        var onlineGuests = await online.CountAsync(v => v.UserId == null, cancellationToken);

        var userGroups = online
            .Where(v => v.UserId != null)
            .GroupBy(v => v.UserId!)
            .Select(g => new { UserId = g.Key, Browsers = g.Count(), LastSeenAt = g.Max(v => v.LastSeenAt) });

        var onlineUsers = await userGroups.CountAsync(cancellationToken);

        // Sắp xếp TRƯỚC khi tạo OnlineUserItem để EF Core dịch được sang SQL (ORDER BY)
        var users = await userGroups
            .Join(_db.Users, g => g.UserId, u => u.UserId,
                (g, u) => new { u.UserId, u.FullName, u.Role, g.Browsers, g.LastSeenAt })
            .OrderByDescending(x => x.LastSeenAt)
            .ThenBy(x => x.UserId)
            .Take(MaxListedUsers)
            .Select(x => new OnlineUserItem(x.UserId, x.FullName, x.Role, x.Browsers, x.LastSeenAt))
            .ToListAsync(cancellationToken);

        return new OnlineStatsResponse(onlineBrowsers, onlineGuests, onlineUsers, _options.OnlineWindowSeconds, now, users);
    }

    private Task<int> UpdateExistingAsync(Guid visitorId, string? userId, string? userAgent, DateTime now,
        CancellationToken cancellationToken) =>
        _db.VisitorPresences
            .Where(v => v.VisitorId == visitorId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(v => v.LastSeenAt, now)
                .SetProperty(v => v.UserId, userId)          // đăng nhập / đăng xuất -> cập nhật theo
                .SetProperty(v => v.UserAgent, userAgent), cancellationToken);
}