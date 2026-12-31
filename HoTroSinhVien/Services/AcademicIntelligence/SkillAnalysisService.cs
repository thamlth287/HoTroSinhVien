using HoTroSinhVien.Data;
using HoTroSinhVien.Services.Programs;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Services.Grades;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public interface ISkillAnalysisService
{
    Task<SkillProfile> ProfileAsync(string studentId, CancellationToken token);
    Task<SkillProfile> SkillsOnlyAsync(string studentId, CancellationToken token)
        => ProfileAsync(studentId, token);
}

public class SkillAnalysisService(AppDbContext db, IGpaService gpa, IConfiguration configuration, IProgramProgressService progress) : ISkillAnalysisService
{
    public Task<SkillProfile> ProfileAsync(string studentId, CancellationToken token)
        => BuildAsync(studentId, token, true);

    public Task<SkillProfile> SkillsOnlyAsync(string studentId, CancellationToken token)
        => BuildAsync(studentId, token, false);

    private async Task<SkillProfile> BuildAsync(string studentId, CancellationToken token, bool includeProgram)
    {
        var dashboard = await gpa.GetDashboardAsync(studentId, new() { OfficialOnly = true }, token);
        StudyCoverage? coverage = null;
        CurriculumAdvice? advice = null;
        if (includeProgram)
        {
            var plan = await progress.GetProgressAsync(studentId, null, token);
            coverage = StudyCoverageCalculator.Calculate(plan);
            advice = CurriculumAdvisor.Build(plan, await db.GradeConversions.AsNoTracking().ToListAsync(token));
        }
        var rows = dashboard.Courses.Where(SkillScoreCalculator.Eligible).ToList();
        var ids = rows.Select(c => c.CourseId).OfType<int>().Distinct().ToArray();
        var terms = await db.Semesters.AsNoTracking().ToDictionaryAsync(t => t.SemesterId, token);
        var (skills, matrix) = await CourseSkillMappingService.LoadAsync(db, ids, token);
        var threshold = Math.Clamp(configuration.GetValue("AcademicIntelligence:TrendThreshold", 3m), 0m, 100m);
        SkillProfile Build(bool proposed) => SkillScoreCalculator.Calculate(dashboard.Summary.Gpa4,
            rows, skills, matrix, terms, threshold, proposed, coverage) with { Curriculum = advice };
        var verified = Build(false);
        if (!matrix.Values.Any(weights => weights.Any(w => !w.IsVerified))) return verified;
        return verified with { Reference = Build(true) };
    }
}
