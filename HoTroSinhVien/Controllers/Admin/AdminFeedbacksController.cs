using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Feedbacks;
using HoTroSinhVien.Services.Feedbacks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers.Admin;

/// <summary>Quản trị viên xem, xử lý và trả lời góp ý.</summary>
[ApiController]
[Route("api/admin/feedbacks")]
[Authorize(Roles = UserRoles.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Quản trị: góp ý")]
public class AdminFeedbacksController : ControllerBase
{
    private readonly IFeedbackService _feedbackService;

    public AdminFeedbacksController(IFeedbackService feedbackService)
    {
        _feedbackService = feedbackService;
    }

    /// <summary>Danh sách góp ý, lọc theo trạng thái, loại, từ khoá.</summary>
    [HttpGet]
    [ProducesResponseType<AdminFeedbackListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminFeedbackListResponse>> List([FromQuery] FeedbackListQuery query, CancellationToken cancellationToken)
        => Ok(await _feedbackService.AdminListAsync(query, cancellationToken));

    /// <summary>Đổi trạng thái, trả lời; sinh viên nhận thông báo.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminFeedbackResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AdminFeedbackResponse>> Update(int id, [FromBody] UpdateFeedbackRequest request, CancellationToken cancellationToken)
        => Ok(await _feedbackService.AdminUpdateAsync(User.GetUserId(), id, request, cancellationToken));
}
