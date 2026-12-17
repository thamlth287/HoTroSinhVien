using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HoTroSinhVien.Dtos.Simulation;

namespace HoTroSinhVien.Dtos.GradeOptimization;

public record RetakeSelection(long StudentCourseId,[Required] string LetterGrade);
public record ImprovementRequest([property: JsonRequired][Range(0,4)] decimal TargetGpa,
    [Range(1,3000)] int TotalCredits,[Required,MaxLength(80)] ScenarioSelection[] Courses,
    [Required] string RowVersion, string Mode="VERIFIED_ONLY",string? Track=null,
    decimal? MinimumGrade=null,SimulationDraftRequest? Draft=null,string ScenarioType="MIN_EFFORT",
    decimal? SafetyMargin=null,string AdjustmentMode="REBALANCE",[MaxLength(80)] WhatIfLock[]? LockedGrades=null,
    [Range(0,300)] int? MaxCourses=null,[Range(0,3000)] int? MaxCredits=null,
    [MaxLength(300)] RetakeSelection[]? Selected=null,bool ReducePressure=false,Guid? OriginalTicket=null);

public record GainOption(string LetterGrade, decimal GradePoint, decimal MinimumScore10,
    decimal WeightedPointGain, decimal GpaGain, decimal? EstimatedEffort);
public record RetakeCourse(int? CourseId,long StudentCourseId,string? CourseCode,string CourseName,
    string Semester,int Credits, decimal? CurrentGradePoint,string? CurrentLetterGrade,decimal? CurrentWeightedPoints,
    string EligibilityStatus,string EligibilityReason,bool IncludeInGpa,bool IsAlreadyInPlan,
    decimal? MaximumAllowedGrade,decimal? ExpectedGrade,decimal? AffinityScore,decimal? SkillFitScore,
    string ConfidenceLevel,string? CostSource,GainOption[] Options,List<string> Warnings,
    GainOption? Suggested=null)
{
    public decimal? EffortCost { get; init; }
    public decimal? SuggestedGradePoint=>Suggested?.GradePoint;
    public string? SuggestedLetterGrade=>Suggested?.LetterGrade;
    public decimal? PotentialWeightedPointGain=>Options.LastOrDefault()?.WeightedPointGain;
    public decimal? PotentialGpaGain=>Options.LastOrDefault()?.GpaGain;
    public decimal? EstimatedEffort=>Suggested?.EstimatedEffort;
}
public record RetakePlan(string StrategyType,string SolverStatus,bool IsOptimal,bool IsFeasible,
    int ImprovementCourseCount,int ImprovementCredits,decimal TotalWeightedPointGain,
    decimal? ProjectedCurrentGpa,decimal? NewMaxAchievableGpa,decimal? PredictedFinalGpa,
    decimal? TotalEstimatedEffort,RetakeCourse[] ImprovementCourses,SuggestedCourse[] RemainingCoursePlan,
    string Explanation,List<string> Warnings,double ModelMs,double SolveMs,double ValidationMs,
    decimal? RemainingMissingPoints=null)
{
    public SavePreview? SavePreview { get; set; }
}
public record ImprovementResponse(decimal? CurrentGpa,decimal TargetGpa,decimal EffectiveTargetGpa,
    decimal OriginalMaxAchievableGpa,decimal MissingGpa,decimal MissingWeightedPoints,
    RetakeCourse[] CandidateCourses,RetakePlan[] Recommendations,List<string> Warnings,
    decimal? RequiredAverage,decimal? MinimumTopGradeShare,decimal? Coverage,bool HighPressure,
    double TranscriptMs,double CandidateMs,double CostMs,double TotalMs)
{
    public int EligibleCourseCount=>CandidateCourses.Count(c=>c.EligibilityStatus=="ELIGIBLE");
    public int NeedsVerificationCount=>CandidateCourses.Count(c=>c.EligibilityStatus=="NEEDS_VERIFICATION");
}
