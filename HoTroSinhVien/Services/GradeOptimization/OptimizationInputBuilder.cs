using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Dtos.Simulation;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Services.Programs;

namespace HoTroSinhVien.Services.GradeOptimization;

public class OptimizationInputBuilder(ISimulationService simulation, IProgramProgressService progress,
    CourseAffinityService affinity, IConfiguration config, ISkillAnalysisService analysis)
{
    public async Task<int> RemainingRepeatCredits(string student,string? track,
        IEnumerable<HoTroSinhVien.Dtos.Gpa.GpaCourseResult> rows,CancellationToken token)
    {
        var plan=await progress.GetProgressAsync(student,track,token);
        var history=rows.Where(c=>c.HasRepeatHistory).ToList();
        if(history.Any(c=>c.Credits is not >0)) return 0;
        return (plan.Totals?.RequiredCredits??0)/20-history.Sum(c=>c.Credits??0);
    }
    internal (Problem Problem, OptimizationRequest Request, decimal Floor)? Prepared { get; private set; }

    public async Task<Problem> BuildAsync(string student, OptimizationRequest request, List<string> warnings,
        CancellationToken token, DistributionMode mode = DistributionMode.FIXED_DISTRIBUTION)
    {
        var free = mode == DistributionMode.FREE_DISTRIBUTION;
        if (request.Mode is not ("VERIFIED_ONLY" or "INCLUDE_PROPOSED") ||
            request.Track is not (null or ProgramRules.Tracks.Thesis or ProgramRules.Tracks.Exam) ||
            request.MinimumGrade is < 0 or > 4 || request.TargetGpa != decimal.Round(request.TargetGpa, 6) ||
            request.Courses.Any(c => c == null || c.MinimumGrade is < 0 or > 4) ||
            request.GradeDistribution.Any(d => d == null) || request.Draft?.Changes.Any(x => x == null) == true)
            throw new BusinessRuleException("Kiểm tra lại phạm vi, nguồn trọng số và điểm sàn.");
        var dashboard = request.Draft != null
            ? await simulation.PreviewAsync(student, request.Draft, new(), token)
            : await simulation.GetDashboardAsync(student, new(), token);
        if (request.RowVersion != null && request.RowVersion != dashboard.RowVersion)
            throw new BusinessRuleException("Bảng giả lập đã thay đổi. Hãy tải lại bảng.");
        var goal = dashboard.Goal;
        var plan = await progress.GetProgressAsync(student, request.Track, token);
        if (plan.ProgramId == null || plan.OutsideProgram.Count > 0 || !goal.Reliable)
            warnings.Add("Kế hoạch tạm tính. Bảng điểm hoặc chương trình chưa đối chiếu đầy đủ.");
        var targets = CourseAffinityService.Remaining(plan).DistinctBy(c => c.CourseId).ToDictionary(c => c.CourseId);
        var ids = request.Courses.Select(c => c.CourseId).OfType<int>().ToArray();
        if (ids.Distinct().Count() != ids.Length || ids.Any(i => !targets.ContainsKey(i)))
            throw new BusinessRuleException("Môn bị trùng hoặc ngoài phạm vi chương trình đã chọn.");
        var preview = request.Mode == "INCLUDE_PROPOSED";
        var profile = free && ids.Length > 0 ? await analysis.ProfileAsync(student, token) : null;
        var scores = ids.Length == 0 ? [] : await affinity.EvaluatePlanAsync(student, ids, preview, plan, token, profile)
            ?? throw new BusinessRuleException("Không xác định được phạm vi môn.");
        if (scores.Any(s => s.IsVerified == false)) warnings.Add("Có sử dụng trọng số đề xuất chưa được xác minh.");
        if (scores.Any(s => s.IsColdStart)) warnings.Add("Chưa đủ 15 tín chỉ chuyên ngành để cá nhân hóa đáng tin cậy.");
        var catalog = plan.Semesters.SelectMany(s => s.Required.Concat(s.Groups.SelectMany(g => g.Options))).ToList();
        var floor = Math.Max(config.GetValue("AcademicIntelligence:Affinity:GradeFloor", 2m), request.MinimumGrade ?? 0);
        var levels = free
            ? goal.GradeScales.Where(g => g.IsPassed && g.GradePoint >= floor).OrderBy(g => g.GradePoint)
                .Select(g => new Level(g, 0)).ToArray()
            : request.GradeDistribution.Select(d =>
        {
            var grade = goal.GradeScales.SingleOrDefault(g => g.LetterGrade == d.LetterGrade && g.IsPassed);
            if (grade == null) throw new BusinessRuleException("Điểm chữ không hợp lệ.");
            return new Level(grade, d.Credits);
        }).OrderBy(l => l.Grade.GradePoint).ToArray();
        if (levels.Length == 0) throw new BusinessRuleException("Không có mức điểm đạt điểm sàn.");
        if (levels.DistinctBy(l => l.Grade.LetterGrade).Count() != levels.Length)
            throw new BusinessRuleException("Trùng mức điểm.");
        var rows = goal.Courses.ToDictionary(c => c.SimulationCourseId);
        var used = new HashSet<long>();
        var subjects = new List<Subject>();
        var baseline = new List<int>();
        foreach (var selection in request.Courses)
        {
            var item = catalog.FirstOrDefault(c => c.CourseId != null && c.CourseId == selection.CourseId);
            var course = selection.CourseId is int cid ? targets[cid] : null;
            var row = selection.SimulationCourseId is long sid ? rows.GetValueOrDefault(sid) : null;
            if (course == null && row == null || selection.SimulationCourseId.HasValue && row == null ||
                row != null && (!used.Add(row.SimulationCourseId) || !row.IncludeInGpa ||
                    row.Status == "UNMAPPED" || row.Credits is not > 0) ||
                selection.Replacement != (row?.Grade4 != null))
                throw new BusinessRuleException("Môn giả lập không hợp lệ hoặc sai trạng thái học lại.");
            if (course != null)
            {
                bool Matches(GoalCourse r) => r.SourceStudentCourseId != null
                    ? r.SourceStudentCourseId == item?.StudentCourseId ||
                      plan.OutsideProgram.Any(o => o.CourseId == course.CourseId && o.StudentCourseId == r.SourceStudentCourseId)
                    : Same(r, course.CourseCode, course.CourseName);
                var matched = goal.Courses.Where(Matches).ToList();
                if (matched.Count > 1 || matched.SingleOrDefault() != row ||
                    row != null && (row.Credits != course.Credits || row.Status == "PASSED"))
                    throw new BusinessRuleException("Liên kết môn chương trình và bảng giả lập không nhất quán.");
            }
            else if (row != null && plan.OtherTrack?.Any(c => Same(row, c.Code, c.Name)) == true)
                throw new BusinessRuleException("Môn không thuộc hướng tốt nghiệp đã chọn.");
            var subject = new Subject(course?.CourseId, row?.SimulationCourseId, course?.CourseCode ?? row?.Code,
                course?.CourseName ?? row!.Name, course?.Credits ?? row!.Credits!.Value, course?.SemesterOrder,
                selection.Replacement ? "RETAKE" : course?.CourseType ?? "SIMULATION",
                Math.Max(floor, selection.MinimumGrade ?? 0), row?.Grade4,
                scores.FirstOrDefault(s => s.CourseId == selection.CourseId));
            if (subjects.Any(c => CourseRules.NameKey(c.Name) == CourseRules.NameKey(subject.Name) ||
                !string.IsNullOrWhiteSpace(c.Code) && string.Equals(c.Code, subject.Code, StringComparison.OrdinalIgnoreCase)))
                throw new BusinessRuleException("Trùng môn trong phạm vi tối ưu.");
            subjects.Add(subject);
            if (free) continue;
            var index = Array.FindIndex(levels, l => l.Grade.LetterGrade == selection.BaselineLetter);
            if (index < 0) throw new BusinessRuleException("Điểm cơ bản không thuộc phương án đã chọn.");
            baseline.Add(index);
        }
        var problem = new Problem(subjects.ToArray(), levels, baseline.ToArray(), goal.KnownCredits,
            goal.KnownWeightedPoints, request.TotalCredits, request.TargetGpa)
        {
            Mode = mode, GoalRows = goal.Courses,
            Priorities = profile == null ? [] : WeaknessPriorityCalculator.Select(
                preview ? profile.Reference ?? profile : profile, preview)
        };
        var sum = subjects.Sum(c => c.Credits);
        if (problem.Known + sum != problem.Total || !free && levels.Sum(l => l.Credits) != sum)
            throw new BusinessRuleException("Tổng tín chỉ không khớp. Kiểm tra môn học lại và phạm vi mô phỏng.");
        Prepared = (problem, request, floor);
        return problem;
    }

    private static bool Same(GoalCourse row, string? code, string name) =>
        !string.IsNullOrWhiteSpace(code) && string.Equals(code.Trim(), row.Code?.Trim(), StringComparison.OrdinalIgnoreCase)
        || CourseRules.NameKey(row.Name) == CourseRules.NameKey(name);
}
