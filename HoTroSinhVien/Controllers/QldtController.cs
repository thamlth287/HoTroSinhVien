using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Qldt;
using HoTroSinhVien.Services.Qldt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// D4.2 - Kết nối QLĐT KMA. Chỉ sinh viên đã đăng nhập hệ thống (cần token, nếu không -> 401):
/// dữ liệu đồng bộ được lưu vào tài khoản của chính sinh viên đó.
/// Mỗi lần gọi nhập mã SV + mật khẩu QLĐT; mã SV phải trùng tài khoản đang đăng nhập.
/// Mật khẩu QLĐT chỉ đi trong body của request này, không lưu, không ghi log.
/// </summary>
[ApiController]
[Route("api/qldt")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class QldtController : ControllerBase
{
    private readonly IQldtService _qldtService;

    public QldtController(IQldtService qldtService)
    {
        _qldtService = qldtService;
    }

    /// <summary>Đăng nhập thử QLĐT bằng mã SV + mật khẩu QLĐT của bạn, đọc mã SV và họ tên để xác nhận.</summary>
    [HttpPost("check")]
    [ProducesResponseType<QldtCheckResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<QldtCheckResponse>> Check(
        [FromBody] QldtLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _qldtService.CheckAsync(User.GetUserId(), request.StudentCode, request.Password, cancellationToken));

    /// <summary>
    /// D4.3 - Đăng nhập QLĐT, lấy các môn bạn được đăng ký ở học kỳ QLĐT đang mở (và lớp đã đăng ký nếu có).
    /// Thay toàn bộ danh sách cũ của học kỳ đó.
    /// </summary>
    [HttpPost("registration-courses/sync")]
    [ProducesResponseType<RegistrationCoursesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RegistrationCoursesResponse>> SyncRegistrationCourses(
        [FromBody] QldtLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _qldtService.SyncRegistrationCoursesAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>D4.3 - Môn được đăng ký đã lấy từ QLĐT của một học kỳ (không gọi QLĐT).</summary>
    [HttpGet("registration-courses")]
    [ProducesResponseType<RegistrationCoursesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RegistrationCoursesResponse>> GetRegistrationCourses(
        [FromQuery] int semesterId, CancellationToken cancellationToken)
        => Ok(await _qldtService.GetRegistrationCoursesAsync(User.GetUserId(), semesterId, cancellationToken));

    /// <summary>
    /// D5 - Đăng nhập QLĐT, lấy thời khoá biểu HỌC KỲ HIỆN TẠI (trang Thời khoá biểu sinh viên)
    /// để tra cứu lịch học. Không lấy học kỳ chuẩn bị đăng ký.
    /// </summary>
    [HttpPost("timetable/sync")]
    [ProducesResponseType<TimetableSyncResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<TimetableSyncResponse>> SyncTimetable(
        [FromBody] QldtLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _qldtService.SyncTimetableAsync(User.GetUserId(), request, cancellationToken));
}
