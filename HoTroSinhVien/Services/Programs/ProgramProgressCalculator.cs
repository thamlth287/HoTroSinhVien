using System.Globalization;
using System.Text;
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
        string Requirement, int? GroupId, string? Track, short SortOrder, bool CountsTowardGpa = false);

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

        var index = Index(plan, grades, []);
        bool Taken(string track) => plan.Any(p => p.Track == track && Find(index, p) is not null);
        return Taken(ProgramRules.Tracks.Exam) && !Taken(ProgramRules.Tracks.Thesis) ? ProgramRules.Tracks.Exam : ProgramRules.Tracks.Thesis;
    }

    public static ProgressResponse Compute(int programId, string programName, IReadOnlyList<PlanCourse> plan,
        IReadOnlyList<PlanGroup> groups, IReadOnlyList<GpaCourseResult> grades, string? track, IReadOnlyList<ApprovedLink>? approved = null)
    {
        var hasTracks = plan.Any(p => p.Track is not null);
        track = hasTracks ? track ?? DefaultTrack(plan, grades) : null;
        var visible = plan.Where(p => p.Track is null || p.Track == track)
            .DistinctBy(p => p.CourseId).ToList();

        var index = Index(visible, grades, approved?.Where(l => l.ProgramId == programId).ToList() ?? []);
        var used = new HashSet<long>();

        ProgressCourseItem Item(PlanCourse p)
        {
            var g = Find(index, p);
            if (g is null)
            {
                var conflict = grades.Any(row => row.Status == GpaCalculator.Statuses.Passed &&
                    !index.Values.Any(m => m.Grade.StudentCourseId == row.StudentCourseId) &&
                    (row.CourseId == p.CourseId || Name(row.CourseName) == Name(p.Name) ||
                    (!string.IsNullOrWhiteSpace(p.Code) && CourseRules.NormalizeCode(p.Code) == CourseRules.NormalizeCode(row.CourseCode ?? ""))));
                return new ProgressCourseItem(p.CourseId, p.Code, p.Name, p.Credits, p.Track, States.NotTaken,
                    null, null, null, null, p.CountsTowardGpa, MatchStatus: conflict ? "NEEDS_REVIEW" : null);
            }

            used.Add(g.StudentCourseId);
            return new ProgressCourseItem(p.CourseId, p.Code, p.Name, index[p.CourseId].Credits, p.Track, StateOf(g.Status),
                g.LetterGrade, g.Grade4, g.AcademicYear, g.TermNo, p.CountsTowardGpa, g.StudentCourseId, g.Credits, index[p.CourseId].Kind);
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
            .Select(g =>
            {
                var candidates = visible.Where(p => Candidate(p, g))
                    .Select(p => $"{p.Code} {p.Name} ({p.Credits} TC)").Distinct().ToList();
                return new ProgressCourseItem(g.CourseId, g.CourseCode, g.CourseName, g.Credits, null, StateOf(g.Status),
                    g.LetterGrade, g.Grade4, g.AcademicYear, g.TermNo, g.IncludeInGpa, g.StudentCourseId, g.Credits,
                    candidates.Count > 0 ? "NEEDS_REVIEW" : "UNMATCHED", candidates);
            })
            .ToList();

        var totals = new ProgressTotals(requiredCredits, earned, inProgress,
            requiredCount,
            passed, failed, notTaken, groupCount, groupsDone);

        var otherTrack = plan.Where(p => p.Track != null && p.Track != track)
            .ExceptBy(visible.Select(p => p.CourseId), p => p.CourseId)
            .Select(p => new ProgressCourseItem(p.CourseId, p.Code, p.Name, p.Credits, p.Track,
                States.NotTaken, null, null, null, null, p.CountsTowardGpa)).ToList();
        return new ProgressResponse(programId, programName, track, hasTracks, totals, semesters, outside, otherTrack);
    }

    public sealed record ApprovedLink(int ProgramId, int SourceCourseId, int TargetCourseId, int RecognitionCredits);
    private sealed record MatchResult(GpaCourseResult Grade, string Kind, int Credits);

    private static string Name(string name) => string.Join(" ", new string(CourseRules.NameKey(name)
        .Select(c => char.IsPunctuation(c) ? ' ' : c).ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Fold(string name) => new string(Name(name).Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Replace('đ', 'd');

    private static bool Candidate(PlanCourse p, GpaCourseResult grade)
    {
        if (grade.CourseId == p.CourseId || (!string.IsNullOrWhiteSpace(p.Code) &&
            CourseRules.NormalizeCode(p.Code) == CourseRules.NormalizeCode(grade.CourseCode ?? ""))) return true;
        var a = Fold(p.Name).Split(' ').ToHashSet();
        var b = Fold(grade.CourseName).Split(' ').ToHashSet();
        var common = a.Intersect(b).Count();
        return a.SetEquals(b) || (common >= 3 && 4 * common >= 3 * Math.Max(a.Count, b.Count) && (a.IsSubsetOf(b) || b.IsSubsetOf(a) || common >= 4));
    }

    private static Dictionary<int, MatchResult> Index(IEnumerable<PlanCourse> plan,
        IReadOnlyList<GpaCourseResult> grades, IReadOnlyList<ApprovedLink> links)
    {
        var catalog = plan.DistinctBy(p => p.CourseId).ToList();
        var result = new Dictionary<int, MatchResult>();
        var used = new HashSet<long>();
        void Match(string kind, Func<PlanCourse, string?> courseKey, Func<GpaCourseResult, string?> gradeKey)
        {
            var lookup = grades.ToLookup(gradeKey);
            foreach (var group in catalog.GroupBy(courseKey))
            {
                if (string.IsNullOrWhiteSpace(group.Key) || group.Count() != 1) continue;
                var course = group.Single();
                var candidates = lookup[group.Key].ToList();
                if (candidates.Count != 1 || result.ContainsKey(course.CourseId)) continue;
                var grade = candidates[0];
                if (kind != "EXACT_ID" && catalog.Any(p => p.CourseId == grade.CourseId)) continue;
                if (kind == "EXACT_NAME" && !string.IsNullOrWhiteSpace(grade.CourseCode) &&
                    catalog.Any(p => CourseRules.NormalizeCode(p.Code ?? "") == CourseRules.NormalizeCode(grade.CourseCode))) continue;
                if (used.Contains(grade.StudentCourseId) || course.Credits is not > 0 || grade.Credits != course.Credits) continue;
                result.Add(course.CourseId, new(grade, kind, course.Credits.Value));
                used.Add(grade.StudentCourseId);
            }
        }
        Match("EXACT_ID", p => p.CourseId.ToString(), g => g.CourseId?.ToString());
        Match("EXACT_CODE", p => CourseRules.NormalizeCode(p.Code ?? ""), g => CourseRules.NormalizeCode(g.CourseCode ?? ""));
        foreach (var link in links)
        {
            var course = catalog.Find(p => p.CourseId == link.TargetCourseId);
            var matches = grades.Where(g => g.CourseId == link.SourceCourseId).ToList();
            if (course == null || matches.Count != 1 || link.RecognitionCredits <= 0 ||
                link.RecognitionCredits != course.Credits || result.ContainsKey(course.CourseId) ||
                !used.Add(matches[0].StudentCourseId)) continue;
            result.Add(course.CourseId, new(matches[0], "VERIFIED_EQUIVALENT", link.RecognitionCredits));
        }
        Match("EXACT_NAME", p => Name(p.Name), g => Name(g.CourseName));
        return result;
    }

    private static GpaCourseResult? Find(Dictionary<int, MatchResult> index, PlanCourse course)
        => index.GetValueOrDefault(course.CourseId)?.Grade;
}
