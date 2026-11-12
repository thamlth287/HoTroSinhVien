using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Notifications;
using HoTroSinhVien.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>D6 - UC09 Quản lý nhắc lịch. Chỉ sinh viên; chỉ cấu hình của chính mình (mã lấy từ token).</summary>
[ApiController]
[Route("api/reminders")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class RemindersController : ControllerBase
{
    private readonly IReminderService _reminderService;

    public RemindersController(IReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    /// <summary>Cấu hình nhắc lịch hiện tại (chưa cấu hình: tắt, 30 phút, chỉ web).</summary>
    [HttpGet("settings")]
    [ProducesResponseType<ReminderSettingsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReminderSettingsResponse>> GetSettings(CancellationToken cancellationToken)
        => Ok(await _reminderService.GetSettingsAsync(User.GetUserId(), cancellationToken));

    /// <summary>Bật/tắt, số phút nhắc trước (5..1440), kênh WEB | EMAIL | BOTH.</summary>
    [HttpPut("settings")]
    [ProducesResponseType<ReminderSettingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReminderSettingsResponse>> UpdateSettings(
        [FromBody] UpdateReminderSettingsRequest request, CancellationToken cancellationToken)
        => Ok(await _reminderService.UpdateSettingsAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Gửi ngay một thông báo thử theo kênh đã lưu. Tối đa 3 lần / 10 phút.</summary>
    [HttpPost("test")]
    [ProducesResponseType<ReminderTestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ReminderTestResponse>> SendTest(CancellationToken cancellationToken)
        => Ok(await _reminderService.SendTestAsync(User.GetUserId(), cancellationToken));
}
