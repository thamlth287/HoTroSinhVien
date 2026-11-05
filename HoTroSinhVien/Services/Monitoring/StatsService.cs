using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin.Stats;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>
/// Mọi phép đếm/trung bình đều chạy trong SQL Server (GROUP BY, COUNT, AVG),
/// chỉ kết quả đã gộp mới được tải về -> nhanh kể cả khi bảng nhật ký có hàng trăm nghìn dòng.
/// </summary>
public class StatsService : IStatsService
{
    private readonly AppDbContext _db;
    private readonly IPresenceService _presenceService;
    private readonly TimeProvider _timeProvider;

    public StatsService(AppDbContext db, IPresenceService presenceService, TimeProvider timeProvider)
    {
        _db = db;
        _presenceService = presenceService;
        _timeProvider = timeProvider;
    }

    // ===================== H1 - TỔNG QUAN =====================

    public async Task<StatsOverviewResponse> GetOverviewAsync(StatsRangeQuery query, CancellationToken cancellationToken = default)
    {
        var (from, to, start, end) = ResolveRange(query);

        // Số tài khoản theo vai trò + trạng thái: 1 câu GROUP BY
        var accountGroups = await _db.Users.AsNoTracking()
            .GroupBy(u => new { u.Role, u.Status })
            .Select(g => new { g.Key.Role, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountOf(string role, string? status = null) =>
            accountGroups.Where(g => g.Role == role && (status == null || g.Status == status)).Sum(g => g.Count);

        var accounts = new AccountCounts(
            CountOf(UserRoles.Student),
            CountOf(UserRoles.Student, UserStatuses.Active),
            CountOf(UserRoles.Student, UserStatuses.Pending),
            CountOf(UserRoles.Student, UserStatuses.Locked),
            CountOf(UserRoles.Admin));

        var newRegistrations = await _db.Users.AsNoTracking()
            .CountAsync(u => u.Role == UserRoles.Student && u.CreatedAt >= start && u.CreatedAt < end, cancellationToken);

        var logins = _db.LoginHistories.AsNoTracking().Where(h => h.AttemptedAt >= start && h.AttemptedAt < end);
        var loginSummary = new LoginSummary(
            await logins.CountAsync(h => h.IsSuccess, cancellationToken),
            await logins.CountAsync(h => !h.IsSuccess, cancellationToken),
            await logins.Where(h => h.IsSuccess && h.UserId != null).Select(h => h.UserId).Distinct().CountAsync(cancellationToken));

        // Gộp toàn bộ khoảng ngày thành 1 nhóm -> 1 câu SQL trả về mọi con số; không có dòng nào -> null
        var requestTotals = await _db.ApiRequestLogs.AsNoTracking()
            .Where(l => l.OccurredAt >= start && l.OccurredAt < end)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                ClientErrors = g.Count(l => l.StatusCode >= 400 && l.StatusCode < 500),
                ServerErrors = g.Count(l => l.StatusCode >= 500),
                AvgMs = g.Average(l => (double)l.DurationMs),
                MaxMs = g.Max(l => l.DurationMs)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var requestSummary = requestTotals is null
            ? new RequestSummary(0, 0, 0, 0, 0, 0)
            : new RequestSummary(
                requestTotals.Total,
                requestTotals.ClientErrors,
                requestTotals.ServerErrors,
                Math.Round(requestTotals.ServerErrors * 100.0 / requestTotals.Total, 2),
                Math.Round(requestTotals.AvgMs, 1),
                requestTotals.MaxMs);

        var online = await _presenceService.GetOnlineStatsAsync(cancellationToken);

        return new StatsOverviewResponse(from, to, accounts, newRegistrations, loginSummary, requestSummary,
            online.OnlineUsers, online.OnlineBrowsers);
    }

    // ===================== H4 - ĐĂNG NHẬP THEO NGÀY =====================

    public async Task<LoginDailyResponse> GetLoginDailyAsync(StatsRangeQuery query, CancellationToken cancellationToken = default)
    {
        var (from, to, start, end) = ResolveRange(query);
        var logins = _db.LoginHistories.AsNoTracking().Where(h => h.AttemptedAt >= start && h.AttemptedAt < end);

        var rows = await logins
            .GroupBy(h => h.AttemptedAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                Success = g.Count(h => h.IsSuccess),
                Failed = g.Count(h => !h.IsSuccess),
                DistinctUsers = g.Where(h => h.IsSuccess && h.UserId != null).Select(h => h.UserId).Distinct().Count()
            })
            .ToListAsync(cancellationToken);

        var byDate = rows.ToDictionary(r => DateOnly.FromDateTime(r.Date));
        var days = EachDay(from, to)
            .Select(d => byDate.TryGetValue(d, out var r)
                ? new LoginDailyItem(d, r.Success, r.Failed, r.DistinctUsers)
                : new LoginDailyItem(d, 0, 0, 0))
            .ToList();

        // Sắp xếp trên dữ liệu ẩn danh rồi mới tạo record -> EF Core dịch được sang SQL
        var reasons = await logins
            .Where(h => !h.IsSuccess && h.FailureReason != null)
            .GroupBy(h => h.FailureReason!)
            .Select(g => new { Reason = g.Key, Count = g.Count() })
            .OrderByDescending(r => r.Count)
            .Select(r => new FailureReasonItem(r.Reason, r.Count))
            .ToListAsync(cancellationToken);

        return new LoginDailyResponse(from, to, days, reasons);
    }

    // ===================== H7 - THEO CHỨC NĂNG =====================

    public async Task<IReadOnlyList<EndpointStatItem>> GetEndpointStatsAsync(EndpointStatsQuery query, CancellationToken cancellationToken = default)
    {
        var (_, _, start, end) = ResolveRange(query);

        var grouped = _db.ApiRequestLogs.AsNoTracking()
            .Where(l => l.OccurredAt >= start && l.OccurredAt < end)
            .GroupBy(l => new { l.HttpMethod, l.RouteTemplate })
            .Select(g => new
            {
                g.Key.HttpMethod,
                g.Key.RouteTemplate,
                Calls = g.Count(),
                DistinctUsers = g.Where(l => l.UserId != null).Select(l => l.UserId).Distinct().Count(),
                AvgMs = g.Average(l => (double)l.DurationMs),
                MaxMs = g.Max(l => l.DurationMs),
                ClientErrors = g.Count(l => l.StatusCode >= 400 && l.StatusCode < 500),
                ServerErrors = g.Count(l => l.StatusCode >= 500)
            });

        grouped = query.Sort switch
        {
            EndpointStatsQuery.SortBySlowest => grouped.OrderByDescending(x => x.AvgMs).ThenByDescending(x => x.Calls),
            EndpointStatsQuery.SortByErrors => grouped.OrderByDescending(x => x.ServerErrors).ThenByDescending(x => x.Calls),
            _ => grouped.OrderByDescending(x => x.Calls).ThenBy(x => x.RouteTemplate)
        };

        var rows = await grouped.Take(query.Top).ToListAsync(cancellationToken);

        return rows
            .Select(x => new EndpointStatItem(x.HttpMethod, x.RouteTemplate, x.Calls, x.DistinctUsers,
                Math.Round(x.AvgMs, 1), x.MaxMs, x.ClientErrors, x.ServerErrors))
            .ToList();
    }

    public async Task<RequestTrafficResponse> GetRequestTrafficAsync(StatsRangeQuery query, CancellationToken cancellationToken = default)
    {
        var (from, to, start, end) = ResolveRange(query);
        var logs = _db.ApiRequestLogs.AsNoTracking().Where(l => l.OccurredAt >= start && l.OccurredAt < end);

        var dailyRows = await logs
            .GroupBy(l => l.OccurredAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                Total = g.Count(),
                ServerErrors = g.Count(l => l.StatusCode >= 500),
                AvgMs = g.Average(l => (double)l.DurationMs),
                DistinctUsers = g.Where(l => l.UserId != null).Select(l => l.UserId).Distinct().Count()
            })
            .ToListAsync(cancellationToken);

        var byDate = dailyRows.ToDictionary(r => DateOnly.FromDateTime(r.Date));
        var days = EachDay(from, to)
            .Select(d => byDate.TryGetValue(d, out var r)
                ? new RequestDailyItem(d, r.Total, r.ServerErrors, Math.Round(r.AvgMs, 1), r.DistinctUsers)
                : new RequestDailyItem(d, 0, 0, 0, 0))
            .ToList();

        var hourRows = await logs
            .GroupBy(l => l.OccurredAt.Hour)
            .Select(g => new { Hour = g.Key, Total = g.Count() })
            .ToListAsync(cancellationToken);

        var byHour = hourRows.ToDictionary(r => r.Hour, r => r.Total);
        var hours = Enumerable.Range(0, 24)
            .Select(h => new RequestHourItem(h, byHour.GetValueOrDefault(h)))
            .ToList();

        return new RequestTrafficResponse(from, to, days, hours);
    }

    // ===================== H4 - NHẬT KÝ ĐĂNG NHẬP =====================

    public async Task<PagedResponse<LoginHistoryItem>> GetLoginHistoriesAsync(LoginHistoryQuery query, CancellationToken cancellationToken = default)
    {
        var (_, _, start, end) = ResolveRange(query);
        var histories = _db.LoginHistories.AsNoTracking().Where(h => h.AttemptedAt >= start && h.AttemptedAt < end);

        if (!string.IsNullOrWhiteSpace(query.UserId))
        {
            var keyword = query.UserId.Trim();
            histories = histories.Where(h => h.UsernameAttempted.Contains(keyword));
        }

        if (query.IsSuccess is { } isSuccess)
        {
            histories = histories.Where(h => h.IsSuccess == isSuccess);
        }

        var totalCount = await histories.CountAsync(cancellationToken);
        var items = await histories
            .OrderByDescending(h => h.AttemptedAt)
            .ThenByDescending(h => h.LoginHistoryId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(h => new LoginHistoryItem(h.LoginHistoryId, h.UserId, h.UsernameAttempted, h.IsSuccess,
                h.FailureReason, h.IpAddress, h.UserAgent, h.AttemptedAt))
            .ToListAsync(cancellationToken);

        return new PagedResponse<LoginHistoryItem>(items, query.Page, query.PageSize, totalCount);
    }

    // ===================== Hàm dùng chung =====================

    /// <summary>
    /// Bỏ trống -> 7 ngày gần nhất. Trả về cả khoảng thời điểm [start, end) để lọc:
    /// start = 00:00 ngày from, end = 00:00 ngày SAU ngày to (lấy trọn ngày to).
    /// </summary>
    private (DateOnly From, DateOnly To, DateTime Start, DateTime End) ResolveRange(StatsRangeQuery query)
    {
        var today = DateOnly.FromDateTime(_timeProvider.GetVietnamNow());
        var to = query.To ?? today;
        var from = query.From ?? to.AddDays(-6);
        return (from, to, from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    private static IEnumerable<DateOnly> EachDay(DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            yield return day;
        }
    }
}