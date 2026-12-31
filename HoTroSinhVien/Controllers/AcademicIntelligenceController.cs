using HoTroSinhVien.Data;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Services.Programs;
using Microsoft.EntityFrameworkCore;
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Services.AcademicIntelligence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Student)]
[Route("api/academic-intelligence")]
public class AcademicIntelligenceController(ISkillAnalysisService service) : ControllerBase
{
    [HttpGet("graduation")]
    public async Task<IActionResult> Graduation([FromServices] IProgramProgressService programs,
        [FromServices] IGpaService grades, [FromServices] AppDbContext db,
        [FromServices] IConfiguration config, CancellationToken token)
    {
        var student=User.GetUserId();
        var program=await programs.GetProgressAsync(student,null,token);
        var transcript=await grades.GetDashboardAsync(student,new(),token);
        var scale=await db.GradeConversions.AsNoTracking().Where(g=>g.IsPassed)
            .Select(g=>new {g.LetterGrade,g.GradePoint,g.MinScore}).ToListAsync(token);
        var policy=config.GetSection("GradeImprovement").Get<HoTroSinhVien.Services.GradeOptimization.RetakePolicy>();
        return Ok(new {
            program, scale, cap=policy?.MaximumGrade??4m, excluded=policy?.ExcludedCourseIds??[],
            current=transcript.Summary.Gpa4,
            grades=transcript.Courses.Select(c=>new {c.StudentCourseId,c.CourseId,c.CourseName,c.Credits,
                c.AcademicYear,c.TermNo,c.IncludeInGpa,c.Status,c.Grade4,c.LetterGrade,c.IsOfficial,c.HasRepeatHistory,c.WaitingForExam,
                group=CurriculumAdvisor.Classify(c.CourseName)}),
            groups=program.Semesters.SelectMany(s=>s.Required.Concat(s.Groups.SelectMany(g=>g.Options)))
                .Select(c=>c.Name).Distinct().ToDictionary(name=>name,CurriculumAdvisor.Classify)
        });
    }

    [HttpGet("skills/profile")]
    public Task<SkillProfile> SkillsProfile(CancellationToken token)
        => service.SkillsOnlyAsync(User.GetUserId(), token);

    [HttpGet("profile")]
    public Task<SkillProfile> Profile(CancellationToken token) => service.ProfileAsync(User.GetUserId(), token);

    [HttpGet("skills")]
    public async Task<IActionResult> Skills(CancellationToken token)
    {
        var profile = await Profile(token);
        return Ok(new { profile.Skills, Reference = profile.Reference?.Skills });
    }

    [HttpGet("trends")]
    public async Task<IActionResult> Trends(CancellationToken token)
    {
        var profile = await Profile(token);
        return Ok(new { profile.Trends, Reference = profile.Reference?.Trends });
    }

    [HttpGet("skills/{skillId:int}/evidence")]
    public async Task<IActionResult> Evidence(int skillId, CancellationToken token)
    {
        var profile = await Profile(token);
        var skill = profile.Skills.FirstOrDefault(s => s.SkillId == skillId);
        if (skill is null) return NotFound();
        return Ok(new { skill.Evidence, Reference = profile.Reference?.Skills.First(s => s.SkillId == skillId).Evidence });
    }
}
