using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Các endpoint về mật khẩu, dùng chung tiền tố /api/auth với AuthController.
/// Bước sau thêm: forgot-password, reset-password.
/// </summary>
[ApiController]
[Route("api/auth")]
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
}