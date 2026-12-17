namespace HoTroSinhVien.Dtos.AcademicIntelligence;

public record SkillEvidence(int CourseId, string? Code, string Name, string Semester,
    int Credits, decimal Grade4, decimal Weight, decimal WeightedCredits, decimal Contribution,
    string Source, bool IsVerified);
public record TermScore(string Semester, decimal Score100, List<SkillEvidence> Evidence);
public record SkillTrend(int SkillId, string Direction, decimal? Change, List<TermScore> Terms);
public record SkillResult(int SkillId, string SkillCode, string SkillName, decimal? Score100,
    decimal? AverageGrade4, int CourseCount, int Credits, decimal WeightedCredits,
    string Status, bool? IsVerified, SkillTrend Trend, List<SkillEvidence> Evidence);
public record UnmappedCourse(int? CourseId, string? Code, string Name, int Credits);
public record SkillRanking(int SkillId, string SkillName, decimal Score100, int CourseCount, string Direction);
public record SurveyReadiness(bool Recommended, int CreditsNeeded);
public record SkillProfile(decimal? CurrentGpa, int AnalyzedCourseCount, int AnalyzedCredits,
    int SpecializedCredits, int MappedCourseCount, int UnmappedCourseCount, decimal? CoverageRate,
    bool IsColdStart, List<SkillResult> Skills, List<SkillRanking> TopStrengths,
    List<SkillRanking> ImprovementAreas, List<UnmappedCourse> UnmappedCourses,
    List<string> Warnings, SurveyReadiness Survey, SkillProfile? Reference = null)
{
    public IEnumerable<SkillTrend> Trends => Skills.Select(s => s.Trend);
    public IEnumerable<object> Evidence => Skills.Select(s => new { s.SkillId, s.Evidence });
}
