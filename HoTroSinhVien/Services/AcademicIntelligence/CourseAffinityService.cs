using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Services.Programs;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public class CourseAffinityService(AppDbContext db, ISkillAnalysisService analysis,
    IProgramProgressService progress, IConfiguration configuration)
{
    public static IEnumerable<CourseTarget> Remaining(ProgressResponse plan)
    {
        foreach (var term in plan.Semesters)
        {
            var courses = term.Required.Select(c => (Course:c, Type:"REQUIRED"))
                .Concat(term.Groups.SelectMany(g => g.Options.Where(c => !g.Done || c.Status == "IN_PROGRESS"))
                    .Select(c => (Course:c, Type:"ELECTIVE")));
            foreach (var (course, type) in courses)
                if (course.CourseId is int id && course.Credits is > 0 && course.CountsTowardGpa &&
                    course.Status != "PASSED" && course.MatchStatus != "NEEDS_REVIEW")
                    yield return new(id, course.Code, course.Name, course.Credits.Value, term.SemesterNo, type);
        }
        foreach (var c in plan.OutsideProgram.Where(c => c.Status == "IN_PROGRESS" && c.CountsTowardGpa))
            if (c.CourseId is int id && c.Credits is > 0)
                yield return new(id, c.Code, c.Name, c.Credits.Value, null, "CURRENT");
    }

    internal async Task<Dictionary<int,CourseAffinity>> EvaluateRetakesAsync(
        IReadOnlyList<HoTroSinhVien.Dtos.Gpa.GpaCourseResult> rows, CourseTarget[] targets,
        bool preview,CancellationToken token)
    {
        if (targets.Length==0) return [];
        var ids=rows.Select(c=>c.CourseId).OfType<int>().Distinct().ToArray();
        var (skills,matrix)=await CourseSkillMappingService.LoadAsync(db,ids,token);
        var terms=await db.Semesters.AsNoTracking().ToDictionaryAsync(t=>t.SemesterId,token);
        var scale=await db.GradeConversions.AsNoTracking().ToListAsync(token);
        var threshold=Math.Clamp(configuration.GetValue("AcademicIntelligence:TrendThreshold",3m),0,100);
        var result=new Dictionary<int,CourseAffinity>();
        var policy=Policy();
        foreach (var target in targets)
        {
            token.ThrowIfCancellationRequested();
            var profile=SkillScoreCalculator.Calculate(null,rows.Where(c=>c.CourseId!=target.CourseId),
                skills,matrix,terms,threshold,preview);
            result.Add(target.CourseId,CourseAffinityCalculator.Evaluate(target,profile,
                matrix.GetValueOrDefault(target.CourseId),scale,preview,policy));
        }
        return result;
    }

    public async Task<List<CourseAffinity>?> EvaluateSkillsAsync(string studentId,
        bool preview, string? track, CancellationToken token)
    {
        var plan = await progress.GetProgressAsync(studentId, track, token);
        var profile = await analysis.SkillsOnlyAsync(studentId, token);
        return await EvaluatePlanAsync(studentId, null, preview, plan, token, profile, skillsOnly: true);
    }

    public async Task<List<CourseAffinity>?> EvaluateAsync(string studentId, int[]? requested,
        bool preview, string? track, CancellationToken token)
    {
        var plan = await progress.GetProgressAsync(studentId, track, token);
        return await EvaluatePlanAsync(studentId, requested, preview, plan, token);
    }

    internal async Task<List<CourseAffinity>?> EvaluatePlanAsync(string studentId, int[]? requested,
        bool preview, ProgressResponse plan, CancellationToken token, SkillProfile? prepared = null, bool skillsOnly = false)
    {
        var targets = Remaining(plan).DistinctBy(c => c.CourseId)
            .Where(c => requested == null || requested.Contains(c.CourseId)).ToList();
        if (requested != null && targets.Count != requested.Distinct().Count()) return null;
        if (targets.Count == 0) return [];
        var profile = prepared ?? await analysis.ProfileAsync(studentId, token);
        if (preview) profile = profile.Reference ?? profile;
        var (_, matrix) = await CourseSkillMappingService.LoadAsync(db, targets.Select(t => t.CourseId).ToArray(), token);
        var scale = await db.GradeConversions.AsNoTracking().ToListAsync(token);
        var policy = Policy();
        // Rebuild for the graduation track actually selected in the simulator.
        var curriculum = preview && !skillsOnly ? CurriculumAdvisor.Build(plan,scale) : null;
        var results = targets.Select(target =>
        {
            var score = CourseAffinityCalculator.Evaluate(target, profile,
                matrix.GetValueOrDefault(target.CourseId), scale, preview, policy);
            if (curriculum == null || score.IsVerified == true && score.ExpectedGrade.HasValue) return score;
            var course = curriculum.Remaining.FirstOrDefault(c=>c.Id==target.CourseId);
            if (course?.Estimate is not decimal expected) return score;
            var evidence=curriculum.Groups.Single(g=>g.Name==course.Group).Evidence
                .Where(e=>e.CourseId!=target.CourseId).ToList();
            var cost=1m/(policy.Offset+expected/4m);
            var options=score.GradeEffortOptions.Select(g=>{
                var delta=Math.Max(0m,g.GradePoint-expected);
                return g with { RequiredImprovement=delta, EstimatedEffort=cost*delta };
            }).ToList();
            return score with {
                AffinityScore=null, SkillFitScore=expected/4m, SkillCoverage=null,
                ExpectedGrade=expected, ExpectedLetterGrade=scale.OrderBy(g=>Math.Abs(g.GradePoint-expected)).FirstOrDefault()?.LetterGrade,
                EffortCost=cost, IsVerified=false, SkillContributions=[], EvidenceCourses=evidence,
                GradeEffortOptions=options,
                ConfidenceLevel=!profile.IsColdStart && evidence.Count>=policy.MinimumCourses &&
                    evidence.Sum(e=>e.Credits)>=policy.MinimumCredits ? "SUFFICIENT":"LIMITED",
                Warnings=[$"Tham khảo theo nhóm {course.Group}. {course.Reason}"]
            };
        }).ToList();
        if (plan.OutsideProgram.Count > 0)
            foreach (var item in results) item.Warnings.Add("Bảng điểm chưa khớp hoàn toàn với chương trình. Hãy kiểm tra lại môn cần học.");
        return results;
    }
    private AffinityPolicy Policy()
    {
        var policy = configuration.GetSection("AcademicIntelligence:Affinity").Get<AffinityPolicy>() ?? new();
        if (policy.MinimumCoverage is <= 0 or > 1 || policy.Offset is < .000001m or > 100 ||
            policy.MinimumCourses < 1 || policy.MinimumCredits < 1 || policy.GradeFloor is < 0 or > 4)
            throw new InvalidOperationException("Cấu hình đánh giá độ phù hợp không hợp lệ.");
        return policy;
    }
}
