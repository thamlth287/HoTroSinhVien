using System.Diagnostics;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.GradeOptimization;

public sealed class GradeWhatIfService(OptimizationInputBuilder builder, IGradeOptimizationSolver solver,
    IConfiguration config, ILogger<GradeWhatIfService> logger)
{
    public async Task<WhatIfResponse> CalculateAsync(string student, WhatIfRequest request, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        var policy = config.GetSection("GradeScenarios").Get<ScenarioPolicy>() ?? new();
        // Reserve time for the 400 ms input debounce, serialization and rendering.
        policy = policy with { EndpointLimitMs = config.GetValue("GradeWhatIf:EndpointLimitMs",1350) };
        var weights = config.GetSection("GradeOptimization").Get<OptimizationPolicy>() ?? new();
        if (weights.MinimumSamples < 1 || weights.ColdWeight is < 0 or > 1 || weights.LimitedWeight is < 0 or > 1 ||
            policy.WeaknessBudgetPercent is < 0 or > 1 || policy.EndpointLimitMs is < 100 or > 10000)
            throw new InvalidOperationException("Kiểm tra cấu hình tối ưu.");
        var scope = new OptimizationRequest(request.TargetGpa,request.TotalCredits,request.Courses,
            request.GradeDistribution ?? [],request.Mode,request.Track,request.MinimumGrade,request.Draft,request.RowVersion);
        var notes = new List<string>();
        // Scope, draft ownership, retakes, grade scale and costs are reconstructed for this JWT.
        var problem = await builder.BuildAsync(student,scope,notes,token,DistributionMode.FREE_DISTRIBUTION);
        return Run(problem,request,OptimizationCostCalculator.Build(problem,weights),solver,policy,token,watch,notes,logger);
    }

    public static WhatIfResponse Run(Problem input, WhatIfRequest request, CostRow[]? costs,
        IGradeOptimizationSolver solver, ScenarioPolicy policy, CancellationToken token,
        Stopwatch? watch=null, List<string>? notes=null, ILogger? log=null)
    {
        token.ThrowIfCancellationRequested();
        watch ??= Stopwatch.StartNew();
        notes ??= [];
        var tips = new List<string>();
        var fixedSource = request.ScenarioType == "FIXED_DISTRIBUTION";
        var mode = request.AdjustmentMode ?? (fixedSource ? "KEEP_DISTRIBUTION" : "REBALANCE");
        bool keep = mode == "KEEP_DISTRIBUTION";
        bool weakness = request.ScenarioType == "IMPROVE_WEAKNESS";
        decimal margin = request.ScenarioType == "SAFE" ? request.SafetyMargin ?? policy.DefaultMargin : 0;
        if (request.ScenarioType is not ("FIXED_DISTRIBUTION" or "MIN_EFFORT" or "SAFE" or "IMPROVE_WEAKNESS") ||
            mode is not ("KEEP_DISTRIBUTION" or "REBALANCE") || keep && !fixedSource ||
            request.ScenarioType == "SAFE" && (margin <= 0 || margin != policy.DefaultMargin && margin != policy.AlternateMargin))
            throw new BusinessRuleException("Chế độ hoặc biên an toàn không hợp lệ.");

        var p = input with { Target = input.Target + margin, Mode = DistributionMode.FREE_DISTRIBUTION };
        int n = p.Courses.Length;
        int Index(string? letter) => Array.FindIndex(p.Levels,l=>l.Grade.LetterGrade==letter);
        var original = request.Courses.Select(c=>Index(c.BaselineLetter)).ToArray();
        var originalTimer = Stopwatch.StartNew();
        var baseline = OptimizationResultValidator.Validate(p,original,costs)
            ?? throw new BusinessRuleException("Kế hoạch gốc không còn hợp lệ. Hãy tạo lại kế hoạch.");
        originalTimer.Stop();
        if (fixedSource)
        {
            var quotas = request.GradeDistribution;
            if (quotas == null || quotas.Length != baseline.Credits.Count(x=>x>0) ||
                quotas.Any(q=>q == null || Index(q.LetterGrade)<0 || q.Credits<=0 || baseline.Credits[Index(q.LetterGrade)]!=q.Credits) ||
                quotas.DistinctBy(q=>q.LetterGrade).Count()!=quotas.Length)
                throw new BusinessRuleException("Phân bổ tín chỉ khác kế hoạch gốc.");
        }
        var locks = Enumerable.Repeat(-1,n).ToArray();
        var quota = baseline.Credits.ToArray();
        WhatIfBounds? bounds = null;
        decimal? maxEffort = null;
        double modelMs=0, solveMs=0, validationMs=originalTimer.Elapsed.TotalMilliseconds;
        string status="NOT_RUN";
        double prep = watch.Elapsed.TotalMilliseconds-validationMs;
        if (costs == null) notes.Add("Thiếu dữ liệu nỗ lực. Chỉ cân đối GPA và hạn chế đổi điểm.");
        else if (costs.Any(c=>c.PersonalWeight<1)) notes.Add("Tổng nỗ lực có dùng chi phí dự phòng.");
        foreach (var item in request.LockedGrades)
        {
            int i = item == null ? -1 : Array.FindIndex(p.Courses,c=>c.CourseId==item.CourseId &&
                c.SimulationCourseId==item.SimulationCourseId);
            int g=Index(item?.LetterGrade);
            if (i<0 || locks[i]>=0 || g<0 || p.Levels[g].Grade.GradePoint<p.Courses[i].Floor)
            {
                tips.Add("Kiểm tra mã môn, khóa trùng và điểm sàn. Chỉ chọn mức điểm hợp lệ trong kế hoạch.");
                Array.Fill(locks,-1);
                return Finish("INVALID_LOCK");
            }
            locks[i]=g;
            quota[g]-=p.Courses[i].Credits;
        }
        p=p with { OriginalPlan=original, WhatIfLocks=locks,
            Mode=keep ? DistributionMode.FIXED_DISTRIBUTION : DistributionMode.FREE_DISTRIBUTION,
            Levels=p.Levels.Select((l,g)=>l with { Credits=baseline.Credits[g] }).ToArray() };
        bounds=WhatIfFeasibilityCalculator.Calculate(p,input.Target);
        if (keep)
        {
            notes.Add("Cận GPA lý thuyết chưa xét hạn mức tín chỉ và tổ hợp môn nguyên vẹn.");
            if (quota.Any(x=>x<0)) return Conflict();
        }
        if (bounds.MissingWeightedPoints>0)
        {
            tips.Add("Nâng điểm hoặc mở khóa các môn đang giới hạn GPA. Mức tăng hiển thị là cận lý thuyết.");
            return Finish(bounds.MissingWeightedPoints<=margin*p.Total ? "SAFETY_MARGIN_UNREACHABLE" : "GPA_UNREACHABLE");
        }
        prep = watch.Elapsed.TotalMilliseconds-validationMs;
        if (bounds.LockedCredits==0) return Finish("ORIGINAL_PLAN",original,baseline);
        if (bounds.UnlockedCredits==0)
        {
            var check=Validate(p,locks);
            if (weakness) notes.Add("Không còn môn mở khóa để nâng mục tiêu.");
            return check==null ? Finish("MODEL_INVALID") : Finish("ALL_COURSES_LOCKED",locks,check);
        }

        // With no reliable effort matrix, optimize only stability. No artificial cost is reported.
        var objective=costs ?? p.Courses.Select(_=>new CostRow(new decimal[p.Levels.Length],"BASIC",0)).ToArray();
        var first=Solve(p,weakness && costs!=null ? 55 : 100);
        if (first == null) return keep && status=="INFEASIBLE" ? Conflict() : Finish(status);
        var (allocation,assessment)=first.Value;
        if (!weakness) return Finish("OK",allocation,assessment);
        var benefits=WeaknessPriorityCalculator.Benefits(p,p.Priorities);
        for(int i=0;i<n;i++) if(locks[i]>=0 || allocation[i]==p.Levels.Length-1) benefits[i]=0;
        if (assessment.Cost is not > 0 || !benefits.Any(x=>x>0))
        {
            notes.Add("Không còn môn đủ điều kiện hoặc ngân sách tăng thêm. Hiển thị kế hoạch cơ sở sau khóa.");
            return Finish("NO_IMPROVEMENT",allocation,assessment);
        }
        if (status!="OPTIMAL") notes.Add("Ngân sách dựa trên nghiệm khả thi chưa chứng minh tối ưu.");
        maxEffort=assessment.Cost.Value*(1+policy.WeaknessBudgetPercent);
        var improve=p with {Baseline=allocation,Improve=new(benefits,maxEffort.Value)};
        var next=Solve(improve,100);
        if(next is not null && benefits.Where((b,i)=>b>0 && next.Value.grades[i]>allocation[i]).Any())
            return Finish("OK",next.Value.grades,next.Value.result);
        notes.Add("Chưa tìm được cách nâng môn ưu tiên trong ngân sách. Hiển thị kế hoạch cơ sở sau khóa.");
        return Finish("NO_IMPROVEMENT",allocation,assessment);

        WhatIfResponse Conflict()
        {
            tips.Add("Điểm khóa không khớp phân bổ ban đầu. Mở khóa hoặc chủ động chọn phân bổ tự do.");
            return Finish("DISTRIBUTION_CONFLICT");
        }
        Evaluation? Validate(Problem model,int[] grades)
        {
            var timer=Stopwatch.StartNew();
            var result=OptimizationResultValidator.Validate(model,grades,costs);
            validationMs+=timer.Elapsed.TotalMilliseconds;
            return result;
        }
        (int[] grades,Evaluation result)? Solve(Problem model,int share)
        {
            var ms=Math.Max(0,policy.EndpointLimitMs-(int)watch.ElapsedMilliseconds)*share/100;
            Solution outcome;
            try { outcome=solver.Solve(model,objective,ms,token); }
            catch(Exception e) when(e is not OperationCanceledException)
            {
                log?.LogError(e,"CP-SAT What-if");
                status="UNAVAILABLE";
                return null;
            }
            modelMs+=outcome.ModelMs;
            solveMs+=outcome.SolveMs;
            status=outcome.Status;
            if(status is not ("FEASIBLE" or "OPTIMAL")) return null;
            if(outcome.Assignment is not { } a || Validate(model,a) is not { } validated)
            {
                status="MODEL_INVALID";
                return null;
            }
            return (a,validated);
        }
        WhatIfResponse Finish(string business,int[]? after=null,Evaluation? result=null)
        {
            token.ThrowIfCancellationRequested();
            if(status=="FEASIBLE") notes.Add("Có nghiệm khả thi, chưa chứng minh tối ưu.");
            if(status=="UNKNOWN") notes.Add("Chưa tìm được nghiệm trong thời gian cho phép. Hãy thử lại.");
            if(status is "UNAVAILABLE" or "MODEL_INVALID") notes.Add("Không thể xác nhận kết quả tối ưu.");
            var rows=Enumerable.Range(0,n).Select(i=>{
                var c=p.Courses[i];
                var before=p.Levels[original[i]].Grade;
                var locked=locks[i]<0?null:p.Levels[locks[i]].Grade;
                var grade=after==null?null:p.Levels[after[i]].Grade;
                decimal? delta=grade?.GradePoint-before.GradePoint;
                var kind=locked!=null?"LOCKED":delta switch { null=>"UNRESOLVED",>0=>"INCREASED",<0=>"DECREASED",_=>"UNCHANGED" };
                var reason=kind switch {
                    "LOCKED"=>"Giữ điểm bạn đã khóa.",
                    "INCREASED"=>keep?"Bù tín chỉ theo phân bổ đã chọn.":"Nâng mục tiêu để cân đối GPA và nỗ lực.",
                    "DECREASED"=>keep?"Điều chỉnh theo hạn mức điểm chữ.":"Cân đối lại các môn chưa khóa.",
                    "UNCHANGED"=>"Giữ điểm gốc.", _=>"Chưa có phương án hợp lệ." };
                decimal? oldCost=costs?[i].Values[original[i]];
                decimal? newCost=after==null?null:costs?[i].Values[after[i]];
                return new WhatIfCourse(c.CourseId,c.SimulationCourseId,$"{c.CourseId}:{c.SimulationCourseId}",c.Code,
                    c.Name,c.Credits,before.LetterGrade,before.GradePoint,locked!=null,locked?.LetterGrade,
                    locked?.GradePoint,grade?.LetterGrade,grade?.GradePoint,delta,delta*c.Credits,oldCost,newCost,
                    newCost-oldCost,kind,reason,c.Credits*(p.Levels[^1].Grade.GradePoint-locked?.GradePoint)/p.Total,
                    costs?[i].Source);
            }).ToArray();
            var diff=result?.Cost-baseline.Cost;
            return new(status,business,result!=null,status=="OPTIMAL" && business=="OK",input.Target,p.Target,
                baseline.Gpa,result?.Gpa,bounds?.MaxAchievableGpa,bounds?.MinAchievableGpa,bounds?.RequiredAverageUnlocked,
                bounds?.LockedCredits??0,bounds?.UnlockedCredits??0,rows.Count(c=>c.IsWhatIfLocked),
                rows.Count(c=>c.ChangeType=="INCREASED"),rows.Count(c=>c.ChangeType=="DECREASED"),
                rows.Count(c=>c.ChangeType=="UNCHANGED"),baseline.Cost,result?.Cost,diff,
                baseline.Cost>0?diff*100/baseline.Cost:null,bounds?.MissingWeightedPoints,bounds,rows,
                notes,tips,prep,modelMs,solveMs,validationMs,watch.Elapsed.TotalMilliseconds,maxEffort);
        }
    }
}
