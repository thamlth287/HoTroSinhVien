using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;
using HoTroSinhVien.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>
/// Quản lý tài khoản sinh viên - CHỈ ADMIN. Vai trò đọc từ token do server ký,
/// không tin bất kỳ thông tin vai trò nào client gửi lên.
/// </summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = UserRoles.Admin)]
public class AdminUsersController : ControllerBase
{
    private readonly IAdminUserService _adminUserService;

    public AdminUsersController(IAdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    /// <summary>BR-05 - Cấp mật khẩu tạm cho sinh viên (bắt buộc đổi ở lần đăng nhập kế tiếp).</summary>
    [HttpPost("{studentId}/temporary-password")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> SetTemporaryPassword(
        [FromRoute] string studentId,
        [FromBody] SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _adminUserService.SetTemporaryPasswordAsync(
            User.GetUserId(), studentId, request, cancellationToken));
    }
}