using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Services.AcademicIntelligence;

// Offline only. Supply all attempts, before selecting the latest attempt.
public static class AffinityBacktest
{
    public record Observation(GpaCourseResult Course, DateTime UpdatedAt);
    public record Prediction(string Course, string Semester, decimal Actual, decimal? Expected,
        decimal? PriorGpa, decimal? Coverage, string Confidence, bool ColdStart);
    public record Metrics(int Total, int Paired, decimal? Coverage, decimal? Mae, double? Rmse,
        decimal? BaselineMae, double? BaselineRmse);

    private record Attempt(Observation Observation, Semester Semester) : CourseAttemptRules.IAttempt
    {
        public GpaCourseResult Row => Observation.Course;
        public string CourseName => Row.CourseName;
        public string? CourseCode => Row.CourseCode;
        public DateOnly SemesterStart => Semester.StartDate;
        public string SemesterName => Semester.Name;
        public DateTime UpdatedAt => Observation.UpdatedAt;
        public long Id => Row.StudentCourseId;
        public string Code => GpaCalculator.NormalizeCode(Row.SpecialGradeCode);
    }

    public static List<Prediction> Run(IEnumerable<Observation> transcript,
        IReadOnlyDictionary<int, Semester> terms, IReadOnlyList<Skill> skills,
        IReadOnlyDictionary<int, List<SkillWeight>> matrix, IReadOnlyList<GradeConversion> scale,
        bool preview, AffinityPolicy policy, CourseAttemptRules.Policy attemptsPolicy = CourseAttemptRules.Policy.LegacyLatest)
    {
        var attempts = transcript.Where(o => o.Course.IsOfficial)
            .Select(o => new Attempt(o, terms[o.Course.SemesterId])).OrderBy(a => a.SemesterStart).ToList();
        var results = new List<Prediction>();
        foreach (var target in attempts.Where(a => SkillScoreCalculator.Eligible(a.Row)))
        {
            var c = target.Row;
            var previous = attempts.Where(a => a.SemesterStart < target.SemesterStart &&
                (c.CourseId == null || a.Row.CourseId != c.CourseId) &&
                CourseAttemptRules.NameKey(a.CourseName) != CourseAttemptRules.NameKey(c.CourseName));
            var past = CourseAttemptRules.Select(previous, attemptsPolicy, a => a.Row.Grade4).Select(x => x.Attempt.Row).ToArray();
            var baseline = GpaCalculator.Average(past.Where(r => r.IncludeInGpa && r.Credits > 0 && r.Grade4.HasValue)
                .Select(r => (r.Grade4!.Value, r.Credits!.Value)));
            var profile = SkillScoreCalculator.Calculate(baseline, past, skills, matrix, terms, 3m, preview);
            var id = c.CourseId ?? -1;
            var prediction = CourseAffinityCalculator.Evaluate(new(id, c.CourseCode, c.CourseName,
                c.Credits!.Value, null, "HISTORY"), profile, matrix.GetValueOrDefault(id), scale, preview, policy);
            results.Add(new(c.CourseName, target.SemesterName, c.Grade4!.Value, prediction.ExpectedGrade,
                baseline, prediction.SkillCoverage, prediction.ConfidenceLevel, prediction.IsColdStart));
        }
        return results;
    }

    public static Metrics Summarize(IReadOnlyList<Prediction> results)
    {
        var paired = results.Where(r => r.Expected.HasValue && r.PriorGpa.HasValue).ToArray();
        decimal? coverage = results.Count == 0 ? null : (decimal)paired.Length / results.Count;
        if (paired.Length == 0) return new(results.Count, 0, coverage, null, null, null, null);
        static double Rmse(decimal[] errors) => Math.Sqrt((double)errors.Average(x => x*x));
        var errors = paired.Select(r => r.Expected!.Value - r.Actual).ToArray();
        var baseline = paired.Select(r => r.PriorGpa!.Value - r.Actual).ToArray();
        return new(results.Count, paired.Length, coverage, errors.Average(Math.Abs), Rmse(errors),
            baseline.Average(Math.Abs), Rmse(baseline));
    }
}
