using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Services.GradeOptimization;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class ScenarioTests
{
    static readonly Level[] Levels = [
        new(new("C",2,true,5),0),new(new("B",3,true,7),0),
        new(new("A",3.8m,true,8.5m),0),new(new("A+",4,true,9),0)];
    static Subject Course(int i,int credits)
    {
        var skill = new SkillDimension(i%2+1,"TEST","Test",.5m,3,9,"SUFFICIENT","STABLE",true);
        CourseAffinity affinity = new(new(i,null,"Course"+i,credits,1,"REQUIRED"),.6m,.5m,1,2,"C",1,
            "SUFFICIENT",false,true,[new(skill,1,2,"TEST",true)],[],[],[]);
        return new(i,null,null,"Course"+i,credits,1,"REQUIRED",2,null,affinity);
    }
    static Problem Make(int n)
    {
        var courses=Enumerable.Range(1,n).Select(i=>Course(i,1+i%3)).ToArray();
        return new(courses,Levels,[],0,0,courses.Sum(c=>c.Credits),3.2m)
        { Mode=DistributionMode.FREE_DISTRIBUTION, Priorities=[new(1,"Test",.5m)] };
    }
    static CostRow[] Matrix(Problem p)=>p.Courses.Select((c,i)=>
        new CostRow(p.Levels.Select(l=>(l.Grade.GradePoint-2)*(1+i*.21m)).ToArray(),"PERSONAL",1)).ToArray();
    static Task<ScenarioResponse> Run(Problem p,decimal margin=.05m,IGradeOptimizationSolver? solver=null)=>
        GradeScenarioService.CalculateAsync(p,Matrix(p),margin,new(EndpointLimitMs:5000),solver??new GradeOptimizationSolver(),default);

    [Theory]
    [InlineData(3,5)]
    [InlineData(4,10)]
    [InlineData(5,5)]
    [InlineData(6,10)]
    public async Task Exhaustive(int n,int percent)
    {
        var p=Make(n);
        var actual=(await Run(p,percent/100m)).Scenarios;
        var all=Enumerable.Range(0,1<<(2*n)).Select(k=>{
            var grades=Enumerable.Range(0,n).Select(i=>(k>>(2*i))&3).ToArray();
            return new { grades, points=grades.Select((g,i)=>Levels[g].Grade.GradePoint*p.Courses[i].Credits).Sum(),
                cost=grades.Select((g,i)=>(Levels[g].Grade.GradePoint-2)*(1+i*.21m)).Sum() };
        }).ToList();
        foreach(var s in actual.Take(2))
        {
            Assert.True(s.IsOptimal);
            Assert.Equal(all.Where(a=>a.points>=p.Total*s.EffectiveTargetGpa).Min(a=>a.cost),s.TotalEstimatedEffort);
            Assert.Equal(p.Total,s.GradeDistribution.Sum(x=>x.Credits));
        }
        var baseline=actual[0].Courses.Select(c=>Array.FindIndex(Levels,l=>l.Grade.LetterGrade==c.SuggestedLetterGrade)).ToArray();
        var priority=Enumerable.Range(0,n).Where(i=>i%2==1).ToArray();
        var best=all.Where(a=>a.points>=p.Total*p.Target && a.cost<=actual[0].TotalEstimatedEffort*1.15m &&
            priority.All(i=>a.grades[i]-baseline[i] is 0 or 1))
            .Select(a=>new {gain=priority.Count(i=>a.grades[i]>baseline[i]),a.cost})
            .OrderByDescending(a=>a.gain).ThenBy(a=>a.cost).First();
        Assert.Equal(best.gain,actual[2].ImprovedCourseCount);
        if(best.gain>0) {
            Assert.Equal(best.cost,actual[2].TotalEstimatedEffort);
            Assert.Equal(actual[0].Courses.Select(c=>c.CourseId),actual[2].Courses.Select(c=>c.CourseId));
        } else Assert.False(actual[2].IsFeasible);
    }

    [Fact]
    public async Task RoundedAIsNotSafe()
    {
        var p=Make(1) with {OriginalCredits=46,OriginalPoints=141.5m,Total=94,Target=3.4m,
            Courses=[Course(2,48)],Levels=Levels[..3]};
        var result=await Run(p);
        Assert.Equal(3.4457446809m,decimal.Round(result.MaxAchievableGpa,10));
        Assert.Equal("INFEASIBLE",result.Scenarios[1].SolverStatus);
        Assert.Null(OptimizationResultValidator.Validate(p with {Target=3.45m},[2],Matrix(p)));
        foreach(var margin in new[]{.05m,.10m}){
            result=await Run(p with {Levels=Levels},margin);
            Assert.Equal(333.5m/94,result.MaxAchievableGpa);
            Assert.Equal("A+",result.Scenarios[1].Courses.Single().SuggestedLetterGrade);
            Assert.Equal(3.4m+margin,result.Scenarios[1].EffectiveTargetGpa);
        }
    }

    [Fact]
    public async Task MissingOrColdEvidenceCannotCreateImprovement()
    {
        var p=Make(2);
        Assert.Equal("INSUFFICIENT_DATA",(await Run(p with {Priorities=[]})).Scenarios[2].SolverStatus);
        var c=p.Courses[1];
        foreach(var a in new[]{null,c.Affinity! with {IsColdStart=true},c.Affinity with {ConfidenceLevel="LIMITED"}})
        {
            var q=p with {Courses=[p.Courses[0],c with {Affinity=a}]};
            Assert.Equal("NO_ELIGIBLE_COURSES",(await Run(q)).Scenarios[2].SolverStatus);
        }
        var empty=await GradeScenarioService.CalculateAsync(p,null,.05m,new(),new GradeOptimizationSolver(),default);
        Assert.All(empty.Scenarios,s=>Assert.Equal("INSUFFICIENT_DATA",s.SolverStatus));
    }

    [Fact]
    public async Task BudgetAndCeiling()
    {
        var p=Make(2) with {Target=2};
        Assert.Equal("NO_BUDGET",(await Run(p)).Scenarios[2].SolverStatus);
        var single=p with {Courses=[Course(2,3)],Total=3,Target=3};
        var result=await Run(single);
        Assert.Equal("NO_IMPROVEMENT",result.Scenarios[2].SolverStatus);
        Assert.Equal("NO_ELIGIBLE_COURSES",(await Run(single with {Target=4})).Scenarios[2].SolverStatus);
        var q=single with {Baseline=[1],Improve=new([1],1.15m)};
        foreach(int g in new[]{0,2,3}) Assert.Null(OptimizationResultValidator.Validate(q,[g],Matrix(q)));
    }

    [Fact]
    public async Task ReplacementAndImpossibleTargets()
    {
        var p=Make(1) with {Courses=[Course(1,2) with {SimulationCourseId=7,ReplacedGrade=2,Floor=3.8m}],
            OriginalCredits=4,OriginalPoints=8,Total=4,Target=2.6m};
        var result=await Run(p);
        Assert.Equal(2,result.KnownCredits);
        Assert.Equal(2.9m,result.Scenarios[0].PredictedGpa);
        Assert.Equal(result.Scenarios[0].PredictedGpa,result.Scenarios[1].PredictedGpa);
        Assert.All((await Run(p with {Target=4})).Scenarios,s=>Assert.False(s.IsFeasible));
    }

    sealed class Timeout : IGradeOptimizationSolver
    {
        public Solution Solve(Problem p,CostRow[] costs,int ms,CancellationToken token)=>
            p.Target>3.2m?new("UNKNOWN",null):new GradeOptimizationSolver().Solve(p,costs,ms,token);
    }
    [Fact]
    public async Task PartialTimeoutAndCancellation()
    {
        var p=Make(3);
        var result=await Run(p,solver:new Timeout());
        Assert.True(result.Scenarios[0].IsFeasible);
        Assert.Equal("UNKNOWN",result.Scenarios[1].SolverStatus);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>GradeScenarioService.CalculateAsync(p,Matrix(p),
            .05m,new(),new GradeOptimizationSolver(),new CancellationToken(true)));
    }
}
