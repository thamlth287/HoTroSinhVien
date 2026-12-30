using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Services.GradeOptimization;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class GradeImprovementTests
{
    static Subject Course(int id,int credits) => new(id,null,null,"Course "+id,credits,null,"REQUIRED",2,null,null);
    static Problem Input() => new([Course(1,2), Course(2,2)],
        [new(new("C",2,true,5),0),new(new("B",3,true,7),0),new(new("A+",4,true,9),0)],[],6,12,10,2.8m)
        {Mode=DistributionMode.FREE_DISTRIBUTION,WhatIfLocks=[0,-1],
         GoalRows=[new(10,12,"CS","Course 3",4,"PASSED",1,true,"1")]};

    [Fact]
    public void OnlyExactOfficialSourceCanBeSimulated()
    {
        var row=new GpaCourseResult {CourseId=3,StudentCourseId=12,CourseName="Course 3",Credits=4,
            Grade4=1,LetterGrade="D",IsOfficial=true,IncludeInGpa=true,Status="PASSED",Attempts=2};
        string State()=>ImprovementCandidateBuilder.Classify(row,Input(),new()).EligibilityStatus;
        Assert.Equal("NEEDS_VERIFICATION",State());
        Assert.Equal("INELIGIBLE",ImprovementCandidateBuilder.Classify(row,Input(),new(ExcludedCourseIds:[3])).EligibilityStatus);
        foreach (var letter in new[]{"D+","C","B","A"})
        {
            row.LetterGrade=letter;
            Assert.Equal("INELIGIBLE",State());
        }
        row.LetterGrade="D";
        row.Credits=3;
        Assert.Equal("INELIGIBLE",State());
        row.Credits=4;
        row.CourseId=1;
        Assert.Equal("ALREADY_IN_PLAN",State());
        row.CourseId=3;
        row.Status="FAILED";
        Assert.Equal("REQUIRED_RETAKE",State());
        row.WaitingForExam=true;
        Assert.Equal("INELIGIBLE",State());
        row.WaitingForExam=false;
        row.IncludeInGpa=false;
        Assert.Equal("INELIGIBLE",State());
    }

    [Fact]
    public void OnlyTheDifferenceChangesGpa()
    {
        var gain=ImprovementCandidateBuilder.Gain(4,2,3.8m)+ImprovementCandidateBuilder.Gain(3,2.4m,3.8m);
        Assert.Equal(11.4m,gain);
        Assert.Equal(3.4138297872m,decimal.Round((141.5m+24+144+gain)/94,10));
    }

    [Theory]
    [InlineData("MIN_COURSES")]
    [InlineData("MIN_CREDITS")]
    [InlineData("MIN_TOTAL_EFFORT")]
    public void CompareAllAssignments(string strategy)
    {
        RetakeOption[] candidates=[new(Course(3,4),2,4,12),new(Course(4,1),2,4,13),new(Course(5,1),2,4,14)];
        CostRow[] costs=[new([1,2,3],"test",1),new([1,2,6],"test",1),new([1,2,3],"test",1),
                         new([1,2,4],"test",1),new([1,2,4],"test",1)];
        var p=Input() with {Retakes=new(candidates,strategy,3,6,true)};
        (decimal,decimal,decimal,int) Key(int[] a)
        {
            int n=a.Skip(2).Count(x=>x>=0),tc=n+(a[2]>=0?3:0);
            decimal price=a.Select((g,i)=>g<0?0:costs[i].Values[g]).Sum();
            int rank=a.Sum(x=>x+1);
            return strategy switch {
                "MIN_COURSES" => (n,tc,price,rank),
                "MIN_CREDITS" => (tc,n,price,rank),
                _ => (price,0,0,rank)
            };
        }
        int[] choices=[-1,1,2];
        var feasible=(from g in Enumerable.Range(0,3)
                      from a in choices from b in choices from c in choices
                      where 12+4+2*(2+g)+4*Math.Max(0,a)+Math.Max(0,b)+Math.Max(0,c)>=28
                      select new[]{0,g,a,b,c}).ToArray();
        var s=new GradeOptimizationSolver().Solve(p,costs,3000,default);
        Assert.Equal("OPTIMAL",s.Status);
        Assert.Contains(feasible,x=>x.SequenceEqual(s.Assignment!));
        Assert.Equal(feasible.Select(Key).Min(),Key(s.Assignment!));
    }
}
