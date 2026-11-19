using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Simulation;
using HoTroSinhVien.Services.Grades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Bảng giả lập GPA của sinh viên đang đăng nhập (ghép từ bản GPA-Nhaphockma).</summary>
[ApiController]
[Route("api/simulation")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Giả lập GPA")]
public class SimulationController : ControllerBase
{
    private readonly ISimulationService _service;

    public SimulationController(ISimulationService service)
    {
        _service = service;
    }

    /// <summary>Tạo bảng giả lập bằng cách chép bảng điểm hiện tại (đã có thì trả bảng đang có).</summary>
    [HttpPost("initialize")]
    [ProducesResponseType<SimulationInitResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SimulationInitResponse>> Initialize(CancellationToken cancellationToken)
        => Ok(await _service.InitializeAsync(User.GetUserId(), cancellationToken));

    /// <summary>Bảng giả lập + GPA + điểm cần đạt cho GPA mục tiêu. Chưa tạo bảng thì trả 404.</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SimulationDashboardResponse>> GetDashboard(
        [FromQuery] GpaDashboardQuery query, CancellationToken cancellationToken)
        => Ok(await _service.GetDashboardAsync(User.GetUserId(), query, cancellationToken));

    /// <summary>Thêm môn dự kiến.</summary>
    [HttpPost("courses")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SimulationCourseSavedResponse>> CreateCourse(
        [FromBody] SaveSimulationCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _service.CreateCourseAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Sửa điểm thử của một môn (gửi kèm rowVersion của môn).</summary>
    [HttpPut("courses/{id:long}")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationCourseSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SimulationCourseSavedResponse>> UpdateCourse(
        long id, [FromBody] SaveSimulationCourseRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateCourseAsync(User.GetUserId(), id, request, cancellationToken));

    /// <summary>Xoá một môn khỏi bảng giả lập (bảng điểm thật không đổi).</summary>
    [HttpDelete("courses/{id:long}")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MessageResponse>> DeleteCourse(
        long id, [FromQuery] string rowVersion, CancellationToken cancellationToken)
        => Ok(await _service.DeleteCourseAsync(User.GetUserId(), id, rowVersion, cancellationToken));

    /// <summary>Lưu GPA mục tiêu (0-4).</summary>
    [HttpPut("target")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationTargetResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SimulationTargetResponse>> SaveTarget(
        [FromBody] SaveSimulationTargetRequest request, CancellationToken cancellationToken)
        => Ok(await _service.SaveTargetAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Xem trước kết quả của nhiều thay đổi, KHÔNG lưu.</summary>
    [HttpPost("preview")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SimulationDashboardResponse>> Preview(
        [FromBody] SimulationDraftRequest request, [FromQuery] GpaDashboardQuery query, CancellationToken cancellationToken)
        => Ok(await _service.PreviewAsync(User.GetUserId(), request, query, cancellationToken));

    /// <summary>Lưu nhiều thay đổi một lần (tất cả hoặc không gì).</summary>
    [HttpPost("save")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SimulationDashboardResponse>> Save(
        [FromBody] SimulationDraftRequest request, CancellationToken cancellationToken)
        => Ok(await _service.SaveDraftAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Bỏ mọi chỉnh sửa, chép lại bảng điểm thật hiện tại (cần confirmReset = true).</summary>
    [HttpPost("reset-original")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<SimulationDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SimulationDashboardResponse>> Reset(
        [FromBody] SimulationResetRequest request, CancellationToken cancellationToken)
        => Ok(await _service.ResetAsync(User.GetUserId(), request, cancellationToken));
}
