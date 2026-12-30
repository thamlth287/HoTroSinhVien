using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Progress;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public static class StudyCoverageCalculator
{
    public static StudyCoverage Calculate(ProgressResponse plan)
    {
        var seen = new HashSet<long>();
        var graded = new List<ProgressCourseItem>();
        bool Include(ProgressCourseItem c)
        {
            if (c.StudentCourseId is not long id || c.Status is not ("PASSED" or "FAILED") ||
                (c.Grade4 == null && string.IsNullOrWhiteSpace(c.LetterGrade)) || !seen.Add(id)) return false;
            graded.Add(c);
            return true;
        }

        var required = plan.Semesters.SelectMany(s => s.Required).ToList();
        var results = required.Where(Include).ToList();
        int count = results.Count, total = required.Count, credits = results.Sum(c => c.Credits ?? 0);
        bool estimated = false;
        foreach (var group in plan.Semesters.SelectMany(s => s.Groups).DistinctBy(g => g.GroupId))
        {
            if (group.CreditsRequired <= 0) continue;
            // The curriculum specifies credits, not a fixed number of electives.
            // Use the fewest options covering the quota and label that estimate.
            estimated = true;
            int slots = 0, capacity = 0;
            foreach (var option in group.Options.OrderByDescending(c => c.Credits))
            {
                if (capacity >= group.CreditsRequired) break;
                capacity += option.Credits ?? 0;
                slots++;
            }
            total += Math.Max(1, slots);
            var taken = group.Options.Where(Include).ToList();
            count += Math.Min(taken.Count, slots);
            credits += Math.Min(group.CreditsRequired, taken.Sum(c => c.Credits ?? 0));
        }

        var scored = graded.Where(c => c.Grade4 is >= 0 and <= 4 && c.CountsTowardGpa)
            .OrderBy(c => c.Grade4).ToList();
        var overview = graded.Count == 0 ? "Chưa có môn khớp chương trình và có kết quả." :
            $"Đã đạt {graded.Count(c => c.Status == "PASSED")}/{graded.Count} môn có kết quả trong chương trình.";
        if (scored.Count > 0)
        {
            var best = scored[^1];
            var low = scored[0];
            overview += $" Điểm cao nhất: {best.Name} ({best.Grade4:0.##}/4).";
            if (low.Grade4 < best.Grade4 || low.Grade4 < 2m)
                overview += $" Ưu tiên ôn {low.Name} ({low.Grade4:0.##}/4), làm lại các bài còn sai trước khi học môn liên quan.";
            else overview += " Hãy duy trì mức điểm hiện tại và thử bài tập nâng cao.";
        }
        return new(count, total, credits, plan.Totals?.RequiredCredits ?? 0, estimated, overview);
    }
}
