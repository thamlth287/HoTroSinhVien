using System.Text.Json;
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HoTroSinhVien.Services.GradeOptimization;

// Capture the validated assignment before serialization. The browser never supplies a solver result.
public sealed class PlanSnapshotFilter(OptimizationInputBuilder builder, OptimizationPlanService plans) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!HttpMethods.IsPost(context.HttpContext.Request.Method) || context.ActionDescriptor.RouteValues["action"]=="Scan") { await next(); return; }
        var student=context.HttpContext.User.GetUserId();
        var source=await plans.Fingerprint(student,context.HttpContext.RequestAborted);
        var result=await next();
        if(result.Result is not ObjectResult response || builder.Prepared is not {} ready) return;
        var (p,request,floor)=ready;
        var input=context.ActionArguments["request"];
        var retake=input as ImprovementRequest;
        var adjustment=input as WhatIfRequest;
        var previous=plans.Original(student,retake?.OriginalTicket,source);
        switch(response.Value)
        {
            case OptimizationResponse r when r.IsFeasible:
                r.SavePreview=Capture("FIXED_DISTRIBUTION",r.SolverStatus,p.Target,r.PredictedGpa,
                    r.TotalEstimatedEffort,r.Warnings,r.Courses);
                break;
            case ScenarioResponse scenarios:
                foreach(var s in scenarios.Scenarios.Where(x=>x.IsFeasible))
                    s.SavePreview=Capture(s.ScenarioType,s.SolverStatus,s.EffectiveTargetGpa,s.PredictedGpa,
                        s.TotalEstimatedEffort,[..scenarios.Warnings,..s.Warnings],s.Courses);
                break;
            case WhatIfResponse w when w.IsFeasible:
                w.SavePreview=Capture(adjustment!.ScenarioType,w.SolverStatus,w.EffectiveTargetGpa,w.NewGpa,
                    w.NewEstimatedEffort,w.Warnings,[],w.Courses);
                break;
            case ImprovementResponse improvements:
                foreach(var r in improvements.Recommendations.Where(x=>x.IsFeasible))
                    r.SavePreview=Capture(retake!.ScenarioType,r.SolverStatus,improvements.EffectiveTargetGpa,
                        r.PredictedFinalGpa,r.TotalEstimatedEffort,[..improvements.Warnings,..r.Warnings],
                        r.RemainingCoursePlan,null,r);
                break;
        }

        SavePreview? Capture(string scenario,string status,decimal effective,decimal? predicted,decimal? effort,
            List<string> warnings,IReadOnlyList<SuggestedCourse> rows,WhatIfCourse[]? changes=null,RetakePlan? upgrades=null)
        {
            if(changes!=null && status=="NOT_RUN") status="VALIDATED";
            if(status is not ("OPTIMAL" or "FEASIBLE" or "VALIDATED") || predicted==null ||
               (changes?.Length??rows.Count)!=p.Courses.Length || p.Courses.Length==0) return null;
            var plan=new OptimizationPlan {
                StudentId=student,RequestId=Guid.NewGuid(),SourceHash=source,TargetGpa=p.Target,
                EffectiveTargetGpa=effective,CurrentGpa=p.OriginalCredits==0?null:p.OriginalPoints/p.OriginalCredits,
                PredictedGpa=predicted.Value,KnownWeightedPoints=p.Points,CompletedCredits=p.Known,
                RemainingCredits=p.Total-p.Known,TotalGpaCredits=p.Total,ScenarioType=scenario,
                OptimizationMode=adjustment?.AdjustmentMode??retake?.AdjustmentMode??p.Mode.ToString(),
                MinimumGrade=floor,WeightSource=request.Mode,SolverStatus=status,EstimatedEffort=effort,
                ImprovementStrategy=upgrades?.StrategyType,Track=request.Track,
                WarningsJson=JsonSerializer.Serialize(warnings.Distinct())
            };
            for(int i=0;i<p.Courses.Length;i++)
            {
                var c=p.Courses[i];
                var change=changes?[i];
                var level=change==null ? -1 : Array.FindIndex(p.Levels,l=>l.Grade.LetterGrade==change.NewLetterGrade);
                if(change!=null && level<0) return null;
                var row=change==null ? rows[i] : GradeOptimizationService.Describe(p,i,level,null,true);
                var sourceRow=p.GoalRows.FirstOrDefault(x=>x.SimulationCourseId==c.SimulationCourseId);
                var prior=previous?.Details.FirstOrDefault(x=>!x.IsImprovement && x.CourseId==c.CourseId &&
                    x.SimulationCourseId==c.SimulationCourseId && x.Credits==c.Credits && x.CourseNameSnapshot==c.Name);
                var original=change?.OriginalLetterGrade??prior?.SuggestedGradeLetter??request.Courses[i].BaselineLetter;
                plan.Details.Add(new() {
                    Position=i,CourseId=c.CourseId,SimulationCourseId=c.SimulationCourseId,
                    StudentCourseId=sourceRow?.SourceStudentCourseId,CourseCodeSnapshot=c.Code,CourseNameSnapshot=c.Name,
                    Credits=c.Credits,MinimumGrade=c.Floor,ReplacedGrade=c.ReplacedGrade,
                    OriginalGradeLetter=string.IsNullOrEmpty(original)?null:original,
                    OriginalGrade4=p.Levels.FirstOrDefault(l=>l.Grade.LetterGrade==original)?.Grade.GradePoint,
                    SuggestedGradeLetter=row.SuggestedLetterGrade,
                    SuggestedGrade4=row.SuggestedGradePoint,
                    AffinityScore=c.Affinity?.AffinityScore,ExpectedGrade=c.Affinity?.ExpectedGrade,
                    EffortCost=c.Affinity?.EffortCost,EstimatedEffort=change==null?row.EstimatedEffort:change.NewEstimatedEffort,
                    StrategyTag=row.StrategyTag,
                    IsLocked=change?.IsWhatIfLocked??retake?.LockedGrades?.Any(l=>l.CourseId==c.CourseId &&
                        l.SimulationCourseId==c.SimulationCourseId)==true
                });
            }
            foreach(var c in upgrades?.ImprovementCourses??[])
            {
                var grade=c.Suggested!;
                plan.Details.Add(new() {
                    Position=plan.Details.Count,CourseId=c.CourseId,StudentCourseId=c.StudentCourseId,
                    CourseCodeSnapshot=c.CourseCode,CourseNameSnapshot=c.CourseName,Credits=c.Credits,
                    OriginalGradeLetter=c.CurrentLetterGrade,OriginalGrade4=c.CurrentGradePoint,
                    SuggestedGradeLetter=grade.LetterGrade,SuggestedGrade4=grade.GradePoint,
                    AffinityScore=c.AffinityScore,ExpectedGrade=c.ExpectedGrade,EffortCost=c.EffortCost,EstimatedEffort=c.EstimatedEffort,
                    IsImprovement=true,ImprovementGain=grade.WeightedPointGain,EligibilityStatus=c.EligibilityStatus,
                    StrategyTag=upgrades!.StrategyType
                });
                plan.ImprovementCredits+=c.Credits;
                plan.ImprovementGain+=grade.WeightedPointGain;
            }
            return plans.Prepare(plan,new {
                profiles=p.Courses.Select(x=>new {level=x.Affinity?.ConfidenceLevel,verified=x.Affinity?.IsVerified,cold=x.Affinity?.IsColdStart}),
                candidates=(response.Value as ImprovementResponse)?.CandidateCourses.Select(x=>new {
                    x.StudentCourseId,x.CostSource,x.ConfidenceLevel,x.Options})
            });
        }
    }
}
