using System.Diagnostics;
using HoTroSinhVien.Dtos.GradeOptimization;

namespace HoTroSinhVien.Services.GradeOptimization;

public class GradeOptimizationService(OptimizationInputBuilder builder, IGradeOptimizationSolver solver,
    IConfiguration config, ILogger<GradeOptimizationService> logger)
{
    public async Task<OptimizationResponse> OptimizeAsync(string student, OptimizationRequest request, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        var warnings = new List<string>();
        var problem = await builder.BuildAsync(student, request, warnings, token);
        var policy = config.GetSection("GradeOptimization").Get<OptimizationPolicy>() ?? new();
        if (policy.MinimumSamples < 1 || policy.TimeLimitMs is < 1 or > 10000 ||
            policy.LimitedWeight is < 0 or > 1 || policy.ColdWeight is < 0 or > 1)
            throw new InvalidOperationException("Cấu hình tối ưu không hợp lệ.");
        return Run(problem, solver, policy, warnings, token, watch, logger);
    }

    public static OptimizationResponse Run(Problem p, IGradeOptimizationSolver solver, OptimizationPolicy policy,
        List<string> warnings, CancellationToken token, Stopwatch? watch = null, ILogger? logger = null)
    {
        watch ??= Stopwatch.StartNew();
        token.ThrowIfCancellationRequested();
        var costs = OptimizationCostCalculator.Build(p, policy);
        var baseline = OptimizationResultValidator.Validate(p, p.Baseline, costs);
        var prep = watch.Elapsed.TotalMilliseconds;
        var solution = new Solution("BASIC", null);
        bool impossible = p.Levels.Any(l => l.Grade.GradePoint < p.Courses.Min(c => c.Floor)) ||
            p.Points + p.Levels.Sum(l => l.Credits * l.Grade.GradePoint) < p.Target * p.Total;
        if (impossible)
        {
            solution = new("INFEASIBLE", null);
            warnings.Add("Phương án dưới điểm sàn hoặc không đủ tổng điểm để đạt GPA mục tiêu.");
        }
        else if (costs == null)
            warnings.Add("Không đủ môn có dữ liệu tin cậy để tính chi phí. Dùng phân bổ cơ bản.");
        else
        {
            try { solution = solver.Solve(p, costs, policy.TimeLimitMs, token); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogError(e, "Không chạy được CP-SAT");
                solution = new("UNAVAILABLE", null);
            }
        }
        token.ThrowIfCancellationRequested();
        var validation = Stopwatch.StartNew();
        var candidate = solution.Status is "OPTIMAL" or "FEASIBLE"
            ? OptimizationResultValidator.Validate(p, solution.Assignment, costs) : null;
        if (candidate == null && solution.Status is "OPTIMAL" or "FEASIBLE")
        {
            solution = solution with { Status = "MODEL_INVALID" };
            warnings.Add("Kết quả không qua kiểm tra độc lập.");
        }
        if (solution.Status == "INFEASIBLE" && !impossible)
            warnings.Add("Không thể chia các môn nguyên vẹn theo đúng tín chỉ từng mức và điểm sàn.");
        if (solution.Status == "FEASIBLE") warnings.Add("Đã tìm được phương án hợp lệ, chưa chứng minh tối ưu.");
        if (solution.Status is "UNKNOWN" or "MODEL_INVALID" or "UNAVAILABLE")
            warnings.Add("Chưa tối ưu được. Chỉ sử dụng phương án cơ bản khi đã kiểm tra hợp lệ.");
        if (candidate?.Cost > baseline?.Cost)
        {
            candidate = null;
            warnings.Add("Giữ kế hoạch cơ bản vì có chi phí thấp hơn.");
        }
        var result = candidate ?? baseline;
        var chosen = candidate != null ? solution.Assignment! : p.Baseline;
        var rows = new List<SuggestedCourse>();
        if (result != null)
        {
            for (int i = 0; i < chosen.Length; i++)
                rows.Add(Describe(p, i, chosen[i], costs?[i], candidate != null));
        }
        else warnings.Add("Không có phương án đã kiểm tra hợp lệ cho phạm vi này.");
        var count = rows.Count(c => c.IsPersonalized);
        var fallback = rows.Count(c => c.UsedFallback);
        if (candidate != null && fallback > 0) warnings.Add("Tổng nỗ lực có dùng chi phí trung vị cho các môn thiếu dữ liệu.");
        return new(solution.Status, count > 0, candidate != null && solution.Status == "OPTIMAL",
            result != null, p.Target, result?.Gpa, p.Known, p.Total - p.Known, p.Total,
            result?.Cost, baseline?.Cost, baseline?.Cost > 0 ? 100m * (baseline.Cost - result?.Cost) / baseline.Cost : null,
            count, fallback, prep, solution.ModelMs, solution.SolveMs, validation.Elapsed.TotalMilliseconds, rows, warnings);
    }

    internal static SuggestedCourse Describe(Problem p, int i, int g, CostRow? cost, bool optimized)
    {
        var c = p.Courses[i];
        var a = c.Affinity;
        var grade = p.Levels[g].Grade;
        decimal? gap = a?.ExpectedGrade is decimal expected ? Math.Max(0, grade.GradePoint - expected) : null;
        var raw = OptimizationCostCalculator.Raw(a, grade);
        var tag = a?.ConfidenceLevel != "SUFFICIENT" || raw == null ? "Chưa đủ dữ liệu"
            : g == p.Levels.Length - 1 && a.SkillFitScore >= .7m && c.Credits >= 2 && raw <= 1m ? "Gánh điểm"
            : g == 0 && p.Levels.Length > 1 && (gap > .4m || a.SkillFitScore < .7m) ? "Phòng thủ" : "Ổn định";
        var explanation = !optimized ? "Giữ phân bổ cơ bản theo tín chỉ." : tag switch
        {
            "Chưa đủ dữ liệu" => "Dùng chi phí tham khảo để giữ đủ tín chỉ, chưa thể kết luận về năng lực.",
            "Gánh điểm" => $"Mức {grade.LetterGrade} cho {c.Credits} TC có độ phù hợp từ 70% và nỗ lực ước tính không quá 1.",
            "Phòng thủ" => "Chọn mức thấp hơn trong phương án để hạn chế phần điểm cần tăng.",
            _ => $"Mức {grade.LetterGrade} giúp cân bằng tổng nỗ lực và giữ đúng phân bổ tín chỉ."
        };
        return new(c.CourseId, c.SimulationCourseId, c.Code, c.Name, c.Credits, c.Semester, c.Type,
            grade.LetterGrade, grade.GradePoint, grade.MinScore, a?.ExpectedGrade, a?.AffinityScore,
            a?.SkillFitScore, a?.SkillCoverage, gap, raw, a?.ConfidenceLevel ?? "NO_MAPPING",
            cost?.Source ?? "BASIC", cost == null || cost.PersonalWeight < 1, optimized && cost?.PersonalWeight > 0,
            tag, explanation, a?.IsVerified, a?.Warnings ?? ["Chưa có ánh xạ cho môn giả lập."]);
    }
}
