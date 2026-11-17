using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Announcements;
using HoTroSinhVien.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Quản trị viên gửi thông báo chung cho sinh viên.</summary>
[ApiController]
[Route("api/admin/announcements")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: thông báo chung")]
public class AdminAnnouncementsController : ControllerBase
{
    private readonly IAnnouncementService _announcementService;

    public AdminAnnouncementsController(IAnnouncementService announcementService)
    {
        _announcementService = announcementService;
    }

    /// <summary>Các đối tượng có thể gửi (tất cả, theo ngành, theo khóa) kèm số sinh viên.</summary>
    [HttpGet("audiences")]
    [ProducesResponseType<AudienceOptionsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AudienceOptionsResponse>> Audiences(CancellationToken cancellationToken)
        => Ok(await _announcementService.GetAudiencesAsync(cancellationToken));

    /// <summary>Thông báo đã gửi, mới nhất trước, kèm số người đã đọc.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<AnnouncementResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<AnnouncementResponse>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
        => Ok(await _announcementService.ListAsync(page, pageSize, cancellationToken));

    /// <summary>Gửi thông báo mới tới hộp thông báo của các sinh viên thuộc đối tượng đã chọn.</summary>
    [HttpPost]
    [ProducesResponseType<AnnouncementResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AnnouncementResponse>> Create(
        [FromBody] CreateAnnouncementRequest request, CancellationToken cancellationToken)
    {
        var created = await _announcementService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Sửa tiêu đề, nội dung; sinh viên thấy bản mới.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AnnouncementResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnnouncementResponse>> Update(
        int id, [FromBody] UpdateAnnouncementRequest request, CancellationToken cancellationToken)
        => Ok(await _announcementService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá thông báo, gỡ khỏi hộp thông báo của sinh viên.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _announcementService.DeleteAsync(User.GetUserId(), id, cancellationToken));
}
