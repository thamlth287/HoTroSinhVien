using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin.Stats;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>Thống kê cho Admin (H1, H4, H7) - chỉ ĐỌC từ users, login_histories, api_request_logs.</summary>
public interface IStatsService
{
    Task<StatsOverviewResponse> GetOverviewAsync(StatsRangeQuery query, CancellationToken cancellationToken = default);

    Task<LoginDailyResponse> GetLoginDailyAsync(StatsRangeQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EndpointStatItem>> GetEndpointStatsAsync(EndpointStatsQuery query, CancellationToken cancellationToken = default);

    Task<RequestTrafficResponse> GetRequestTrafficAsync(StatsRangeQuery query, CancellationToken cancellationToken = default);

    Task<PagedResponse<LoginHistoryItem>> GetLoginHistoriesAsync(LoginHistoryQuery query, CancellationToken cancellationToken = default);
}