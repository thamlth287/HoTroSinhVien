using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Services.GradeOptimization;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class WhatIfTests
{
    static readonly Level[] Scale = [
        new(new("C",2,true,5),0),new(new("B",3,true,7),0),new(new("B+",3.5m,true,8),0),
        new(new("A",3.8m,true,8.5m),0),new(new("A+",4,true,9),0)];
    static Problem Make(params int[] credits) => new(credits.Select((c,i)=>
        new Subject(i+1,null,null,"Test"+i,c,1,"REQUIRED",2,null,null)).ToArray(),
        Scale,[],0,0,credits.Sum(),3m){Mode=DistributionMode.FREE_DISTRIBUTION};
    static WhatIfRequest Request(Problem p,params WhatIfLock[] locks)=>new(p.Target,p.Total,
        p.Courses.Select(c=>new Selection(c.CourseId,c.SimulationCourseId,"A+")).ToArray(),
        locks,"v","MIN_EFFORT");
    static CostRow[] Costs(Problem p)=>p.Courses.Select((_,i)=>new CostRow(
        Scale.Select(l=>(l.Grade.GradePoint-2)*(i+1)).ToArray(),"PERSONAL",1)).ToArray();
    static WhatIfResponse Run(Problem p,WhatIfRequest req,IGradeOptimizationSolver? solver=null,
        CancellationToken token=default)=>GradeWhatIfService.Run(p,req,Costs(p),
            solver??new GradeOptimizationSolver(),new(),token);

    [Fact]
    public void ExactBoundsAndAllLocked()
    {
        var p=Make(4,2,3,3,36) with {OriginalCredits=46,OriginalPoints=141.5m,Total=94,Target=3.4m};
        var req=Request(p,new WhatIfLock(3,null,"B+"),new(4,null,"B"));
        var result=Run(p,req);
        Assert.Equal(19.5m,result.Bounds!.LockedWeightedPoints);
        Assert.Equal(158.6m,result.Bounds.RequiredRemainingPoints);
        Assert.Equal(158.6m/42,result.RequiredAverageUnlocked);
        Assert.Equal(42,result.UnlockedCredits);
        Assert.Equal(2,result.LockedCourseCount);
        var all=Request(p,p.Courses.Select(c=>new WhatIfLock(c.CourseId,null,"A")).ToArray());
        var final=Run(p,all,new Fake("throw"));
        Assert.Equal("ALL_COURSES_LOCKED",final.BusinessStatus);
        Assert.True(final.IsFeasible);
        Assert.Null(final.RequiredAverageUnlocked);
        Assert.Equal(323.9m/94,final.NewGpa);
        Assert.Equal("SAFETY_MARGIN_UNREACHABLE",Run(p,all with {ScenarioType="SAFE"}).BusinessStatus);
        var four=Request(p,new WhatIfLock(1,null,"C")) with {ScenarioType="SAFE"};
        Assert.True(Run(p,four).IsFeasible);
        Assert.Equal(3.5m,Run(p,four with {SafetyMargin=.1m}).MissingWeightedPoints);
        var low=Run(p,Request(p,p.Courses.Take(4).Select(c=>new WhatIfLock(c.CourseId,null,"C")).ToArray()));
        Assert.Equal("GPA_UNREACHABLE",low.BusinessStatus);
        Assert.Equal(10.1m,low.MissingWeightedPoints);
        Assert.Equal(309.5m/94,low.MaxAchievableGpa);
    }

    [Theory]
    [InlineData(1,"F")]
    [InlineData(1,"NaN")]
    [InlineData(8,"A")]
    [InlineData(1,"C")]
    public void InvalidLock(int id,string letter)
    {
        var p=Make(3,3);
        p.Courses[0]=p.Courses[0] with {Floor=3};
        Assert.Equal("INVALID_LOCK",Run(p,Request(p,new WhatIfLock(id,null,letter))).BusinessStatus);
    }

    [Fact]
    public void NoMutationAndIdentity()
    {
        var p=Make(3,3);
        p.Courses[0]=p.Courses[0] with {CourseId=null,SimulationCourseId=-1};
        WhatIfLock l=new(null,-1,"B");
        var req=Request(p,l);
        Assert.Equal("INVALID_LOCK",Run(p,Request(p,l,l)).BusinessStatus);
        Assert.Equal("INVALID_LOCK",Run(p,Request(p,new WhatIfLock(1,null,"A"))).BusinessStatus);
        Assert.Equal("B",Run(p,req).Courses[0].NewLetterGrade);
        var reset=Run(p,req with {LockedGrades=[]},new Fake("throw"));
        Assert.Equal("ORIGINAL_PLAN",reset.BusinessStatus);
        Assert.All(reset.Courses,c=>Assert.Equal("A+",c.NewLetterGrade));
        Assert.All(req.Courses,c=>Assert.Equal("A+",c.BaselineLetter));
        Assert.Null(p.WhatIfLocks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Replacement(int old)
    {
        var p=Make(3,3) with {OriginalCredits=3,OriginalPoints=3*old,Total=6};
        p.Courses[0]=p.Courses[0] with {SimulationCourseId=45,ReplacedGrade=old};
        var r=Run(p,Request(p,new WhatIfLock(1,45,"B")));
        Assert.Equal(0,r.Bounds!.KnownCredits);
        Assert.Equal(0,r.Bounds.KnownWeightedPoints);
        Assert.Equal(3,r.NewGpa);
    }

    [Fact]
    public void FixedQuotasAndWholeSubjects()
    {
        var p=Make(2,3,3);
        var req=Request(p,new WhatIfLock(2,null,"A")) with {ScenarioType="FIXED_DISTRIBUTION",
            GradeDistribution=[new("A",2),new("B+",6)]};
        for(int i=0;i<3;i++) req.Courses[i]=req.Courses[i] with {BaselineLetter=i==0?"A":"B+"};
        Assert.Equal("DISTRIBUTION_CONFLICT",Run(p,req).BusinessStatus);
        Assert.Equal("DISTRIBUTION_CONFLICT",Run(p,req with {LockedGrades=[new(1,null,"C")]}).BusinessStatus);
        var indivisible=Run(p,req with {LockedGrades=[new(1,null,"B+")]});
        Assert.Equal("DISTRIBUTION_CONFLICT",indivisible.BusinessStatus);
        Assert.Equal("INFEASIBLE",indivisible.SolverStatus);
        Assert.True(Run(p,req with {AdjustmentMode="REBALANCE"}).IsFeasible);
        Assert.Throws<BusinessRuleException>(()=>Run(p,req with {GradeDistribution=[]}));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ExhaustiveWithLocks(int n)
    {
        var p=Make(Enumerable.Range(1,n).Select(i=>1+i%3).ToArray());
        var r=Run(p,Request(p,new WhatIfLock(1,null,"B+")));
        decimal best=decimal.MaxValue;
        void Visit(int i,decimal weighted,decimal cost)
        {
            if(i==n) {
                if(weighted>=p.Total*3) best=Math.Min(best,cost);
                return;
            }
            foreach(decimal grade in new[]{2m,3m,3.5m,3.8m,4m})
                Visit(i+1,weighted+p.Courses[i].Credits*grade,cost+(grade-2)*(i+1));
        }
        Visit(1,3.5m*p.Courses[0].Credits,1.5m);
        Assert.True(r.IsOptimal);
        Assert.Equal(best,r.NewEstimatedEffort);
        Assert.Equal("B+",r.Courses[0].NewLetterGrade);
    }

    [Fact]
    public void NoEvidencePreservesUnlockedSubjects()
    {
        var p=Make(2,3,4);
        var req=Request(p,new WhatIfLock(1,null,"B")) with {ScenarioType="IMPROVE_WEAKNESS"};
        var r=GradeWhatIfService.Run(p,req,null,new GradeOptimizationSolver(),new(),default);
        Assert.Equal("NO_IMPROVEMENT",r.BusinessStatus);
        Assert.Null(r.NewEstimatedEffort);
        Assert.Equal(2,r.UnchangedCourseCount);
    }
    sealed class Fake(string status): IGradeOptimizationSolver
    {
        public Solution Solve(Problem p,CostRow[] costs,int ms,CancellationToken token) =>
            status=="throw"?throw new DllNotFoundException():new(status,status=="OPTIMAL"?[4,4]:null);
    }
    [Theory]
    [InlineData("UNKNOWN","UNKNOWN")]
    [InlineData("throw","UNAVAILABLE")]
    [InlineData("OPTIMAL","MODEL_INVALID")]
    public void FailedOrInvalidSolve(string status,string expected)
    {
        var p=Make(3,3);
        var req=Request(p,new WhatIfLock(1,null,"B"));
        var r=Run(p,req,new Fake(status));
        Assert.False(r.IsFeasible);
        Assert.Equal(expected,r.BusinessStatus);
        Assert.Throws<OperationCanceledException>(()=>Run(p,req,token:new CancellationToken(true)));
    }
}
