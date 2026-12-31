using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Services.AcademicIntelligence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Student)]
[Route("api/academic-intelligence/affinities")]
public class CourseAffinityController(CourseAffinityService service) : ControllerBase
{
    [HttpGet("skills")]
    public Task<IActionResult> Skills(CancellationToken token) => Run(null, false, token, skillsOnly: true);

    [HttpGet]
    public Task<IActionResult> List(CancellationToken token) => Run(null, false, token);

    [HttpGet("{courseId:int}")]
    public Task<IActionResult> Detail(int courseId, CancellationToken token) => Run([courseId], true, token);

    [HttpPost("evaluate")]
    public Task<IActionResult> Evaluate([FromBody] AffinityRequest request, CancellationToken token)
        => Run(request.CourseIds, false, token);

    private async Task<IActionResult> Run(int[]? ids, bool single, CancellationToken token, bool skillsOnly = false)
    {
        var mode = Request.Query["mode"].ToString();
        var track = Request.Query["track"].ToString();
        if (mode is not ("" or "VERIFIED_ONLY" or "INCLUDE_PROPOSED") ||
            track is not ("" or ProgramRules.Tracks.Thesis or ProgramRules.Tracks.Exam) ||
            ids?.Any(i => i <= 0) == true)
            return BadRequest(new { message = "Chế độ, hướng tốt nghiệp hoặc mã môn không hợp lệ." });
        var list = skillsOnly
            ? await service.EvaluateSkillsAsync(User.GetUserId(), mode == "INCLUDE_PROPOSED",
                track == "" ? null : track, token)
            : await service.EvaluateAsync(User.GetUserId(), ids, mode == "INCLUDE_PROPOSED",
            track == "" ? null : track, token);
        if (list == null) return NotFound(new { message = "Có môn ngoài phạm vi học tập hiện tại." });
        return single ? Ok(list.Single()) : Ok(list);
    }
}
