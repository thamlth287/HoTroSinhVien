using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;
using HoTroSinhVien.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>
/// Quản lý tài khoản - CHỈ ADMIN. Vai trò đọc từ token do server ký,
/// không tin bất kỳ thông tin vai trò nào client gửi lên.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = UserRoles.Admin)]
public class AdminUsersController : ControllerBase
{
    private readonly IAdminUserService _adminUserService;

    public AdminUsersController(IAdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    /// <summary>Danh sách tài khoản (lọc theo vai trò, trạng thái, từ khoá; phân trang).</summary>
    [HttpGet("users")]
    [ProducesResponseType<PagedResponse<AdminUserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<AdminUserResponse>>> GetUsers(
        [FromQuery] UserListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _adminUserService.GetUsersAsync(query, cancellationToken));
    }

    /// <summary>Tạo Admin mới. Admin mới bắt buộc đổi mật khẩu ở lần đăng nhập đầu (BR-05).</summary>
    [HttpPost("admins")]
    [ProducesResponseType<AdminUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserResponse>> CreateAdmin(
        [FromBody] CreateAdminRequest request,
        CancellationToken cancellationToken)
    {
        var admin = await _adminUserService.CreateAdminAsync(User.GetUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, admin);
    }

    /// <summary>Khoá tài khoản: đăng xuất ngay khỏi mọi thiết bị.</summary>
    [HttpPost("users/{userId}/lock")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> Lock([FromRoute] string userId, CancellationToken cancellationToken)
    {
        return Ok(await _adminUserService.LockAsync(User.GetUserId(), userId, cancellationToken));
    }

    /// <summary>Mở khoá tài khoản (kể cả khoá tạm 15 phút do nhập sai mật khẩu).</summary>
    [HttpPost("users/{userId}/unlock")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> Unlock([FromRoute] string userId, CancellationToken cancellationToken)
    {
        return Ok(await _adminUserService.UnlockAsync(User.GetUserId(), userId, cancellationToken));
    }

    /// <summary>BR-05 - Cấp mật khẩu tạm (bắt buộc đổi ở lần đăng nhập kế tiếp).</summary>
    [HttpPost("users/{userId}/temporary-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> SetTemporaryPassword(
        [FromRoute] string userId,
        [FromBody] SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _adminUserService.SetTemporaryPasswordAsync(User.GetUserId(), userId, request, cancellationToken));
    }
}