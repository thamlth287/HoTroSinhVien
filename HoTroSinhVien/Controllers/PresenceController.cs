using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Presence;
using HoTroSinhVien.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HoTroSinhVien.Controllers;

/// <summary>Trình duyệt báo "vẫn đang mở trang".</summary>
[ApiController]
[Route("api/presence")]
[AllowAnonymous]
[AllowWithTemporaryPassword] // người đang dùng mật khẩu tạm vẫn được đếm là đang mở trang
[Tags("Hệ thống")]
public class PresenceController : ControllerBase
{
    private readonly IPresenceService _presenceService;

    public PresenceController(IPresenceService presenceService)
    {
        _presenceService = presenceService;
    }

    /// <summary>Trình duyệt báo vẫn đang mở trang (gọi định kỳ), dùng để đếm người đang trực tuyến.</summary>
    [HttpPost("heartbeat")]
    [ProducesResponseType<HeartbeatResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HeartbeatResponse>> Heartbeat(
        [FromBody] HeartbeatRequest request,
        CancellationToken cancellationToken)
    {
        // Có token hợp lệ -> gắn với tài khoản; không có / token sai / hết hạn -> tính là khách
        var userId = User.Identity?.IsAuthenticated == true
            ? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            : null;

        return Ok(await _presenceService.RecordHeartbeatAsync(
            request.VisitorId!.Value, userId, Request.Headers.UserAgent.ToString(), cancellationToken));
    }
}
