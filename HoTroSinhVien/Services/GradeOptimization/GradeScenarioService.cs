using System.Diagnostics;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.GradeOptimization;

public record ScenarioPolicy(decimal DefaultMargin = .05m, decimal AlternateMargin = .10m,
    decimal WeaknessBudgetPercent = .15m, int EndpointLimitMs = 1750);

public class GradeScenarioService(OptimizationInputBuilder builder, IGradeOptimizationSolver solver,
    IConfiguration config, ILogger<GradeScenarioService> logger)
{
    private readonly ScenarioPolicy policy = config.GetSection("GradeScenarios").Get<ScenarioPolicy>() ?? new();
    public object Options() => new { policy.DefaultMargin, policy.AlternateMargin,
        GradeFloor = config.GetValue("AcademicIntelligence:Affinity:GradeFloor", 2m) };

    public async Task<ScenarioResponse> CreateAsync(string student, ScenarioRequest request, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var margin = request.SafetyMargin ?? policy.DefaultMargin;
        if (policy.EndpointLimitMs is < 100 or > 10000 || policy.WeaknessBudgetPercent is < 0 or > 1 ||
            margin is <= 0 or > 1 || margin != policy.DefaultMargin && margin != policy.AlternateMargin ||
            request.Courses.Any(c => c == null))
            throw new BusinessRuleException("Kiểm tra biên dự phòng và danh sách môn.");
        var scope = new OptimizationRequest(request.TargetGpa, request.TotalCredits, request.Courses.Select(c =>
            new Selection(c.CourseId, c.SimulationCourseId, "", c.Replacement, c.MinimumGrade)).ToArray(),
            [], request.Mode, request.Track, request.MinimumGrade, request.Draft, request.RowVersion);
        var warnings = new List<string>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(policy.EndpointLimitMs);
        Problem problem;
        try
        {
            problem = await builder.BuildAsync(student, scope, warnings, deadline.Token, DistributionMode.FREE_DISTRIBUTION);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new BusinessRuleException("Hết thời gian chuẩn bị dữ liệu. Hãy thử lại.");
        }
        var weights = config.GetSection("GradeOptimization").Get<OptimizationPolicy>() ?? new();
        if (weights.MinimumSamples < 1 || weights.LimitedWeight is < 0 or > 1 || weights.ColdWeight is < 0 or > 1)
            throw new InvalidOperationException("Cấu hình chi phí không hợp lệ.");
        var costs = OptimizationCostCalculator.Build(problem, weights);
        return await CalculateAsync(problem, costs, margin, policy, solver, token, clock, warnings, logger);
    }

    public static async Task<ScenarioResponse> CalculateAsync(Problem p, CostRow[]? costs, decimal margin,
        ScenarioPolicy policy, IGradeOptimizationSolver solver, CancellationToken token,
        Stopwatch? clock = null, List<string>? warnings = null, ILogger? log = null)
    {
        token.ThrowIfCancellationRequested();
        clock ??= Stopwatch.StartNew();
        warnings ??= [];
        var preparation = clock.Elapsed.TotalMilliseconds;
        var maxGrade = p.Levels.Max(l => l.Grade.GradePoint);
        var maximumPoints = p.Points + p.Courses.Sum(c => c.Credits * maxGrade);
        var maxGpa = maximumPoints / p.Total;
        var remaining = p.Total - p.Known;
        int TimeLeft() => Math.Max(0, policy.EndpointLimitMs - (int)clock.ElapsedMilliseconds);
        var firstBudget = TimeLeft() * 55 / 100;

        // All EF queries have finished. Only immutable inputs are shared by the three models.
        Task<Solution> Solve(Problem problem, int limit) => Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            if (maximumPoints < problem.Target * p.Total || p.Courses.Any(c => c.Floor > maxGrade))
                return new Solution("INFEASIBLE", null);
            if (costs == null) return new Solution("INSUFFICIENT_DATA", null);
            var budget = Math.Min(TimeLeft(), limit);
            if (budget <= 0) return new Solution("UNKNOWN", null);
            try { return solver.Solve(problem, costs, budget, token); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log?.LogError(ex, "Lỗi giải kịch bản GPA");
                return new Solution("UNAVAILABLE", null);
            }
        }, token);

        var safeProblem = p with { Target = p.Target + margin };
        var minimumTask = Solve(p, firstBudget);
        var safeTask = Solve(safeProblem, firstBudget);
        var min = await minimumTask;
        Evaluation? reference = null;
        var minimum = Present(p, min, "MIN_EFFORT", "Tối ưu sức lực", "Giảm tổng nỗ lực để đạt GPA yêu cầu.");
        var priority = WeaknessPriorityCalculator.Benefits(p, p.Priorities);
        var improveProblem = p;
        Task<Solution> improveTask;
        if (reference?.Cost is not decimal price || min.Assignment == null)
            improveTask = Task.FromResult(new Solution(costs == null ? "INSUFFICIENT_DATA" : "NO_BASELINE", null));
        else
        {
            improveProblem = p with { Baseline = min.Assignment,
                Improve = new Improvement(priority, price * (1 + policy.WeaknessBudgetPercent)) };
            var reason = p.Priorities.Length == 0 ? "INSUFFICIENT_DATA" :
                !priority.Where((b,i) => b > 0 && min.Assignment[i] < p.Levels.Length - 1).Any()
                    ? "NO_ELIGIBLE_COURSES" : price == 0 ? "NO_BUDGET" : null;
            improveTask = reason == null ? Solve(improveProblem, TimeLeft()) : Task.FromResult(new Solution(reason, null));
        }
        var safe = Present(safeProblem, await safeTask, "SAFE", "An toàn", "Đạt GPA mục tiêu cộng biên dự phòng.");
        var improve = Present(improveProblem, await improveTask, "IMPROVE_WEAKNESS", "Cải thiện điểm yếu",
            "Ưu tiên nâng một bậc ở môn liên quan đến kỹ năng cần cải thiện.");
        token.ThrowIfCancellationRequested();
        return new(p.Target, p.Known, remaining, p.Total, maxGpa, Math.Max(0,maxGpa - p.Target),
            p.Levels[0].Grade.GradePoint, [minimum,safe,improve], preparation, clock.Elapsed.TotalMilliseconds, warnings);

        GradeScenario Present(Problem model, Solution solution, string kind, string title, string description)
        {
            var timer = Stopwatch.StartNew();
            var notes = new List<string>();
            bool weakness = kind == "IMPROVE_WEAKNESS";
            var status = solution.Status;
            var assignment = solution.Assignment;
            Evaluation? evaluation = null;
            if (status is "OPTIMAL" or "FEASIBLE")
            {
                evaluation = OptimizationResultValidator.Validate(model, assignment, costs);
                if (evaluation == null) status = "MODEL_INVALID";
            }
            if (kind == "MIN_EFFORT") reference = evaluation;
            if (weakness && model.Improve != null)
            {
                notes.Add($"Ngân sách thử nghiệm tăng tối đa {policy.WeaknessBudgetPercent:P0}. Tạm dùng môn bắt buộc làm môn cốt lõi.");
                if (min.Status != "OPTIMAL") notes.Add("Ngân sách dựa trên nghiệm khả thi chưa chứng minh tối ưu.");
            }
            bool Raised(int i) => model.Improve != null && model.Improve.Benefits[i] > 0 &&
                assignment![i] > model.Baseline[i];
            int raised = evaluation == null ? 0 : Enumerable.Range(0,p.Courses.Length).Count(Raised);
            if (weakness && evaluation != null && raised == 0)
            {
                status = status == "OPTIMAL" ? "NO_IMPROVEMENT" : "UNKNOWN";
                evaluation = null;
            }
            var note = status switch
            {
                "OPTIMAL" => null,
                "FEASIBLE" => "Nghiệm khả thi, chưa chứng minh tối ưu.",
                "INFEASIBLE" => $"Không đạt mục tiêu hoặc điểm sàn. GPA tối đa {maxGpa:F6}, dự phòng tối đa {Math.Max(0,maxGpa-p.Target):F6}.",
                "NO_BASELINE" => "Chưa có kế hoạch tối ưu sức lực hợp lệ làm cơ sở.",
                "INSUFFICIENT_DATA" => costs == null ? "Chưa đủ dữ liệu cá nhân hóa từ nguồn đã chọn. Có thể dùng tab Tự chọn phương án." :
                    "Hồ sơ chưa có kỹ năng cần cải thiện đủ dẫn chứng.",
                "NO_ELIGIBLE_COURSES" => "Không có môn ưu tiên còn có thể nâng điểm.",
                "NO_BUDGET" => "Nỗ lực cơ sở bằng 0. Không có ngân sách tăng thêm, giữ kế hoạch cơ sở.",
                "NO_IMPROVEMENT" => "Không thể nâng môn ưu tiên trong ngân sách. Giữ kế hoạch cơ sở.",
                "UNKNOWN" => "Hết thời gian hoặc chưa tìm được nghiệm phù hợp.",
                _ => "Không thể xác nhận kết quả của bộ giải."
            };
            if (note != null) notes.Add(note);
            var rows = new List<SuggestedCourse>();
            var distribution = new List<ScenarioDistribution>();
            if (evaluation != null)
            {
                for (int i = 0; i < p.Courses.Length; i++)
                {
                    int g = assignment![i];
                    var row = GradeOptimizationService.Describe(model,i,g,costs![i],true);
                    if (Raised(i)) row = row with { Improved = true, StrategyTag = "Nâng mục tiêu",
                        Explanation = $"Nâng từ {p.Levels[model.Baseline[i]].Grade.LetterGrade} lên {row.SuggestedLetterGrade} để rèn kỹ năng ưu tiên." };
                    else if (min.Assignment != null && minimumResultChanged(i,g))
                        row = row with { Explanation = weakness ? "Điều chỉnh để dành nỗ lực cho môn ưu tiên." :
                            "Điều chỉnh để đáp ứng biên dự phòng GPA." };
                    rows.Add(row);
                }
                for (int g = p.Levels.Length - 1; g >= 0; g--)
                    distribution.Add(new(p.Levels[g].Grade.LetterGrade, evaluation.Credits[g], assignment!.Count(a => a == g)));
            }
            bool minimumResultChanged(int i,int g) => kind != "MIN_EFFORT" && reference != null && min.Assignment![i] != g;
            var diff = evaluation?.Cost - reference?.Cost;
            return new(kind,title,description,status,status=="OPTIMAL",evaluation!=null,rows.Any(r=>r.IsPersonalized),
                p.Target,model.Target,evaluation?.Gpa,evaluation?.Gpa-p.Target,model.Target-p.Target,evaluation?.Cost,
                diff,reference?.Cost > 0 ? diff * 100 / reference.Cost : null,rows.Count(r=>r.IsPersonalized),
                rows.Count(r=>r.UsedFallback),raised,weakness ? p.Priorities : [],distribution.ToArray(),rows.ToArray(),
                notes,solution.ModelMs+solution.SolveMs,timer.Elapsed.TotalMilliseconds,model.Improve?.Budget);
        }
    }
}
