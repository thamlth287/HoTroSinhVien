using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Dtos.GradeOptimization;

public record ScenarioSelection(int? CourseId, long? SimulationCourseId, bool Replacement = false,
    decimal? MinimumGrade = null);

public record ScenarioRequest([property: JsonRequired][Range(0, 4)] decimal TargetGpa,
    [Range(1, 3000)] int TotalCredits, [Required, MinLength(1), MaxLength(80)] ScenarioSelection[] Courses,
    string Mode = "VERIFIED_ONLY", string? Track = null, decimal? MinimumGrade = null,
    decimal? SafetyMargin = null, SimulationDraftRequest? Draft = null, string? RowVersion = null);

public record PrioritySkill(int SkillId, string SkillName, decimal Score);
public record ScenarioDistribution(string LetterGrade, int Credits, int CourseCount);
public record GradeScenario(string ScenarioType, string DisplayName, string Description, string SolverStatus,
    bool IsOptimal, bool IsFeasible, bool IsPersonalized, decimal RequestedTargetGpa,
    decimal EffectiveTargetGpa, decimal? PredictedGpa, decimal? GpaBuffer, decimal SafetyMargin,
    decimal? TotalEstimatedEffort, decimal? EffortDifference, decimal? EffortDifferencePercent,
    int PersonalizedCourseCount, int FallbackCourseCount, int ImprovedCourseCount,
    PrioritySkill[] PrioritySkills, ScenarioDistribution[] GradeDistribution, SuggestedCourse[] Courses,
    List<string> Warnings, double SolveTimeMs, double ValidationMs, decimal? MaxEffort)
{
    public SavePreview? SavePreview { get; set; }
}

public record ScenarioResponse(decimal TargetGpa, int KnownCredits, int RemainingCredits, int TotalCredits,
    decimal MaxAchievableGpa, decimal MaxSafetyMargin, decimal MinimumGrade, GradeScenario[] Scenarios,
    double PreparationMs, double TotalTimeMs, List<string> Warnings);
