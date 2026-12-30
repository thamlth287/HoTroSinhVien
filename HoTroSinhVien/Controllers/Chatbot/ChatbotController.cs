using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Chatbot;
using HoTroSinhVien.Services.Chatbot;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HoTroSinhVien.Controllers;

[ApiController]
[Route("api/chatbot")]
[Authorize(Roles = UserRoles.Student + "," + UserRoles.Admin)]
[Tags("Ruby-bot")]
public sealed class ChatbotController(IRubyBotService bot) : ControllerBase
{
    /// <summary>
    /// Gửi câu hỏi đến Ruby-bot thông qua Rasa-KMA.
    /// </summary>
    [HttpPost("messages")]
    [EnableRateLimiting("ruby-chat")]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ChatMessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ChatMessageResponse>> Send(
        [FromBody] ChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bot.SendAsync(
            User.GetUserId(),
            User.IsInRole(UserRoles.Student) ? User.GetSessionId() : null,
            request,
            cancellationToken);

        return Ok(result);
    }
}
