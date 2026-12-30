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
