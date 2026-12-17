using System.Text.Json.Serialization;

namespace HoTroSinhVien.Entities;

public class OptimizationPlan
{
    public long Id { get; set; }
    [JsonIgnore] public string StudentId { get; set; } = "";
    [JsonIgnore] public Guid RequestId { get; set; }
    [JsonIgnore] public string SourceHash { get; set; } = "";
    [JsonIgnore] public string CostHash { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal TargetGpa { get; set; }
    public decimal EffectiveTargetGpa { get; set; }
    public decimal? CurrentGpa { get; set; }
    public decimal PredictedGpa { get; set; }
    public int TotalGpaCredits { get; set; }
    public int CompletedCredits { get; set; }
    public int RemainingCredits { get; set; }
    public decimal KnownWeightedPoints { get; set; }
    public string ScenarioType { get; set; } = "";
    public string OptimizationMode { get; set; } = "";
    public decimal MinimumGrade { get; set; }
    public string WeightSource { get; set; } = "";
    public string SolverStatus { get; set; } = "";
    public decimal? EstimatedEffort { get; set; }
    public string? ImprovementStrategy { get; set; }
    public int ImprovementCredits { get; set; }
    public decimal ImprovementGain { get; set; }
    public string? Track { get; set; }
    public string WarningsJson { get; set; } = "[]";
    public bool IsActive { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<OptimizationPlanDetail> Details { get; set; } = [];
}

public class OptimizationPlanDetail
{
    public long Id { get; set; }
    public long OptimizationPlanId { get; set; }
    public int Position { get; set; }
    public int? CourseId { get; set; }
    public long? SimulationCourseId { get; set; }
    public long? StudentCourseId { get; set; }
    public string? CourseCodeSnapshot { get; set; }
    public string CourseNameSnapshot { get; set; } = "";
    public int Credits { get; set; }
    public decimal MinimumGrade { get; set; }
    public string? OriginalGradeLetter { get; set; }
    public decimal? OriginalGrade4 { get; set; }
    public decimal? ReplacedGrade { get; set; }
    public string SuggestedGradeLetter { get; set; } = "";
    public decimal SuggestedGrade4 { get; set; }
    public decimal? AffinityScore { get; set; }
    public decimal? ExpectedGrade { get; set; }
    public decimal? EffortCost { get; set; }
    public decimal? EstimatedEffort { get; set; }
    public string? StrategyTag { get; set; }
    public bool IsLocked { get; set; }
    public bool IsImprovement { get; set; }
    public decimal ImprovementGain { get; set; }
    public string? EligibilityStatus { get; set; }
}
