using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.AcademicIntelligence;

public record AffinityRequest([Required, MinLength(1), MaxLength(500)] int[] CourseIds);
public record CourseTarget(int CourseId, string? CourseCode, string CourseName, int Credits,
    int? SemesterOrder, string CourseType);
public record SkillDimension(int SkillId, string SkillCode, string SkillName, decimal? Score,
    int EvidenceCount, int EvidenceCredits, string ConfidenceLevel, string Trend, bool? IsVerified)
{
    public bool HasData => Score.HasValue;
}
public record Contribution(SkillDimension Skill, decimal Weight, decimal? GradeContribution,
    string Source, bool IsVerified);
public record CourseEvidence(int CourseId, string? Code, string Name, string Semester, int Credits, decimal Grade4);
public record GradeEffort(string LetterGrade, decimal GradePoint, decimal MinimumScore10,
    decimal? RequiredImprovement, decimal? EstimatedEffort);
public record CourseAffinity([property: System.Text.Json.Serialization.JsonIgnore] CourseTarget Target, decimal? AffinityScore, decimal? SkillFitScore,
    decimal? SkillCoverage, decimal? ExpectedGrade, string? ExpectedLetterGrade, decimal? EffortCost,
    string ConfidenceLevel, bool IsColdStart, bool? IsVerified, List<Contribution> SkillContributions,
    List<CourseEvidence> EvidenceCourses, List<GradeEffort> GradeEffortOptions, List<string> Warnings)
    : CourseTarget(Target.CourseId, Target.CourseCode, Target.CourseName, Target.Credits,
        Target.SemesterOrder, Target.CourseType)
{
    public int EvidenceCount => EvidenceCourses.Count;
    public int EvidenceCredits => EvidenceCourses.Sum(e => e.Credits);
    public bool CanPersonalize => ConfidenceLevel == "SUFFICIENT" && IsVerified == true;
}
