using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin.Stats;
using HoTroSinhVien.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Thống kê hệ thống cho Admin (H1, H4, H7).</summary>
[ApiController]
[Route("api/admin/stats")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: thống kê")]
public class AdminStatsController : ControllerBase
{
    private readonly IStatsService _statsService;

    public AdminStatsController(IStatsService statsService)
    {
        _statsService = statsService;
    }

    /// <summary>Tổng quan: tài khoản, đăng ký mới, đăng nhập, request, đang online.</summary>
    [HttpGet("overview")]
    [ProducesResponseType<StatsOverviewResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StatsOverviewResponse>> Overview(
        [FromQuery] StatsRangeQuery query, CancellationToken cancellationToken)
        => Ok(await _statsService.GetOverviewAsync(query, cancellationToken));

    /// <summary>Số lần đăng nhập thành công/thất bại theo ngày và lý do thất bại.</summary>
    [HttpGet("logins/daily")]
    [ProducesResponseType<LoginDailyResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<LoginDailyResponse>> LoginDaily(
        [FromQuery] StatsRangeQuery query, CancellationToken cancellationToken)
        => Ok(await _statsService.GetLoginDailyAsync(query, cancellationToken));

    /// <summary>Nhật ký đăng nhập chi tiết (lọc, phân trang).</summary>
    [HttpGet("logins")]
    [ProducesResponseType<PagedResponse<LoginHistoryItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<LoginHistoryItem>>> LoginHistories(
        [FromQuery] LoginHistoryQuery query, CancellationToken cancellationToken)
        => Ok(await _statsService.GetLoginHistoriesAsync(query, cancellationToken));

    /// <summary>Chức năng dùng nhiều nhất / chậm nhất / nhiều lỗi nhất.</summary>
    [HttpGet("endpoints")]
    [ProducesResponseType<IReadOnlyList<EndpointStatItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EndpointStatItem>>> Endpoints(
        [FromQuery] EndpointStatsQuery query, CancellationToken cancellationToken)
        => Ok(await _statsService.GetEndpointStatsAsync(query, cancellationToken));

    /// <summary>Lưu lượng request theo ngày và theo giờ (giờ cao điểm).</summary>
    [HttpGet("requests")]
    [ProducesResponseType<RequestTrafficResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RequestTrafficResponse>> Requests(
        [FromQuery] StatsRangeQuery query, CancellationToken cancellationToken)
        => Ok(await _statsService.GetRequestTrafficAsync(query, cancellationToken));
}
