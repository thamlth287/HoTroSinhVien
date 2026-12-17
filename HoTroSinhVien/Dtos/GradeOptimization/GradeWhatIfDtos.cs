using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Dtos.GradeOptimization;

public record WhatIfLock(int? CourseId, long? SimulationCourseId, string? LetterGrade);
public record WhatIfRequest([property: JsonRequired][Range(0,4)] decimal TargetGpa,
    [Range(1,3000)] int TotalCredits, [Required,MinLength(1),MaxLength(80)] Selection[] Courses,
    [Required,MaxLength(80)] WhatIfLock[] LockedGrades, [Required] string RowVersion,
    string ScenarioType = "FIXED_DISTRIBUTION", string? AdjustmentMode = null,
    [MaxLength(12)] GradeDistribution[]? GradeDistribution = null, decimal? SafetyMargin = null,
    string Mode = "VERIFIED_ONLY", string? Track = null, decimal? MinimumGrade = null,
    SimulationDraftRequest? Draft = null);

public record WhatIfCourse(int? CourseId, long? SimulationCourseId, string Key, string? CourseCode,
    string CourseName, int Credits, string OriginalLetterGrade, decimal OriginalGradePoint,
    bool IsWhatIfLocked, string? LockedLetterGrade, decimal? LockedGradePoint,
    string? NewLetterGrade, decimal? NewGradePoint, decimal? GradeDifference,
    decimal? WeightedPointDifference, decimal? OriginalEstimatedEffort, decimal? NewEstimatedEffort,
    decimal? EffortDifference, string ChangeType, string ChangeReason, decimal? PotentialGpaGain,
    string? CostSource);

public record WhatIfBounds(int KnownCredits, decimal KnownWeightedPoints, int TotalCredits,
    int LockedCredits, decimal LockedWeightedPoints, int UnlockedCredits, decimal RequiredRemainingPoints,
    decimal? RequiredAverageUnlocked, decimal MaxAchievableGpa, decimal MinAchievableGpa,
    decimal EffectiveTargetGpa, decimal MissingWeightedPoints, decimal MaximumSafetyMargin);

public record WhatIfResponse(string SolverStatus, string BusinessStatus, bool IsFeasible, bool IsOptimal,
    decimal TargetGpa, decimal EffectiveTargetGpa, decimal OriginalGpa, decimal? NewGpa,
    decimal? MaxAchievableGpa, decimal? MinAchievableGpa, decimal? RequiredAverageUnlocked,
    int LockedCredits, int UnlockedCredits, int LockedCourseCount, int IncreasedCourseCount,
    int DecreasedCourseCount, int UnchangedCourseCount, decimal? OriginalEstimatedEffort,
    decimal? NewEstimatedEffort, decimal? EffortDifference, decimal? EffortDifferencePercent,
    decimal? MissingWeightedPoints, WhatIfBounds? Bounds, WhatIfCourse[] Courses,
    List<string> Warnings, List<string> Suggestions, double PreparationMs, double ModelMs,
    double SolveTimeMs, double ValidationMs, double TotalTimeMs, decimal? MaxEffort)
{
    public SavePreview? SavePreview { get; set; }
}
