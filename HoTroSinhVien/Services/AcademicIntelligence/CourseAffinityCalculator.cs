using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.AcademicIntelligence;

public record AffinityPolicy(decimal MinimumCoverage = .70m, decimal Offset = .2m,
    int MinimumCourses = 2, int MinimumCredits = 2, decimal GradeFloor = 2m);

public static class CourseAffinityCalculator
{
    public static decimal? Cosine(IEnumerable<(decimal Score, decimal Weight)> dimensions)
    {
        decimal dot = 0, student = 0, course = 0;
        foreach (var (score, weight) in dimensions)
        {
            dot += score * weight;
            student += score * score;
            course += weight * weight;
        }
        if (student == 0 || course == 0) return null;
        return Math.Clamp(dot / (decimal)Math.Sqrt((double)(student * course)), 0m, 1m);
    }

    public static List<SkillDimension> Vector(SkillProfile profile) => profile.Skills.Select(s =>
        new SkillDimension(s.SkillId, s.SkillCode, s.SkillName, s.Score100 / 100m, s.CourseCount,
            s.Credits, s.Status, s.Trend.Direction, s.IsVerified)).ToList();

    public static CourseAffinity Evaluate(CourseTarget target, SkillProfile profile,
        IReadOnlyList<SkillWeight>? matrix, IReadOnlyList<GradeConversion> scale,
        bool preview, AffinityPolicy policy)
    {
        var vector = Vector(profile);
        var known = vector.Where(s => s.HasData && (preview || s.IsVerified == true)).ToList();
        var warnings = new List<string>();
        var valid = matrix != null && CourseSkillMappingService.Valid(matrix) &&
            matrix.All(w => (preview || w.IsVerified) && vector.Any(s => s.SkillId == w.SkillId)) &&
            matrix.Select(w => w.IsVerified).Distinct().Count() == 1;
        var weights = valid ? matrix!.ToDictionary(w => w.SkillId) : [];
        var matched = known.Where(s => weights.ContainsKey(s.SkillId)).Select(s => s.SkillId).ToHashSet();
        decimal? coverage = valid ? matched.Sum(id => weights[id].Weight) : null;
        decimal Weight(SkillDimension s) => weights.GetValueOrDefault(s.SkillId)?.Weight ?? 0m;
        var affinity = Cosine(known.Select(s => (s.Score!.Value, Weight(s))));
        decimal? fit = coverage > 0 ? known.Sum(s => s.Score!.Value * Weight(s)) / coverage : null;
        decimal? expected = fit.HasValue && coverage >= policy.MinimumCoverage
            ? Math.Clamp(4m * fit.Value, 0m, 4m) : null;
        var letter = expected.HasValue ? scale.OrderBy(g => Math.Abs(g.GradePoint - expected.Value))
            .ThenBy(g => g.GradePoint).FirstOrDefault()?.LetterGrade : null;
        decimal? cost = expected.HasValue && affinity.HasValue ? 1m / (policy.Offset + affinity.Value) : null;
        var evidence = profile.Skills.Where(s => matched.Contains(s.SkillId)).SelectMany(s => s.Evidence)
            .DistinctBy(e => e.CourseId).Select(e => new CourseEvidence(e.CourseId, e.Code, e.Name,
                e.Semester, e.Credits, e.Grade4)).ToList();
        bool? verified = valid ? weights.Values.All(w => w.IsVerified) &&
            known.All(s => s.IsVerified == true) : null;
        var confidence = !valid ? "NO_MAPPING" : coverage == 0 ? "NO_DATA" :
            expected == null || affinity == null ? "INSUFFICIENT_DATA" :
            profile.IsColdStart || evidence.Count < policy.MinimumCourses ||
            evidence.Sum(e => e.Credits) < policy.MinimumCredits ? "LIMITED" : "SUFFICIENT";
        if (!valid) warnings.Add("Chưa có ma trận hợp lệ trong chế độ đã chọn.");
        if (coverage == 0) warnings.Add("Chưa có điểm cho các kỹ năng yêu cầu.");
        else if (coverage < policy.MinimumCoverage) warnings.Add($"Độ bao phủ dưới {policy.MinimumCoverage:P0}. Chưa thể ước lượng điểm.");
        else if (coverage < 1) warnings.Add("Chỉ tính trên các kỹ năng có dữ liệu.");
        if (valid && coverage > 0 && affinity == null) warnings.Add("Vector năng lực bằng 0 nên không tính được độ tương thích.");
        if (profile.IsColdStart) warnings.Add("Chưa đủ dữ liệu tiến độ để nhận xét chắc chắn.");
        if (confidence == "LIMITED") warnings.Add("Dẫn chứng còn hạn chế. Chỉ dùng để tham khảo.");
        if (verified == false) warnings.Add("Có sử dụng trọng số đề xuất chưa được xác minh.");
        var contributions = vector.Where(s => weights.ContainsKey(s.SkillId)).Select(s =>
            new Contribution(s, Weight(s), expected.HasValue && matched.Contains(s.SkillId)
                ? 4m * s.Score * Weight(s) / coverage : null, weights[s.SkillId].Source,
                weights[s.SkillId].IsVerified)).ToList();
        var options = scale.Where(g => g.IsPassed && g.GradePoint >= policy.GradeFloor)
            .OrderByDescending(g => g.GradePoint).Select(g =>
            {
                decimal? gap = expected.HasValue ? Math.Max(0, g.GradePoint - expected.Value) : null;
                return new GradeEffort(g.LetterGrade, g.GradePoint, g.MinScore, gap, gap * cost);
            }).ToList();
        return new(target, affinity, fit, coverage, expected, letter, cost, confidence, profile.IsColdStart,
            verified, contributions, evidence, options, warnings);
    }
}
