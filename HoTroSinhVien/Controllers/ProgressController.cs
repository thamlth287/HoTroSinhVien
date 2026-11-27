using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Services.Programs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Tiến độ theo chương trình đào tạo của sinh viên đang đăng nhập.</summary>
[ApiController]
[Route("api/gpa")]
[Authorize(Roles = UserRoles.Student)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Tags("Điểm và GPA")]
public class ProgressController : ControllerBase
{
    private readonly IProgramProgressService _service;

    public ProgressController(IProgramProgressService service)
    {
        _service = service;
    }

    /// <summary>Các chương trình đào tạo để chọn; chương trình cùng ngành với mã SV đứng đầu (Suggested).</summary>
    [HttpGet("programs")]
    [ProducesResponseType<List<StudentProgramOption>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<StudentProgramOption>>> GetPrograms(CancellationToken cancellationToken)
        => Ok(await _service.GetProgramsAsync(User.GetUserId(), cancellationToken));

    /// <summary>Chọn chương trình đào tạo của mình (programId = null để bỏ chọn).</summary>
    [HttpPut("program")]
    [ProducesResponseType<ProgressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProgressResponse>> SelectProgram(
        [FromBody] SelectProgramRequest request, CancellationToken cancellationToken)
        => Ok(await _service.SelectProgramAsync(User.GetUserId(), request.ProgramId, cancellationToken));

    /// <summary>Tiến độ: môn đạt / đang học / trượt / chưa học theo kỳ, nhóm tự chọn, tổng tín chỉ.
    /// track = DO_AN hoặc THI_TN (bỏ trống: tự chọn theo bảng điểm).</summary>
    [HttpGet("progress")]
    [ProducesResponseType<ProgressResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProgressResponse>> GetProgress(
        [FromQuery] string? track, CancellationToken cancellationToken)
    {
        if (track is not null && track != ProgramRules.Tracks.Thesis && track != ProgramRules.Tracks.Exam)
        {
            track = null;
        }

        return Ok(await _service.GetProgressAsync(User.GetUserId(), track, cancellationToken));
    }
}
