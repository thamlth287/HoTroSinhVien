using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Feedbacks;
using HoTroSinhVien.Services.Feedbacks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Sinh viên gửi góp ý và xem câu trả lời.</summary>
[ApiController]
[Route("api/feedbacks")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Góp ý")]
public class FeedbacksController : ControllerBase
{
    private readonly IFeedbackService _feedbackService;

    public FeedbacksController(IFeedbackService feedbackService)
    {
        _feedbackService = feedbackService;
    }

    /// <summary>Góp ý của tôi, mới nhất trước.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<FeedbackResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<FeedbackResponse>>> ListMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
        => Ok(await _feedbackService.ListMineAsync(User.GetUserId(), page, pageSize, cancellationToken));

    /// <summary>Gửi góp ý (tối đa 5 góp ý trong 24 giờ).</summary>
    [HttpPost]
    [ProducesResponseType<FeedbackResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FeedbackResponse>> Create([FromBody] CreateFeedbackRequest request, CancellationToken cancellationToken)
    {
        var created = await _feedbackService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Rút lại góp ý khi quản trị viên chưa xem (trạng thái NEW).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MessageResponse>> Delete(int id, CancellationToken cancellationToken)
        => Ok(await _feedbackService.DeleteMineAsync(User.GetUserId(), id, cancellationToken));
}
