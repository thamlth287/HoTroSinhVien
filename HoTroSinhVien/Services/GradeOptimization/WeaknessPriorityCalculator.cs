using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.GradeOptimization;

namespace HoTroSinhVien.Services.GradeOptimization;

public static class WeaknessPriorityCalculator
{
    public static PrioritySkill[] Select(SkillProfile profile, bool preview)
    {
        if (profile.IsColdStart) return [];
        var eligible = profile.Skills.Where(s => s.Status == "SUFFICIENT" && s.Score100 is >= 0 and < 100 &&
            s.Evidence.DistinctBy(e => e.CourseId).Count() >= 2 && (preview || s.IsVerified == true))
            .ToDictionary(s => s.SkillId);
        return profile.ImprovementAreas.Where(r => eligible.ContainsKey(r.SkillId)).DistinctBy(r => r.SkillId)
            .Take(2).Select(r => new PrioritySkill(r.SkillId, r.SkillName, eligible[r.SkillId].Score100!.Value / 100m)).ToArray();
    }

    public static long[] Benefits(Problem problem, PrioritySkill[] priorities)
    {
        var deficits = priorities.ToDictionary(s => s.SkillId, s => 1m - s.Score);
        return problem.Courses.Select(c =>
        {
            if (c.Affinity is not { ConfidenceLevel: "SUFFICIENT", IsColdStart: false } a) return 0L;
            decimal score = a.SkillContributions.Sum(x => x.Weight * deficits.GetValueOrDefault(x.Skill.SkillId));
            // Required subjects are a proxy for core subjects until the catalog exposes a core flag.
            return (long)decimal.Round(score * (c.Type == "REQUIRED" ? 1.2m : 1m) * 100_000_000m);
        }).ToArray();
    }
}
