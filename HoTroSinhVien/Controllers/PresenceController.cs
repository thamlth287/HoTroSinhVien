using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Presence;
using HoTroSinhVien.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// H6 - trình duyệt báo "vẫn đang mở trang". Khách cũng gọi được (BR-24 đếm cả khách).
/// Không bị ghi vào api_request_logs (đã loại trong RequestLoggingMiddleware).
/// </summary>
[ApiController]
[Route("api/presence")]
[AllowAnonymous]
[AllowWithTemporaryPassword] // người đang dùng mật khẩu tạm vẫn được đếm là đang mở trang
public class PresenceController : ControllerBase
{
    private readonly IPresenceService _presenceService;

    public PresenceController(IPresenceService presenceService)
    {
        _presenceService = presenceService;
    }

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