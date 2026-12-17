using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Dtos.GradeOptimization;

public record GradeDistribution([Required] string LetterGrade, [Range(1, 1200)] int Credits);
public record Selection(int? CourseId, long? SimulationCourseId, [Required] string BaselineLetter,
    bool Replacement = false, decimal? MinimumGrade = null);
public record OptimizationRequest([property: System.Text.Json.Serialization.JsonRequired] [Range(0, 4)] decimal TargetGpa, [Range(1, 3000)] int TotalCredits,
    [Required, MinLength(1), MaxLength(80)] Selection[] Courses,
    [Required, MinLength(1), MaxLength(12)] GradeDistribution[] GradeDistribution,
    string Mode = "VERIFIED_ONLY", string? Track = null, decimal? MinimumGrade = null,
    SimulationDraftRequest? Draft = null, string? RowVersion = null);

public record SuggestedCourse(int? CourseId, long? SimulationCourseId, string? CourseCode,
    string CourseName, int Credits, int? SemesterOrder, string CourseType, string SuggestedLetterGrade,
    decimal SuggestedGradePoint, decimal MinimumScore10, decimal? ExpectedGrade, decimal? AffinityScore,
    decimal? SkillFitScore, decimal? SkillCoverage, decimal? RequiredImprovement, decimal? EstimatedEffort,
    string ConfidenceLevel, string CostSource, bool UsedFallback, bool IsPersonalized,
    string StrategyTag, string Explanation, bool? IsVerified, List<string> Warnings, bool Improved = false);

public record OptimizationResponse(string SolverStatus, bool IsPersonalized, bool IsOptimal,
    bool IsFeasible, decimal TargetGpa, decimal? PredictedGpa, int KnownCredits, int RemainingCredits,
    int TotalCredits, decimal? TotalEstimatedEffort, decimal? BaselineEstimatedEffort,
    decimal? EffortReductionPercent, int PersonalizedCourseCount, int FallbackCourseCount,
    double PreparationMs, double ModelMs, double SolveTimeMs, double ValidationMs,
    List<SuggestedCourse> Courses, List<string> Warnings)
{
    public SavePreview? SavePreview { get; set; }
}
