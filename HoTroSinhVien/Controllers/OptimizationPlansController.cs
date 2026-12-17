using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

[ApiController]
[Authorize(Roles=UserRoles.Student)]
[Route("api/optimization-plans")]
public sealed class OptimizationPlansController(OptimizationPlanService plans):ControllerBase
{
    private string Student=>User.GetUserId();

    [HttpPost]
    public async Task<IActionResult> Create(NewPlan request,CancellationToken ct)=>Ok(await plans.Save(Student,request,ct));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)=>Ok(await plans.List(Student,ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id,CancellationToken ct)=>Ok(await plans.Get(Student,id,ct));

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Edit(long id,EditPlan request,CancellationToken ct)=>
        Ok(await plans.Change(Student,id,request.RowVersion,"edit",request,ct));

    [HttpPost("{id:long}/{operation:regex(^(activate|archive|duplicate)$)}")]
    public async Task<IActionResult> Change(long id,string operation,PlanVersion request,CancellationToken ct)=>
        Ok(await plans.Change(Student,id,request.RowVersion,operation,null,ct));

    [HttpPost("compare")]
    public async Task<IActionResult> Compare(ComparePlans request,CancellationToken ct)=>
        Ok(await plans.Compare(Student,request.Ids,ct));

    [HttpPost("preview")]
    public IActionResult Preview(PreviewTicket request)=>Ok(plans.Preview(Student,request.Ticket));

    [HttpPost("report")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ruby-chat")]
    public async Task Report(ReportRequest request,[FromServices] StrategyReportService reports,CancellationToken ct)
    {
        var plan=await plans.ForReport(Student,request,ct);
        var facts=await reports.Prepare(Student,plan,ct);
        Response.ContentType="text/plain; charset=utf-8";
        Response.Headers.CacheControl="no-store";
        await reports.Write(facts,part=>Response.WriteAsync(part,ct),ct);
    }

    [HttpGet("{id:long}/progress")]
    public async Task<IActionResult> Progress(long id,CancellationToken ct)=>Ok(await plans.Progress(Student,id,ct));

    [HttpPost("{id:long}/restore-preview")]
    public async Task<IActionResult> Restore(long id,CancellationToken ct)=>Ok(await plans.Restore(Student,id,ct));
}
