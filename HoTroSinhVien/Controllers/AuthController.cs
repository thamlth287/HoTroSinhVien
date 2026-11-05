using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Các endpoint tài khoản và xác thực: /api/auth/...
/// Controller chỉ nhận request, gọi Service, trả response - không chứa nghiệp vụ.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowWithTemporaryPassword] // các chức năng tài khoản luôn dùng được, kể cả khi đang dùng mật khẩu tạm (BR-05)
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ISessionService _sessionService;

    public AuthController(IAuthService authService, ISessionService sessionService)
    {
        _authService = authService;
        _sessionService = sessionService;
    }

    /// <summary>A1 - Đăng ký: tạo tài khoản PENDING và gửi mã xác thực tới email trường.</summary>
    [HttpPost("register")]
    [ProducesResponseType<RegisterResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RegisterResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.RegisterAsync(request, GetClientIp(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>Xác thực email bằng mã 6 số: tài khoản PENDING -> ACTIVE.</summary>
    [HttpPost("verify-email")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> VerifyEmail(
        [FromBody] VerifyEmailRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _authService.VerifyEmailAsync(request, cancellationToken));
    }

    /// <summary>Gửi lại mã xác thực email (tối đa 3 lần / 15 phút).</summary>
    [HttpPost("resend-verification")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MessageResponse>> ResendVerification(
        [FromBody] ResendVerificationRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _authService.ResendVerificationAsync(request, GetClientIp(), cancellationToken));
    }

    /// <summary>A2 - Đăng nhập bằng mã SV (hoặc tên Admin) + mật khẩu. Thành công trả access token + refresh token.</summary>
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        return Ok(await _authService.LoginAsync(request, GetClientIp(), userAgent, cancellationToken));
    }

    /// <summary>A4 - Đổi refresh token lấy access token mới (refresh token cũ bị thu hồi, nhận refresh token mới).</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginResponse>> Refresh(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        return Ok(await _sessionService.RefreshAsync(request.RefreshToken, GetClientIp(), userAgent, cancellationToken));
    }

    /// <summary>A5 - Đăng xuất phiên hiện tại. Gửi refresh token (gọi được cả khi access token đã hết hạn).</summary>
    [HttpPost("logout")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MessageResponse>> Logout(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _sessionService.LogoutAsync(request.RefreshToken, cancellationToken));
    }

    /// <summary>Đăng xuất khỏi TẤT CẢ thiết bị. BẮT BUỘC gửi kèm access token.</summary>
    [Authorize]
    [HttpPost("logout-all")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MessageResponse>> LogoutAll(CancellationToken cancellationToken)
    {
        return Ok(await _sessionService.LogoutAllAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>A3 - Thông tin tài khoản đang đăng nhập. BẮT BUỘC gửi kèm access token.</summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        // Mã người dùng lấy từ token đã được middleware Authentication kiểm tra chữ ký
        return Ok(await _authService.GetCurrentUserAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>IP của người gửi request (lưu vào verification_codes.request_ip, login_histories.ip_address).</summary>
    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}