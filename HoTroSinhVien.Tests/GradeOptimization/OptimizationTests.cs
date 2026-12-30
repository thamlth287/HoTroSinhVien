using HoTroSinhVien.Common;
using HoTroSinhVien.Controllers;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Dtos.Simulation;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.AspNetCore.Authorization;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class OptimizationTests
{
    private static readonly GradeScaleItem A = new("A",3.8m,true,8.5m);
    private static readonly GradeScaleItem Plus = new("B+",3.5m,true,7.8m);
    private static readonly OptimizationPolicy Policy = new(TimeLimitMs:5000);
    private static Subject Course(int i, int credits, decimal expected = 3m, decimal cost = 1m)
    {
        var target = new CourseTarget(i, $"M{i}", $"Test{i}",credits,1,"REQUIRED");
        return new(i,null,target.CourseCode,target.CourseName,credits,1,"REQUIRED",2,null,
            new(target,1m/cost-.2m,expected/4,1,expected,null,cost,"SUFFICIENT",false,true,[],[],[],[]));
    }

    private static Problem Pair() => new([Course(1,3,3,2),Course(2,3,3,1)],
        [new(Plus,3),new(A,3)],[1,0],0,0,6,3.5m);

    private static OptimizationResponse Run(Problem p, IGradeOptimizationSolver? solver = null,
        OptimizationPolicy? policy = null) => GradeOptimizationService.Run(p,solver ?? new GradeOptimizationSolver(),
            policy ?? Policy,[],default);

    [Fact]
    public void SameGpaDifferentSkillsSwapHighGrade()
    {
        var p = Pair();
        var one = Run(p);
        var two = Run(p with { Courses = [Course(1,3,3,1),Course(2,3,3,2)] });
        Assert.True(one.IsOptimal && two.IsOptimal);
        Assert.Equal("A",one.Courses[1].SuggestedLetterGrade);
        Assert.Equal("A",two.Courses[0].SuggestedLetterGrade);
        Assert.Equal(one.PredictedGpa,two.PredictedGpa);
        Assert.True(one.TotalEstimatedEffort < one.BaselineEstimatedEffort);
    }

    [Theory]
    [InlineData(48,"A","B+","3.4457446809")]
    [InlineData(34,"A","B+","3.4010638298")]
    [InlineData(21,"A+","B+","3.4042553191")]
    [InlineData(43,"A","B","3.4031914894")]
    [InlineData(35,"A+","B","3.4095744681")]
    public void WholeCourseDistribution(int high,string upper,string lower,string expected)
    {
        var credits = new[]{1,2,3,4,5,1,2,3,4,5,1,2,3,4,5,3};
        var courses = credits.Select((n,i)=>Course(i+1,n,3,1+i%3)).ToArray();
        GradeScaleItem hi = upper=="A" ? A : new("A+",4,true,9);
        GradeScaleItem lo = lower=="B+" ? Plus : new("B",3,true,7);
        Level[] levels = high==48 ? [new(hi,48)] : [new(lo,48-high),new(hi,high)];
        var result = Run(new(courses,levels,new int[courses.Length],46,141.5m,94,3.40m));
        Assert.True(result.IsOptimal);
        Assert.Equal(decimal.Parse(expected,System.Globalization.CultureInfo.InvariantCulture),result.PredictedGpa!.Value,10);
        Assert.Equal(high,result.Courses.Where(c=>c.SuggestedLetterGrade==upper).Sum(c=>c.Credits));
        Assert.Equal(courses.Length,result.Courses.DistinctBy(c=>c.CourseId).Count());
    }

    [Fact]
    public void ImpossibleSplitAndExactGpaBoundary()
    {
        var p = Pair();
        Assert.Equal("INFEASIBLE",Run(p with { Levels=[new(Plus,2),new(A,4)] }).SolverStatus);
        Assert.False(Run(p with {Target=3.650001m}).IsFeasible);
        Assert.True(Run(p with {Target=3.65m}).IsFeasible);
        Assert.Equal("A",Run(p with { Courses=[p.Courses[0] with {Floor=3.8m},p.Courses[1]] }).Courses[0].SuggestedLetterGrade);
    }

    [Fact]
    public void CorrectsRetakeAndRejectsDuplicates()
    {
        var p = Pair() with {OriginalCredits=3,OriginalPoints=6};
        p.Courses[0]=p.Courses[0] with {SimulationCourseId=11,ReplacedGrade=2m};
        Assert.Equal(3.65m,Run(p).PredictedGpa);
        Assert.Null(OptimizationResultValidator.Validate(p,[0],null));
        Assert.Null(OptimizationResultValidator.Validate(p,[1,1],null));
        p.Courses[1]=p.Courses[1] with {SimulationCourseId=11};
        Assert.Null(OptimizationResultValidator.Validate(p,[1,0],null));
    }

    [Fact]
    public void NeutralMedianAndLimitedBlendNeverBecomeStudentGrades()
    {
        var rows = Enumerable.Range(1,5).Select(i=>Course(i,3,3,i)).ToArray();
        rows[3]=rows[3] with {CourseId=null,SimulationCourseId=-1,Affinity=null};
        rows[4]=rows[4] with {Affinity=rows[4].Affinity! with {ConfidenceLevel="LIMITED"}};
        var p = new Problem(rows,[new(Plus,9),new(A,6)],[1,1,0,0,0],0,0,15,3.5m);
        var costs = OptimizationCostCalculator.Build(p,Policy)!;
        Assert.Equal(1.6m,costs[3].Values[1]);
        Assert.Equal(2.8m,costs[4].Values[1]);
        var result = Run(p);
        Assert.True(result.IsFeasible);
        Assert.Null(result.Courses[3].ExpectedGrade);
        Assert.Null(result.Courses[3].EstimatedEffort);
        Assert.Equal("MEDIAN",result.Courses[3].CostSource);
        Assert.Equal("Chưa đủ dữ liệu",result.Courses[3].StrategyTag);
        Assert.Equal("BLENDED",result.Courses[4].CostSource);
    }

    [Theory]
    [InlineData("NO_DATA")]
    [InlineData("NO_MAPPING")]
    [InlineData("INSUFFICIENT_DATA")]
    [InlineData("LIMITED")]
    public void NoSamplesUsesValidatedBaseline(string status)
    {
        var p = Pair();
        var result = Run(p with {Courses=p.Courses.Select(c=>c with {
            Affinity=c.Affinity! with { ConfidenceLevel=status, IsColdStart=status=="LIMITED" }}).ToArray()});
        Assert.False(result.IsPersonalized);
        Assert.True(result.IsFeasible);
        Assert.Null(result.TotalEstimatedEffort);
        Assert.Equal("BASIC",result.SolverStatus);
    }

    [Fact]
    public void ZeroCostAvoidsDivision()
    {
        var result=Run(Pair() with {Courses=[Course(1,3,4),Course(2,3,4)]});
        Assert.Equal(0m,result.BaselineEstimatedEffort);
        Assert.Null(result.EffortReductionPercent);
    }

    private class Fake(string status) : IGradeOptimizationSolver
    {
        public Solution Solve(Problem p,CostRow[] costs,int milliseconds,CancellationToken token) =>
            status=="OFF" ? throw new DllNotFoundException() : new(status,status=="FEASIBLE" ? [1,0] : null);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("MODEL_INVALID")]
    [InlineData("FEASIBLE")]
    [InlineData("OFF")]
    public void FallbackNeverUsesMoreExpensiveSolution(string status)
    {
        var result = Run(Pair() with {Baseline=[0,1]},new Fake(status));
        Assert.True(result.IsFeasible);
        Assert.False(result.IsOptimal);
        Assert.False(result.IsPersonalized);
        Assert.Equal(result.BaselineEstimatedEffort,result.TotalEstimatedEffort);
    }

    [Fact]
    public void TimeoutAndCancellationAreNotInfeasible()
    {
        Assert.Equal("UNKNOWN",Run(Pair(),policy:new(TimeLimitMs:0)).SolverStatus);
        Assert.Throws<OperationCanceledException>(()=>GradeOptimizationService.Run(Pair(),new GradeOptimizationSolver(),
            Policy,[],new CancellationToken(true)));
    }

    [Fact]
    public async Task EightyCoursesConcurrentDeterministic()
    {
        var rows = Enumerable.Range(1,80).Select(i=>Course(i,3,3,1+i%3)).ToArray();
        var p = new Problem(rows,[new(Plus,120),new(A,120)],Enumerable.Range(0,80).Select(i=>i%2).ToArray(),0,0,240,3.5m);
        var results = await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Run(p))));
        Assert.All(results,r=>{
            Assert.True(r.IsOptimal);
            Assert.Equal(80,r.Courses.Count);
            Assert.Equal(results[0].Courses.Select(c=>c.SuggestedLetterGrade),r.Courses.Select(c=>c.SuggestedLetterGrade));
        });
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ExhaustiveIndependentOracle(int n)
    {
        var random = new Random(2026+n);
        for (int trial=0;trial<6;trial++)
        {
            var rows=Enumerable.Range(1,n).Select(i=>Course(i,random.Next(1,6),random.Next(20,41)/10m,
                random.Next(10,40)/10m)).ToArray();
            int total=rows.Sum(c=>c.Credits),high=rows.Take(n/2).Sum(c=>c.Credits);
            var p=new Problem(rows,[new(Plus,total-high),new(A,high)],
                Enumerable.Range(0,n).Select(i=>i<n/2?1:0).ToArray(),0,0,total,3.5m);
            decimal best=decimal.MaxValue;
            for (int mask=0;mask<(1<<n);mask++)
            {
                decimal cost=0;
                int quota=0;
                for(int i=0;i<n;i++)
                {
                    var a=rows[i].Affinity!;
                    bool upper=(mask & (1<<i))!=0;
                    if(upper) quota+=rows[i].Credits;
                    cost+=a.EffortCost!.Value*Math.Max(0m,(upper?3.8m:3.5m)-a.ExpectedGrade!.Value);
                }
                if(quota==high) best=Math.Min(best,cost);
            }
            var result=Run(p);
            Assert.True(result.IsOptimal);
            Assert.Equal(best,result.TotalEstimatedEffort);
        }
    }

    [Fact]
    public void EndpointUsesStudentIdentityOnly()
    {
        Assert.Equal(UserRoles.Student,Assert.Single(typeof(GradeOptimizationController)
            .GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>()).Roles);
        Assert.DoesNotContain(typeof(OptimizationRequest).GetProperties(),p=>p.Name=="StudentId");
    }

    [Fact]
    public void TiesPreservePrimaryAndFavorEvidenceThenVerified()
    {
        var rows = Enumerable.Range(1,5).Select(i=>Course(i,3)).ToArray();
        rows[0] = rows[0] with { Affinity=null };
        rows[1] = rows[1] with { Affinity=rows[1].Affinity! with {IsVerified=false} };
        var result = Run(new(rows,[new(Plus,6),new(A,9)],[1,1,1,0,0],0,0,15,3.5m));
        Assert.True(result.IsOptimal);
        Assert.Equal(result.BaselineEstimatedEffort,result.TotalEstimatedEffort);
        Assert.Equal(new[]{"B+","B+","A","A","A"},result.Courses.Select(c=>c.SuggestedLetterGrade));
    }

    [Fact]
    public void LimitedColdEvidenceIsDiscountedWhenThereIsANeutralReference()
    {
        var rows = Enumerable.Range(1,4).Select(i=>Course(i,3)).ToArray();
        rows[3] = rows[3] with { Affinity=rows[3].Affinity! with {IsColdStart=true,ConfidenceLevel="LIMITED"} };
        var p = new Problem(rows,[new(A,12)],[0,0,0,0],0,0,12,3.5m);
        Assert.Equal(.125m,OptimizationCostCalculator.Build(p,Policy)![3].PersonalWeight);
    }
}
