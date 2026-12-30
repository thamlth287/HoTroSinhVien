using System.Diagnostics;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Services.GradeOptimization;

public sealed class GradeImprovementService(OptimizationInputBuilder builder,IGpaService gpa,
    CourseAffinityService affinity,IGradeOptimizationSolver solver,IConfiguration config,
    ILogger<GradeImprovementService> logger)
{
    public async Task<ImprovementResponse> CalculateAsync(string student,ImprovementRequest request,
        bool preview,CancellationToken token,bool scanOnly=false)
    {
        var watch=Stopwatch.StartNew();
        var policy=config.GetSection("GradeImprovement").Get<RetakePolicy>()??new();
        var costsPolicy=config.GetSection("GradeOptimization").Get<OptimizationPolicy>()??new();
        var scenario=config.GetSection("GradeScenarios").Get<ScenarioPolicy>()??new();
        if (policy.BaseRetakeCost is <=0 or >100 || policy.TimeLimitMs is <100 or >10000 ||
            policy.MaximumGrade is <0 or >4 || policy.PressureDrop is <=0 or >4 ||
            policy.HighAverage is <0 or >4 || policy.HighTopShare is <0 or >1 ||
            costsPolicy.MinimumSamples<1 || costsPolicy.ColdWeight is <0 or >1 || costsPolicy.LimitedWeight is <0 or >1)
            throw new InvalidOperationException("Cấu hình mô phỏng cải thiện không hợp lệ.");
        bool safe=request.ScenarioType=="SAFE";
        decimal margin=safe ? request.SafetyMargin??scenario.DefaultMargin : 0;
        if (request.AdjustmentMode!="REBALANCE" || request.Courses.Any(c=>c==null) ||
            request.ScenarioType is not ("FIXED_DISTRIBUTION" or "MIN_EFFORT" or "SAFE" or "IMPROVE_WEAKNESS") ||
            safe && (margin<=0 || margin!=scenario.DefaultMargin && margin!=scenario.AlternateMargin) ||
            preview && request.Selected==null || !preview && request.Selected!=null)
            throw new BusinessRuleException("Kiểm tra lựa chọn và biên an toàn. Hãy chuyển sang cân đối tự do trước khi đề xuất.");
        List<string> warnings=["Đây là phương án mô phỏng. Điều kiện đăng ký học cải thiện cần được xác nhận theo quy chế đào tạo.",
            $"Giả định thay điểm cũ và giữ nguyên mẫu số GPA. Chi phí cơ sở thử nghiệm {policy.BaseRetakeCost} mỗi môn, không phải học phí hay giờ học."];
        var scope=new OptimizationRequest(request.TargetGpa,request.TotalCredits,request.Courses.Select(c=>
            new Selection(c.CourseId,c.SimulationCourseId,"",c.Replacement,c.MinimumGrade)).ToArray(),
            [],request.Mode,request.Track,request.MinimumGrade,request.Draft,request.RowVersion);
        var p=await builder.BuildAsync(student,scope,warnings,token,DistributionMode.FREE_DISTRIBUTION);
        int n=p.Courses.Length;
        var locks=Enumerable.Repeat(-1,n).ToArray();
        foreach(var l in request.LockedGrades??[])
        {
            int i=l==null?-1:Array.FindIndex(p.Courses,c=>c.CourseId==l.CourseId && c.SimulationCourseId==l.SimulationCourseId);
            int g=Array.FindIndex(p.Levels,x=>x.Grade.LetterGrade==l?.LetterGrade);
            if(i<0 || g<0 || locks[i]>=0 || p.Levels[g].Grade.GradePoint<p.Courses[i].Floor)
                throw new BusinessRuleException("Khóa không hợp lệ hoặc không thuộc kế hoạch.");
            locks[i]=g;
        }
        p=p with {Target=p.Target+margin,WhatIfLocks=locks};
        if(p.Courses.Any(c=>c.Floor>p.Levels[^1].Grade.GradePoint))
            throw new BusinessRuleException("Điểm sàn vượt mức tối đa.");
        var bounds=WhatIfFeasibilityCalculator.Calculate(p,request.TargetGpa);
        var timer=Stopwatch.StartNew();
        var transcript=await gpa.GetDashboardAsync(student,new(){OfficialOnly=true},token);
        var queryMs=timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        var all=transcript.Courses.Select(c=>ImprovementCandidateBuilder.Classify(c,p,policy)).ToArray();
        var duplicates=all.Where(c=>c.CourseId.HasValue).GroupBy(c=>c.CourseId)
            .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
        for(int i=0;i<all.Length;i++) if(duplicates.Contains(all[i].CourseId))
            all[i]=all[i] with {EligibilityStatus="INELIGIBLE",EligibilityReason="Cần đối chiếu các lần học trùng mã."};
        var candidates=all.Where(c=>c.EligibilityStatus is "ELIGIBLE" or "NEEDS_VERIFICATION").ToArray();
        var targets=candidates.Where(c=>c.CourseId!=null).Select(c=>new HoTroSinhVien.Dtos.AcademicIntelligence.CourseTarget(
            c.CourseId!.Value,c.CourseCode,c.CourseName,c.Credits,null,"IMPROVEMENT")).ToArray();
        var scores=await affinity.EvaluateRetakesAsync(transcript.Courses,targets,request.Mode=="INCLUDE_PROPOSED",token);
        var options=candidates.Select(c=>ImprovementCandidateBuilder.Option(c,c.CourseId is int id?scores.GetValueOrDefault(id):null)).ToArray();
        double candidateMs=timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        var combined=p with {Courses=[..p.Courses,..options.Select(x=>x.Subject)]};
        var costs=combined.Courses.Length==0?null:OptimizationCostCalculator.Build(combined,costsPolicy);
        if(costs==null) warnings.Add("Không đủ mẫu để so sánh nỗ lực. Chỉ xét số môn và tín chỉ.");
        else if(costs.Any(c=>c.PersonalWeight<1)) warnings.Add("Có sử dụng chi phí dự phòng theo trung vị.");
        if(scores.Values.Any(a=>a.IsVerified==false)) warnings.Add("Có sử dụng trọng số kỹ năng đề xuất.");
        for(int i=0;i<candidates.Length;i++)
        {
            if(costs!=null) for(int g=0;g<p.Levels.Length;g++) costs[n+i].Values[g]+=policy.BaseRetakeCost;
            candidates[i]=ImprovementCandidateBuilder.Describe(candidates[i],options[i],p,costs?[n+i]);
        }
        var rows=candidates.OrderByDescending(c=>c.CurrentLetterGrade is "D" or "D+" or "C")
            .ThenByDescending(c=>c.PotentialWeightedPointGain).ThenByDescending(c=>c.SkillFitScore)
            .Concat(all.Where(c=>c.EligibilityStatus is not ("ELIGIBLE" or "NEEDS_VERIFICATION"))).ToArray();
        int[]? chosen=null;
        if(preview)
        {
            chosen=Enumerable.Repeat(-1,candidates.Length).ToArray();
            foreach(var s in request.Selected!)
            {
                int i=s==null?-1:Array.FindIndex(candidates,c=>c.StudentCourseId==s.StudentCourseId);
                if(i<0 || chosen[i]>=0 || !candidates[i].Options.Any(x=>x.LetterGrade==s!.LetterGrade))
                    throw new BusinessRuleException("Môn hoặc điểm cải thiện không hợp lệ cho tài khoản này.");
                chosen[i]=Array.FindIndex(p.Levels,l=>l.Grade.LetterGrade==s!.LetterGrade);
            }
        }
        var maxCourses=request.MaxCourses??options.Length;
        var maxCredits=request.MaxCredits??options.Sum(o=>o.Subject.Credits);
        if(request.TargetGpa>=3.2m)
        {
            var full=await gpa.GetDashboardAsync(student,new(),token);
            var remainingRepeatCredits=Math.Max(0,await builder.RemainingRepeatCredits(student,request.Track,full.Courses,token));
            maxCredits=Math.Min(maxCredits,remainingRepeatCredits);
            warnings.Add($"Quy tắc demo 5% toàn ngành: còn tối đa {remainingRepeatCredits} tín chỉ cải thiện.");
        }
        if(chosen!=null && (chosen.Count(x=>x>=0)>maxCourses ||
            candidates.Where((_,i)=>chosen[i]>=0).Sum(c=>c.Credits)>maxCredits))
            throw new BusinessRuleException("Lựa chọn vượt giới hạn số môn hoặc tín chỉ.");
        decimal? topShare=null;
        if(bounds.RequiredAverageUnlocked is decimal avg && p.Levels.Length>1)
        {
            decimal second=p.Levels[^2].Grade.GradePoint;
            if(p.Levels[^1].Grade.GradePoint>second)
                topShare=Math.Clamp((avg-second)/(p.Levels[^1].Grade.GradePoint-second),0m,1m);
        }
        decimal? coverage=n==0?null:(decimal)p.Courses.Count(c=>c.Affinity?.ConfidenceLevel=="SUFFICIENT")/n;
        bool pressure=bounds.RequiredAverageUnlocked>=policy.HighAverage || topShare>policy.HighTopShare ||
            bounds.MaxAchievableGpa-p.Target<.02m && coverage<.7m;
        decimal? limit=null;
        if(bounds.MissingWeightedPoints==0 && request.ReducePressure && bounds.RequiredAverageUnlocked is decimal average)
            limit=bounds.LockedWeightedPoints+(average-policy.PressureDrop)*bounds.UnlockedCredits;
        if(limit!=null) warnings.Add($"Giảm ít nhất {policy.PressureDrop} điểm trung bình cần đạt của các môn chưa khóa.");
        double costMs=timer.Elapsed.TotalMilliseconds;
        decimal? current=p.OriginalCredits>0?p.OriginalPoints/p.OriginalCredits:null;
        var objective=costs??combined.Courses.Select(c=>new CostRow(new decimal[p.Levels.Length],"BASIC",0)).ToArray();
        // All database work is complete before running independent CP-SAT models.
        var remaining=Math.Max(0,policy.TimeLimitMs-(int)watch.ElapsedMilliseconds);
        string[] strategies=scanOnly?[]:preview?["PREVIEW"]:["MIN_COURSES","MIN_CREDITS","MIN_TOTAL_EFFORT"];
        var plans=await Task.WhenAll(strategies.Select(strategy=>Task.Run(()=>Solve(strategy),token)));
        token.ThrowIfCancellationRequested();
        return new(current,request.TargetGpa,p.Target,bounds.MaxAchievableGpa,bounds.MissingWeightedPoints/p.Total,
            bounds.MissingWeightedPoints,rows,plans,warnings,bounds.RequiredAverageUnlocked,topShare,coverage,pressure,
            queryMs,candidateMs,costMs,watch.Elapsed.TotalMilliseconds);

        RetakePlan Solve(string strategy)
        {
            token.ThrowIfCancellationRequested();
            var search=new RetakeSearch(options,strategy,maxCourses,maxCredits,costs!=null,chosen,limit);
            var problem=p with {Retakes=search};
            if(bounds.MissingWeightedPoints==0 && limit==null && !preview)
                return ImprovementResultValidator.Empty(strategy,"NOT_NEEDED","Cận GPA cho phép đạt mục tiêu. Không cần đề xuất tự động.");
            if(options.Length==0)
                return ImprovementResultValidator.Empty(strategy,"NO_CANDIDATES","Không có môn phù hợp để mô phỏng.");
            if(strategy=="MIN_TOTAL_EFFORT" && costs==null)
                return ImprovementResultValidator.Empty(strategy,"INSUFFICIENT_DATA","Chưa đủ dữ liệu chi phí.");
            decimal possible=candidates.Select((c,i)=>chosen==null?c.PotentialWeightedPointGain??0:
                chosen[i]<0?0:ImprovementCandidateBuilder.Gain(c.Credits,options[i].Old,p.Levels[chosen[i]].Grade.GradePoint)).Sum();
            if(possible<bounds.MissingWeightedPoints)
                return ImprovementResultValidator.Empty(strategy,"INFEASIBLE","Mức tăng GPA không đủ.",possible,
                    bounds.MaxAchievableGpa+possible/p.Total,bounds.MissingWeightedPoints-possible);
            try
            {
                var result=solver.Solve(problem,objective,remaining,token);
                return ImprovementResultValidator.Check(problem,candidates,costs,bounds,result);
            }
            catch(Exception e) when(e is not OperationCanceledException)
            {
                logger.LogError(e,"Lỗi tối ưu cải thiện {Strategy}",strategy);
                return ImprovementResultValidator.Empty(strategy,"UNAVAILABLE","Chưa thể chạy bộ giải.");
            }
        }
    }
}
