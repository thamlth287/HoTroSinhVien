using System.Diagnostics;
using System.Globalization;
using Google.OrTools.Sat;

namespace HoTroSinhVien.Services.GradeOptimization;

public sealed class GradeOptimizationSolver : IGradeOptimizationSolver
{
    // GradeConversions fits in two decimal places. Round only the lower bound UP.
    private static long GradeUnits(decimal grade)
    {
        if (grade * 100 != decimal.Truncate(grade * 100)) throw new ArgumentException("Sai độ chính xác điểm.");
        return checked((long)(grade * 100));
    }

    public Solution Solve(Problem p, CostRow[] costs, int milliseconds, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (milliseconds <= 0) return new("UNKNOWN", null);
        var watch = Stopwatch.StartNew();
        var model = new CpModel();
        var search = p.Retakes;
        int mandatory = p.Courses.Length, n = mandatory + (search?.Candidates.Length ?? 0), m = p.Levels.Length;
        var picks = new List<BoolVar>();
        var x = new BoolVar[n,m];
        var variables = new List<BoolVar>();
        var points = new List<long>();
        var objective = new List<long>();
        var benefits = new List<long>();
        const decimal scale = 10_000_000_000m;
        var secondary = new List<long>();
        // One missing-data rank outweighs every possible limited / proposed rank.
        long rankBound = 2L * n * m + 1;
        for (int i = 0; i < n; i++)
        {
            var row = new List<BoolVar>();
            var candidate = i < mandatory ? null : search!.Candidates[i-mandatory];
            var course = candidate?.Subject ?? p.Courses[i];
            for (int g = 0; g < m; g++)
            {
                var v = x[i,g] = model.NewBoolVar($"x_{i}_{g}");
                if (candidate == null && p.WhatIfLocks is { } locks && locks[i] == g) model.Add(v == 1);
                if (p.OriginalPlan is { } initial && p.WhatIfLocks is { } fixedGrades)
                {
                    var preferred = fixedGrades[i] >= 0 ? fixedGrades[i] : p.Improve == null ? initial[i] : p.Baseline[i];
                    model.AddHint(v, preferred == g);
                }
                row.Add(v);
                variables.Add(v);
                var grade = p.Levels[g].Grade;
                if (grade.GradePoint < course.Floor || candidate != null &&
                    (grade.GradePoint <= candidate.Old || grade.GradePoint > candidate.Cap)) model.Add(v == 0);
                var benefit = p.Improve?.Benefits[i] ?? 0;
                if (benefit > 0 && (g < p.Baseline[i] || g > p.Baseline[i] + 1)) model.Add(v == 0);
                benefits.Add(benefit > 0 && g == p.Baseline[i] + 1 ? benefit : 0L);
                points.Add(checked(GradeUnits(grade.GradePoint - (candidate?.Old ?? 0)) * course.Credits));
                objective.Add(checked((long)decimal.Round(costs[i].Values[g] * scale, 0,
                    MidpointRounding.AwayFromZero)));
                long penalty = costs[i].PersonalWeight == 0 ? rankBound :
                    costs[i].PersonalWeight < 1 ? 2 : course.Affinity?.IsVerified == true ? 0 : 1;
                secondary.Add(p.Mode == DistributionMode.FREE_DISTRIBUTION
                    ? g * (penalty * (n * m + 1L) + 1) : g * penalty);
            }
            if (candidate == null) model.AddExactlyOne(row);
            else
            {
                var pick = model.NewBoolVar($"retake_{i}");
                model.Add(LinearExpr.Sum(row) == pick);
                picks.Add(pick);
                if (search!.Preview != null)
                {
                    int selected = search.Preview[i-mandatory];
                    if (selected < 0) model.Add(pick == 0);
                    else model.Add(row[selected] == 1);
                }
            }
        }
        if (p.Mode == DistributionMode.FIXED_DISTRIBUTION)
        {
            for (int g = 0; g < m; g++)
                model.Add(LinearExpr.WeightedSum(Enumerable.Range(0,n).Select(i => x[i,g]),
                    p.Courses.Select(c => (long)c.Credits)) == p.Levels[g].Credits);
        }
        if (p.OriginalPlan is { } original)
        {
            // One changed subject outweighs all reliability penalties, only after fixing BR-03.
            long changePenalty = checked(secondary.Sum() + 1);
            for (int k = 0; k < secondary.Count; k++)
                if (p.WhatIfLocks![k/m] < 0 && k%m != original[k/m]) secondary[k] += changePenalty;
        }
        var required = checked((long)decimal.Ceiling((p.Target * p.Total - p.Points) * 100m));
        model.Add(LinearExpr.WeightedSum(variables, points) >= required);
        if (objective.Sum() > long.MaxValue / 4) return new("MODEL_INVALID", null);
        var primary = LinearExpr.WeightedSum(variables, objective);
        var gain = LinearExpr.WeightedSum(variables, benefits);
        var phases = new List<LinearExpr>();
        if (search != null)
        {
            var count = LinearExpr.Sum(picks);
            var credits = LinearExpr.WeightedSum(picks,search.Candidates.Select(c=>(long)c.Subject.Credits));
            model.Add(count <= search.MaxCourses);
            model.Add(credits <= search.MaxCredits);
            if (search.PressureLimit is decimal ceiling)
                model.Add(LinearExpr.WeightedSum(variables.Take(mandatory*m),points.Take(mandatory*m))
                    <= (long)decimal.Floor(ceiling*100));
            if (search.Preview == null && search.Strategy != "MIN_TOTAL_EFFORT")
            {
                // A unit of the first objective outweighs the entire second objective.
                phases.Add(search.Strategy == "MIN_COURSES"
                    ? count * (search.MaxCredits+1L) + credits : credits * (search.MaxCourses+1L) + count);
            }
            if (search.HasCosts) phases.Add(primary);
            phases.Add(LinearExpr.WeightedSum(variables,Enumerable.Range(0,n*m)
                .Select(k=>(long)(k%m+1))));
        }
        if (p.Improve is { } improvement)
        {
            // Include all candidates within the maximum rounding error, then enforce the decimal budget.
            model.Add(primary <= checked((long)decimal.Floor(improvement.Budget * scale + n / 2m)));
            model.Maximize(gain);
        }
        else model.Minimize(phases.FirstOrDefault() ?? primary);
        var build = watch.Elapsed.TotalMilliseconds;

        long phaseValue=0;
        LinearExpr? activePhase=null;
        (CpSolverStatus Status, int[]? Assignment) Run()
        {
            token.ThrowIfCancellationRequested();
            var budget = milliseconds - watch.Elapsed.TotalMilliseconds;
            if (budget <= 0) return (CpSolverStatus.Unknown, null);
            var seconds = (budget / 1000).ToString("F6", CultureInfo.InvariantCulture);
            var solver = new CpSolver { StringParameters =
                $"max_time_in_seconds:{seconds} num_search_workers:1 random_seed:1" };
            using var registration = token.Register(solver.StopSearch);
            var status = solver.Solve(model);
            token.ThrowIfCancellationRequested();
            if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible)) return (status, null);
            if (activePhase!=null) phaseValue=solver.Value(activePhase);
            return (status, Enumerable.Range(0,n).Select(i =>
                Enumerable.Range(0,m).SingleOrDefault(g => solver.Value(x[i,g]) == 1,-1)).ToArray());
        }

        if (search != null)
        {
            int[]? kept = null;
            var outcome = CpSolverStatus.Unknown;
            foreach (var phase in phases)
            {
                activePhase=phase;
                model.Minimize(phase);
                var attempt = Run();
                outcome = attempt.Status;
                if (attempt.Assignment == null)
                {
                    if (kept != null && outcome == CpSolverStatus.Unknown) outcome = CpSolverStatus.Feasible;
                    break;
                }
                kept = attempt.Assignment;
                if (outcome != CpSolverStatus.Optimal || ReferenceEquals(phase,phases[^1])) break;
                model.Add(phase == phaseValue);
                model.ClearHints();
                for (int i=0;i<n;i++)
                    for(int g=0;g<m;g++) model.AddHint(x[i,g],kept[i]==g);
            }
            return new(outcome==CpSolverStatus.ModelInvalid?"MODEL_INVALID":outcome.ToString().ToUpperInvariant(),
                kept,build,watch.Elapsed.TotalMilliseconds-build);
        }

        decimal Price(int[] a) => a.Select((g,i) => costs[i].Values[g]).Sum();
        (CpSolverStatus Status, int[]? Assignment) WithinBudget()
        {
            while (true)
            {
                var attempt = Run();
                if (p.Improve == null || attempt.Assignment is not { } a || Price(a) <= p.Improve.Budget)
                    return attempt;
                model.Add(LinearExpr.Sum(a.Select((g,i) => x[i,g])) <= n - 1);
            }
        }
        var (status, assignment) = WithinBudget();
        if (p.Improve != null && status == CpSolverStatus.Optimal && assignment != null)
        {
            model.Add(gain == assignment.Select((g,i) => benefits[i*m+g]).Sum());
            model.Minimize(primary);
            var cheapest = WithinBudget();
            if (cheapest.Assignment != null && Price(cheapest.Assignment) <= Price(assignment))
                assignment = cheapest.Assignment;
            if (cheapest.Status != CpSolverStatus.Optimal) status = CpSolverStatus.Feasible;
        }
        if (status == CpSolverStatus.Optimal && assignment != null && m > 1 && secondary.Any(v => v > 0))
        {
            long best = assignment.Select((g,i) => objective[i*m+g]).Sum();
            model.Add(primary == best);
            model.Minimize(LinearExpr.WeightedSum(variables, secondary));
            if (p.OriginalPlan != null)
            {
                model.ClearHints();
                for (int i=0; i<n; i++)
                    for (int g=0; g<m; g++) model.AddHint(x[i,g],assignment[i]==g);
            }
            // FR-10 đã có nghiệm tối ưu. Giới hạn thời gian chọn giữa các nghiệm đồng chi phí.
            if (p.Mode == DistributionMode.FREE_DISTRIBUTION && p.OriginalPlan == null)
                milliseconds = Math.Min(milliseconds, (int)watch.ElapsedMilliseconds + 100);
            var tie = WithinBudget();
            if (tie.Assignment != null && Price(tie.Assignment) <= Price(assignment)) assignment = tie.Assignment;
        }
        return new(status == CpSolverStatus.ModelInvalid ? "MODEL_INVALID" : status.ToString().ToUpperInvariant(),
            assignment, build, watch.Elapsed.TotalMilliseconds - build);
    }
}
