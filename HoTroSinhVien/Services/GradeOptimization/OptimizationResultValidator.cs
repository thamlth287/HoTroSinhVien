namespace HoTroSinhVien.Services.GradeOptimization;

public record Evaluation(decimal Gpa, decimal? Cost, int[] Credits);

public static class OptimizationResultValidator
{
    // Each array slot is bound to one specific subject, never a client-supplied grade point.
    public static Evaluation? Validate(Problem p, int[]? allocation, CostRow[]? costs)
    {
        if (allocation == null || allocation.Length != p.Courses.Length || p.Total <= 0 ||
            p.Known < 0 || p.Points < 0 || p.Known + p.Courses.Sum(c => c.Credits) != p.Total ||
            p.Levels.Select(l => l.Grade.LetterGrade).Distinct().Count() != p.Levels.Length) return null;
        var courses = new HashSet<int>();
        var simulations = new HashSet<long>();
        var credits = new int[p.Levels.Length];
        decimal points = p.OriginalPoints, effort = 0;
        for (int i = 0; i < allocation.Length; i++)
        {
            var c = p.Courses[i];
            int g = allocation[i];
            if (g < 0 || g >= credits.Length || c.Credits <= 0 ||
                c.CourseId == null && c.SimulationCourseId == null ||
                c.CourseId is int id && !courses.Add(id) ||
                c.SimulationCourseId is long sid && !simulations.Add(sid) ||
                c.ReplacedGrade.HasValue && c.SimulationCourseId == null) return null;
            if (p.WhatIfLocks is { } locks && (locks.Length != allocation.Length ||
                locks[i] < -1 || locks[i] >= 0 && locks[i] != g)) return null;
            var grade = p.Levels[g].Grade;
            if (!grade.IsPassed || grade.GradePoint < c.Floor || grade.GradePoint is < 0 or > 4) return null;
            if (p.Improve is { } rule && rule.Benefits[i] > 0 &&
                (g < p.Baseline[i] || g > p.Baseline[i] + 1)) return null;
            credits[g] += c.Credits;
            points += c.Credits * (grade.GradePoint - (c.ReplacedGrade ?? 0));
            if (costs != null) effort += costs[i].Values[g];
        }
        if (p.Mode == DistributionMode.FIXED_DISTRIBUTION && !credits.SequenceEqual(p.Levels.Select(l => l.Credits)))
            return null;
        if (p.Improve != null && (costs == null || effort > p.Improve.Budget)) return null;
        if (credits.Sum() != p.Total - p.Known || points < p.Target * p.Total) return null;
        return new(points / p.Total, costs == null ? null : effort, credits);
    }
}
