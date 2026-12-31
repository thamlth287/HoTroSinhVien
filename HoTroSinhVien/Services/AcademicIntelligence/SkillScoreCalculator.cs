using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public static class SkillScoreCalculator
{
    public static decimal Normalize(decimal grade4) => grade4 / 4m;

    public static bool Eligible(GpaCourseResult row)
    {
        var name = CourseRules.NameKey(row.CourseName);
        return row.IsOfficial && row.IncludeInGpa && row.Credits > 0 && row.Grade4 is >= 0 and <= 4 &&
            row.Status is GpaCalculator.Statuses.Passed or GpaCalculator.Statuses.Failed or GpaCalculator.Statuses.Debt &&
            !GradeRules.LooksNonGpa(name) && !name.Contains("triết học") && !name.Contains("kinh tế chính trị")
            && !name.StartsWith("gdtc") && !name.StartsWith("gdqp");
    }

    public static SkillProfile Calculate(decimal? gpa, IEnumerable<GpaCourseResult> transcript,
        IReadOnlyList<Skill> skills, IReadOnlyDictionary<int, List<SkillWeight>> matrix,
        IReadOnlyDictionary<int, Semester> semesters, decimal threshold, bool includeProposals = false,
        StudyCoverage? coverage = null)
    {
        // GpaService has already selected the latest attempt using CourseAttemptRules.
        var rows = transcript.Where(Eligible).DistinctBy(c => c.StudentCourseId).ToList();
        var evidence = skills.Where(s => s.IsActive).ToDictionary(s => s.SkillId,
            _ => new List<(Semester Term, SkillEvidence Item)>());
        var unmapped = new List<UnmappedCourse>();
        int credits = 0, specialized = 0;
        foreach (var c in rows)
        {
            var count = c.Credits!.Value;
            if (c.CourseId is not int id || !matrix.TryGetValue(id, out var weights) ||
                !CourseSkillMappingService.Valid(weights) ||
                weights.Any(w => !evidence.ContainsKey(w.SkillId) || !includeProposals && !w.IsVerified))
            {
                unmapped.Add(new(c.CourseId, c.CourseCode, c.CourseName, count));
                continue;
            }
            credits += count;
            if (weights.Any(w => skills.Any(s => s.SkillId == w.SkillId && s.SkillCode is not ("LANGUAGE" or "MATHEMATICS"))))
                specialized += count;
            var semester = semesters[c.SemesterId];
            foreach (var w in weights)
            {
                var volume = count * w.Weight;
                evidence[w.SkillId].Add((semester, new(id, c.CourseCode, c.CourseName, semester.Name,
                    count, c.Grade4!.Value, w.Weight, volume, Normalize(c.Grade4.Value) * volume * 100,
                    w.Source, w.IsVerified)));
            }
        }

        var results = new List<SkillResult>();
        foreach (var skill in skills.Where(s => s.IsActive).OrderBy(s => s.DisplayOrder))
        {
            var data = evidence[skill.SkillId].OrderBy(x => x.Term.StartDate).ThenBy(x => x.Term.SemesterId).ToList();
            var items = data.Select(x => x.Item).ToList();
            var volume = items.Sum(x => x.WeightedCredits);
            decimal? score = volume > 0 ? items.Sum(x => x.Contribution) / volume : null;
            var terms = data.GroupBy(x => x.Term.SemesterId).Select(group =>
            {
                var list = group.Select(x => x.Item).ToList();
                return new TermScore(list[0].Semester, list.Sum(x => x.Contribution) / list.Sum(x => x.WeightedCredits), list);
            }).ToList();
            var status = items.Count switch { 0 => "NO_DATA", 1 => "LIMITED", _ => "SUFFICIENT" };
            results.Add(new(skill.SkillId, skill.SkillCode, skill.SkillName, score, score / 25,
                items.Count, items.Sum(x => x.Credits), volume, status,
                items.Count == 0 ? null : items.All(x => x.IsVerified), Trend(skill.SkillId, terms, threshold), items));
        }
        // The historical fallback also supports offline affinity backtests without a curriculum.
        var hasPlan = coverage?.HasProgram == true;
        var cold = coverage == null ? specialized < 15 : !coverage.Ready;
        var ranked = results.Where(s => s.Status == "SUFFICIENT")
            .OrderByDescending(s => s.Score100).ThenByDescending(s => s.WeightedCredits)
            .Select(s => new SkillRanking(s.SkillId, s.SkillName, s.Score100!.Value, s.CourseCount, s.Trend.Direction)).ToList();
        var warnings = new List<string>();
        if (cold && coverage == null)
            warnings.Add("Độ tin cậy thấp. Chưa đủ 15 tín chỉ chuyên ngành có trọng số để đánh giá.");
        if (coverage != null && !hasPlan)
            warnings.Add("Chọn chương trình trong mục Tiến độ để tính mốc 30% toàn ngành.");
        if (cold && hasPlan) warnings.Add("Nhận xét sơ bộ. Đánh giá tổng quan khi có điểm 30% số môn hoặc 30% tín chỉ toàn ngành.");
        if (hasPlan && coverage!.EstimatedCourseCount)
            warnings.Add("Số môn tự chọn ước tính theo số môn ít nhất đủ tín chỉ của từng nhóm.");
        if (includeProposals) warnings.Add("Kết quả tham khảo có sử dụng trọng số chưa được xác minh.");
        if (unmapped.Count > 0) warnings.Add($"Còn {unmapped.Count} môn chưa có ma trận phù hợp.");
        var mapped = rows.Count - unmapped.Count;
        return new(gpa, mapped, credits, specialized, mapped, unmapped.Count,
            rows.Count == 0 ? null : 100m * mapped / rows.Count, cold, results, ranked.Take(3).ToList(),
            cold ? [] : ranked.Skip(3).OrderBy(s => s.Score100).Take(2).ToList(),
            unmapped, warnings, new(cold, !cold ? 0 : hasPlan ? Math.Max(0, (int)Math.Ceiling(coverage!.TotalCredits * .30m) - coverage.GradedCredits)
                : coverage == null ? Math.Max(0, 15-specialized) : 0)) { Coverage = coverage };
    }

    public static SkillTrend Trend(int skillId, List<TermScore> terms, decimal threshold)
    {
        if (terms.Count < 2) return new(skillId, "INSUFFICIENT_DATA", null, terms);
        var change = terms[^1].Score100 - terms[^2].Score100;
        var direction = Math.Abs(change) <= threshold ? "STABLE" : change > 0 ? "IMPROVING" : "DECLINING";
        return new(skillId, direction, change, terms);
    }
}
