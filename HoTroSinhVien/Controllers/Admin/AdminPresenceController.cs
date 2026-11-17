using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Presence;
using HoTroSinhVien.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Admin xem số người đang mở trang và số tài khoản đang đăng nhập.</summary>
[ApiController]
[Route("api/admin/presence")]
[Authorize(Roles = UserRoles.Admin)]
[Tags("Quản trị: thống kê")]
public class AdminPresenceController : ControllerBase
{
    private readonly IPresenceService _presenceService;

    public AdminPresenceController(IPresenceService presenceService)
    {
        _presenceService = presenceService;
    }

    /// <summary>Số người đang mở trang và số tài khoản đang đăng nhập.</summary>
    [HttpGet("online")]
    [ProducesResponseType<OnlineStatsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OnlineStatsResponse>> GetOnline(CancellationToken cancellationToken)
    {
        return Ok(await _presenceService.GetOnlineStatsAsync(cancellationToken));
    }
}
