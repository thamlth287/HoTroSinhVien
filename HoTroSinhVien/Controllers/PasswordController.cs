using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Các endpoint về mật khẩu, dùng chung tiền tố /api/auth với AuthController.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowWithTemporaryPassword] // các chức năng tài khoản luôn dùng được, kể cả khi đang dùng mật khẩu tạm (BR-05)
public class PasswordController : ControllerBase
{
    private readonly IPasswordService _passwordService;

    public PasswordController(IPasswordService passwordService)
    {
        _passwordService = passwordService;
    }

    /// <summary>A6 - Đổi mật khẩu. BẮT BUỘC đăng nhập. Thành công -> các thiết bị khác bị đăng xuất.</summary>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        // userId và sessionId lấy từ token, không nhận từ body
        return Ok(await _passwordService.ChangePasswordAsync(
            User.GetUserId(), User.GetSessionId(), request, cancellationToken));
    }

    /// <summary>A7 - Quên mật khẩu: gửi mã 6 số tới email trường (tối đa 3 mã / 15 phút).</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MessageResponse>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var requestIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _passwordService.ForgotPasswordAsync(request, requestIp, cancellationToken));
    }

    /// <summary>A8 - Đặt lại mật khẩu bằng mã 6 số. Thành công -> đăng xuất khỏi mọi thiết bị.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _passwordService.ResetPasswordAsync(request, cancellationToken));
    }
}