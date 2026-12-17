using System.Diagnostics;
using HoTroSinhVien.Dtos.GradeOptimization;

namespace HoTroSinhVien.Services.GradeOptimization;

public static class ImprovementResultValidator
{
    public static RetakePlan Empty(string strategy,string status,string reason,decimal gain=0,
        decimal? maximum=null,decimal? missing=null)=>
        new(strategy,status,false,false,0,0,gain,null,maximum,null,null,[],[],reason,[],0,0,0,missing);

    public static RetakePlan Check(Problem p,RetakeCourse[] candidates,CostRow[]? costs,
        WhatIfBounds bounds,Solution result)
    {
        var watch=Stopwatch.StartNew();
        var rule=p.Retakes!;
        int n=p.Courses.Length;
        RetakePlan Invalid()=>Empty(rule.Strategy,"MODEL_INVALID","Kết quả không qua kiểm tra độc lập.");
        if(result.Status is not ("OPTIMAL" or "FEASIBLE"))
            return Empty(rule.Strategy,result.Status,result.Status=="INFEASIBLE"
                ?"Không có tổ hợp thỏa ràng buộc.":"Chưa xác định được nghiệm. Hãy thử lại.") with
                {ModelMs=result.ModelMs,SolveMs=result.SolveMs};
        if(result.Assignment is not { } grades || grades.Length!=n+candidates.Length) return Invalid();
        var selected=new List<RetakeCourse>();
        decimal gain=0,extra=0;
        var seen=new HashSet<long>();
        for(int i=0;i<candidates.Length;i++)
        {
            int g=grades[n+i];
            if(rule.Preview!=null && rule.Preview[i]!=g) return Invalid();
            if(g==-1) continue;
            var c=candidates[i];
            if(g<0 || g>=p.Levels.Length || !seen.Add(c.StudentCourseId) || c.IsAlreadyInPlan ||
                c.EligibilityStatus is not ("ELIGIBLE" or "NEEDS_VERIFICATION") || !c.IncludeInGpa ||
                c.CurrentGradePoint is not decimal old || c.Credits<=0 || c.StudentCourseId!=rule.Candidates[i].StudentCourseId)
                return Invalid();
            var level=p.Levels[g].Grade;
            var choice=c.Options.SingleOrDefault(x=>x.LetterGrade==level.LetterGrade);
            decimal delta=c.Credits*(level.GradePoint-old);
            if(choice==null || !level.IsPassed || delta<=0 || choice.WeightedPointGain!=delta ||
                level.GradePoint>rule.Candidates[i].Cap) return Invalid();
            gain+=delta;
            if(costs!=null) extra+=costs[n+i].Values[g];
            selected.Add(c with {Suggested=choice});
        }
        int credits=selected.Sum(c=>c.Credits);
        if(credits>rule.MaxCredits || selected.Count>rule.MaxCourses) return Invalid();
        var adjusted=p with {OriginalPoints=p.OriginalPoints+gain,Retakes=null};
        var checkedPlan=OptimizationResultValidator.Validate(adjusted,grades[..n],costs);
        if(checkedPlan==null || rule.PressureLimit is decimal limit &&
            p.Courses.Select((c,i)=>c.Credits*p.Levels[grades[i]].Grade.GradePoint).Sum()>limit) return Invalid();
        var remaining=Enumerable.Range(0,n).Select(i=>
            GradeOptimizationService.Describe(p,i,grades[i],costs?[i],costs!=null)).ToArray();
        return new(rule.Strategy,result.Status,result.Status=="OPTIMAL",true,selected.Count,credits,gain,
            p.OriginalCredits==0?null:adjusted.OriginalPoints/p.OriginalCredits,
            bounds.MaxAchievableGpa+gain/p.Total,checkedPlan.Gpa,checkedPlan.Cost+extra,selected.ToArray(),remaining,
            $"Tăng {gain:0.####} điểm trọng số. Mẫu số GPA giữ nguyên {p.Total} TC.",
            result.Status=="FEASIBLE"?["Có nghiệm khả thi, chưa chứng minh tối ưu."]:[],result.ModelMs,
            result.SolveMs,watch.Elapsed.TotalMilliseconds,0);
    }
}
