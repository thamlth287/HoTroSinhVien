using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Profile;
using HoTroSinhVien.Services.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Module B - hồ sơ cá nhân. Không có {userId} trên URL: mỗi người chỉ xem/sửa được hồ sơ của
/// CHÍNH MÌNH, mã lấy từ token (BR-06) -> không thể đọc/sửa hồ sơ người khác bằng cách đổi URL.
/// </summary>
[ApiController]
[Route("api/profile")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;

    public ProfileController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    /// <summary>B1 - Xem hồ sơ của mình.</summary>
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfileResponse>> Get(CancellationToken cancellationToken)
        => Ok(await _profileService.GetAsync(User.GetUserId(), cancellationToken));

    /// <summary>B2 - Cập nhật hồ sơ: ngày sinh, giới tính, SĐT, lớp hành chính (ngành, khóa suy ra từ mã SV).</summary>
    [HttpPut]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProfileResponse>> Update(
        [FromBody] UpdateProfileRequest request, CancellationToken cancellationToken)
        => Ok(await _profileService.UpdateAsync(User.GetUserId(), request, cancellationToken));
}