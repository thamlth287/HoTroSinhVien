using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Services.GradeOptimization;

public static class OptimizationCostCalculator
{
    public static decimal? Raw(CourseAffinity? affinity, GradeScaleItem grade)
    {
        if (affinity?.ExpectedGrade is not decimal expected || affinity.EffortCost is not decimal factor)
            return null;
        return affinity.GradeEffortOptions.FirstOrDefault(g => g.LetterGrade == grade.LetterGrade &&
            g.GradePoint == grade.GradePoint)?.EstimatedEffort ?? factor * Math.Max(0m, grade.GradePoint - expected);
    }

    public static CostRow[]? Build(Problem p, OptimizationPolicy policy)
    {
        var personal = p.Courses.Select(c => p.Levels.Select(l => Raw(c.Affinity, l.Grade)).ToArray()).ToArray();
        var reliable = Enumerable.Range(0, p.Courses.Length).Where(i =>
            p.Courses[i].Affinity is { ConfidenceLevel: "SUFFICIENT", IsColdStart: false }
            && personal[i].All(x => x.HasValue)).ToArray();
        // Pure personalized scopes need no median, even for one or two subjects.
        if (reliable.Length != p.Courses.Length && reliable.Length < policy.MinimumSamples) return null;
        var neutral = p.Levels.Select((_, g) =>
        {
            var items = reliable.Select(i => personal[i][g]!.Value).Order().ToArray();
            return (items[(items.Length - 1) / 2] + items[items.Length / 2]) / 2;
        }).ToArray();

        return p.Courses.Select((c, i) =>
        {
            var weight = c.Affinity?.ConfidenceLevel switch
            {
                "SUFFICIENT" => 1m,
                "LIMITED" => policy.LimitedWeight,
                _ => 0m
            };
            if (c.Affinity?.IsColdStart == true) weight *= policy.ColdWeight;
            if (personal[i].Any(v => !v.HasValue)) weight = 0;
            var values = neutral.Select((v, g) => weight == 0 ? v :
                weight * personal[i][g]!.Value + (1 - weight) * v).ToArray();
            return new CostRow(values, weight == 1 ? "PERSONAL" : weight == 0 ? "MEDIAN" : "BLENDED", weight);
        }).ToArray();
    }
}
