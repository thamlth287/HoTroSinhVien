using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Services.GradeOptimization;

public record OptimizationPolicy(int MinimumSamples = 3, decimal LimitedWeight = .5m,
    decimal ColdWeight = .25m, int TimeLimitMs = 950);
public record Subject(int? CourseId, long? SimulationCourseId, string? Code, string Name,
    int Credits, int? Semester, string Type, decimal Floor, decimal? ReplacedGrade,
    CourseAffinity? Affinity);
public record Level(GradeScaleItem Grade, int Credits);
public enum DistributionMode { FIXED_DISTRIBUTION, FREE_DISTRIBUTION }
public record Improvement(long[] Benefits, decimal Budget);
public record Problem(Subject[] Courses, Level[] Levels, int[] Baseline, int OriginalCredits,
    decimal OriginalPoints, int Total, decimal Target)
{
    public DistributionMode Mode { get; init; } = DistributionMode.FIXED_DISTRIBUTION;
    public PrioritySkill[] Priorities { get; init; } = [];
    public IReadOnlyList<GoalCourse> GoalRows { get; init; } = [];
    public RetakeSearch? Retakes { get; init; }
    public Improvement? Improve { get; init; }
    // Index in the server grade scale. -1 denotes a free subject.
    public int[]? WhatIfLocks { get; init; }
    public int[]? OriginalPlan { get; init; }
    public int Known => OriginalCredits - Courses.Where(c => c.ReplacedGrade.HasValue).Sum(c => c.Credits);
    public decimal Points => OriginalPoints - Courses.Sum(c => (c.ReplacedGrade ?? 0m) * c.Credits);
}
public record CostRow(decimal[] Values, string Source, decimal PersonalWeight);
public record Solution(string Status, int[]? Assignment, double ModelMs = 0, double SolveMs = 0);
public interface IGradeOptimizationSolver
{
    Solution Solve(Problem problem, CostRow[] costs, int milliseconds, CancellationToken token);
}
