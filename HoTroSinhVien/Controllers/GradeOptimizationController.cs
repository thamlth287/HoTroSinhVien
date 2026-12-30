using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

[ApiController]
[ServiceFilter(typeof(PlanSnapshotFilter))]
[Authorize(Roles = UserRoles.Student)]
[Route("api/grade-optimization")]
public sealed class GradeOptimizationController(GradeOptimizationService service, GradeScenarioService scenarios) : ControllerBase
{
    [HttpPost("improvement-scan")]
    public async Task<IActionResult> Scan([FromBody] ImprovementRequest request,
        [FromServices] GradeImprovementService improvements, CancellationToken token)
    {
        var scan=await improvements.CalculateAsync(User.GetUserId(),request,false,token,true);
        return Ok(new {scan.HighPressure,scan.MissingWeightedPoints,scan.NeedsVerificationCount,
            scan.EligibleCourseCount,priority=scan.CandidateCourses.Where(c=>c.Options.Length>0)
                .Take(3).Select(c=>new {c.CourseName,c.CurrentLetterGrade,c.Credits})});
    }

    [HttpPost("improvement-recommendations")]
    public Task<ImprovementResponse> Recommend([FromBody] ImprovementRequest request,
        [FromServices] GradeImprovementService service, CancellationToken token)
        => service.CalculateAsync(User.GetUserId(),request,false,token);

    [HttpPost("improvement-preview")]
    public Task<ImprovementResponse> Preview([FromBody] ImprovementRequest request,
        [FromServices] GradeImprovementService service, CancellationToken token)
        => service.CalculateAsync(User.GetUserId(),request,true,token);

    [HttpPost("what-if")]
    public Task<WhatIfResponse> WhatIf([FromBody] WhatIfRequest request,
        [FromServices] GradeWhatIfService adjustments, CancellationToken token)
        => adjustments.CalculateAsync(User.GetUserId(), request, token);

    [HttpGet("scenario-options")]
    public IActionResult Options() => Ok(scenarios.Options());

    [HttpPost("scenarios")]
    public Task<ScenarioResponse> Scenarios([FromBody] ScenarioRequest request, CancellationToken token)
        => scenarios.CreateAsync(User.GetUserId(), request, token);

    [HttpPost("optimize")]
    public Task<OptimizationResponse> Optimize([FromBody] OptimizationRequest request, CancellationToken token)
        => service.OptimizeAsync(User.GetUserId(), request, token);
}
