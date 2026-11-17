using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Schedule;
using HoTroSinhVien.Services.Schedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Lịch học: thời khoá biểu kỳ đang học (lấy từ QLĐT bằng POST /api/qldt/timetable/sync) + lịch cá nhân.</summary>
[ApiController]
[Route("api/schedule")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Lịch học")]
public class ScheduleController : ControllerBase
{
    private readonly IScheduleService _scheduleService;

    public ScheduleController(IScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    /// <summary>Lịch tuần (thứ Hai → Chủ nhật) chứa ngày date (yyyy-MM-dd; bỏ trống = hôm nay).</summary>
    [HttpGet("week")]
    [ProducesResponseType<ScheduleWeekResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ScheduleWeekResponse>> GetWeek([FromQuery] DateOnly? date, CancellationToken cancellationToken)
        => Ok(await _scheduleService.GetWeekAsync(User.GetUserId(), date, cancellationToken));

    /// <summary>Lịch cá nhân của một học kỳ (bỏ trống semesterId = học kỳ hiện tại) và chỗ trùng giờ.</summary>
    [HttpGet("personal")]
    [ProducesResponseType<PersonalEventsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PersonalEventsResponse>> GetPersonal([FromQuery] int? semesterId, CancellationToken cancellationToken)
        => Ok(await _scheduleService.GetPersonalAsync(User.GetUserId(), semesterId, cancellationToken));

    /// <summary>Thêm lịch cá nhân (VD học tiếng Anh ngoài).</summary>
    [HttpPost("personal")]
    [ProducesResponseType<PersonalEventsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PersonalEventsResponse>> AddPersonal(
        [FromQuery] int? semesterId, [FromBody] CustomCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _scheduleService.AddPersonalAsync(User.GetUserId(), semesterId, request, cancellationToken));

    /// <summary>Sửa một lịch cá nhân.</summary>
    [HttpPut("personal/{id:int}")]
    [ProducesResponseType<PersonalEventsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PersonalEventsResponse>> UpdatePersonal(
        int id, [FromBody] CustomCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _scheduleService.UpdatePersonalAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá một lịch cá nhân.</summary>
    [HttpDelete("personal/{id:int}")]
    [ProducesResponseType<PersonalEventsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonalEventsResponse>> DeletePersonal(int id, CancellationToken cancellationToken)
        => Ok(await _scheduleService.DeletePersonalAsync(User.GetUserId(), id, cancellationToken));
}
