using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Services.Programs;

/// <summary>Ghép môn của chương trình đào tạo với bảng điểm (lần học mới nhất) để tính tiến độ.
/// Ghép theo course_id, không được thì theo tên môn (môn cũ chưa có mã / nhập tay).</summary>
public static class ProgramProgressCalculator
{
    public static class States
    {
        public const string Passed = "PASSED";
        public const string InProgress = "IN_PROGRESS";
        public const string Failed = "FAILED";
        public const string NotTaken = "NOT_TAKEN";
    }

    /// <summary>Một môn trong chương trình (đã đọc sẵn từ CSDL).</summary>
    public sealed record PlanCourse(int CourseId, string? Code, string Name, byte? Credits, byte SemesterNo,
        string Requirement, int? GroupId, string? Track, short SortOrder);

    public sealed record PlanGroup(int GroupId, byte SemesterNo, string Title, string? GroupCode, byte CreditsRequired);

    public static string StateOf(string gpaStatus) => gpaStatus switch
    {
        GpaCalculator.Statuses.Passed => States.Passed,
        GpaCalculator.Statuses.Failed or GpaCalculator.Statuses.Debt => States.Failed,
        _ => States.InProgress
    };

    /// <summary>Hướng mặc định: đã có điểm môn hướng thi tốt nghiệp mà chưa có môn đồ án -> THI_TN, còn lại DO_AN.</summary>
    public static string? DefaultTrack(IReadOnlyList<PlanCourse> plan, IReadOnlyList<GpaCourseResult> grades)
    {
        if (!plan.Any(p => p.Track is not null))
        {
            return null;
        }

        var index = Index(grades);
        bool Taken(string track) => plan.Any(p => p.Track == track && Find(index, p) is not null);
        return Taken(ProgramRules.Tracks.Exam) && !Taken(ProgramRules.Tracks.Thesis) ? ProgramRules.Tracks.Exam : ProgramRules.Tracks.Thesis;
    }

    public static ProgressResponse Compute(int programId, string programName, IReadOnlyList<PlanCourse> plan,
        IReadOnlyList<PlanGroup> groups, IReadOnlyList<GpaCourseResult> grades, string? track)
    {
        var hasTracks = plan.Any(p => p.Track is not null);
        track = hasTracks ? track ?? DefaultTrack(plan, grades) : null;
        var visible = plan.Where(p => p.Track is null || p.Track == track).ToList();

        var index = Index(grades);
        var used = new HashSet<long>();

        ProgressCourseItem Item(PlanCourse p)
        {
            var g = Find(index, p);
            if (g is null)
            {
                return new ProgressCourseItem(p.CourseId, p.Code, p.Name, p.Credits, p.Track, States.NotTaken, null, null, null, null);
            }

            used.Add(g.StudentCourseId);
            return new ProgressCourseItem(p.CourseId, p.Code, p.Name, p.Credits ?? g.Credits, p.Track, StateOf(g.Status),
                g.LetterGrade, g.Grade4, g.AcademicYear, g.TermNo);
        }

        var semesters = new List<ProgressSemesterItem>();
        int requiredCredits = 0, earned = 0, inProgress = 0, passed = 0, failed = 0, notTaken = 0, groupsDone = 0;
        int groupCount = 0, requiredCount = 0;

        foreach (var no in visible.Select(p => p.SemesterNo).Concat(groups.Select(g => g.SemesterNo)).Distinct().Order())
        {
            var required = visible.Where(p => p.SemesterNo == no && p.GroupId is null)
                .OrderBy(p => p.SortOrder).Select(Item).ToList();
            requiredCount += required.Count;
            foreach (var c in required)
            {
                var credits = c.Credits ?? 0;
                requiredCredits += credits;
                switch (c.Status)
                {
                    case States.Passed: earned += credits; passed++; break;
                    case States.InProgress: inProgress += credits; break;
                    case States.Failed: failed++; break;
                    default: notTaken++; break;
                }
            }

            var groupItems = new List<ProgressGroupItem>();
            foreach (var g in groups.Where(g => g.SemesterNo == no).OrderBy(g => g.GroupId))
            {
                var options = visible.Where(p => p.GroupId == g.GroupId).OrderBy(p => p.SortOrder).Select(Item).ToList();
                if (options.Count == 0)
                {
                    continue; // nhóm chỉ có môn của hướng tốt nghiệp khác
                }

                var got = options.Where(o => o.Status == States.Passed).Sum(o => o.Credits ?? 0);
                var pending = options.Where(o => o.Status == States.InProgress).Sum(o => o.Credits ?? 0);
                var done = got >= g.CreditsRequired;
                groupCount++;
                if (done)
                {
                    groupsDone++;
                }

                requiredCredits += g.CreditsRequired;
                earned += Math.Min(got, g.CreditsRequired);
                inProgress += Math.Min(pending, Math.Max(0, g.CreditsRequired - got));
                groupItems.Add(new ProgressGroupItem(g.GroupId, g.Title, g.GroupCode, g.CreditsRequired, got, done, options));
            }

            if (required.Count > 0 || groupItems.Count > 0)
            {
                semesters.Add(new ProgressSemesterItem(no, required, groupItems));
            }
        }

        var outside = grades.Where(g => !used.Contains(g.StudentCourseId))
            .OrderBy(g => g.AcademicYear).ThenBy(g => g.TermNo).ThenBy(g => g.CourseName)
            .Select(g => new ProgressCourseItem(g.CourseId, g.CourseCode, g.CourseName, g.Credits, null, StateOf(g.Status),
                g.LetterGrade, g.Grade4, g.AcademicYear, g.TermNo))
            .ToList();

        var totals = new ProgressTotals(requiredCredits, earned, inProgress,
            requiredCount,
            passed, failed, notTaken, groupCount, groupsDone);

        return new ProgressResponse(programId, programName, track, hasTracks, totals, semesters, outside);
    }

    private sealed record GradeIndex(Dictionary<int, List<GpaCourseResult>> ById, Dictionary<string, List<GpaCourseResult>> ByName);

    private static GradeIndex Index(IReadOnlyList<GpaCourseResult> grades) => new(
        grades.Where(g => g.CourseId is not null).GroupBy(g => g.CourseId!.Value).ToDictionary(g => g.Key, g => g.ToList()),
        grades.GroupBy(g => CourseRules.NameKey(g.CourseName)).ToDictionary(g => g.Key, g => g.ToList()));

    /// <summary>Lần học tốt nhất của môn: đạt > đang học > trượt; cùng trạng thái lấy điểm cao hơn, học sau hơn.</summary>
    private static GpaCourseResult? Find(GradeIndex index, PlanCourse p)
    {
        var list = index.ById.GetValueOrDefault(p.CourseId) ?? index.ByName.GetValueOrDefault(CourseRules.NameKey(p.Name));
        return list?
            .OrderBy(g => StateOf(g.Status) switch { States.Passed => 0, States.InProgress => 1, _ => 2 })
            .ThenByDescending(g => g.Grade4 ?? -1)
            .ThenByDescending(g => g.AcademicYear).ThenByDescending(g => g.TermNo)
            .FirstOrDefault();
    }
}
