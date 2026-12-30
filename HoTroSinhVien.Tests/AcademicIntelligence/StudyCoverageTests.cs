using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Services.AcademicIntelligence;
using Xunit;

namespace HoTroSinhVien.Tests.AcademicIntelligence;

public class StudyCoverageTests
{
    [Theory]
    [InlineData(15,50,29,100,true)]
    [InlineData(14,50,30,100,true)]
    [InlineData(14,50,29,100,false)]
    [InlineData(0,0,0,0,false)]
    [InlineData(3,11,0,0,false)]
    public void UsesEitherThresholdWithoutRounding(int n,int total,int credits,int required,bool ready)
    {
        var coverage = new StudyCoverage(n,total,credits,required,false,"");
        Assert.Equal(ready,coverage.Ready);
        var profile = SkillScoreCalculator.Calculate(null, [], [],
            new Dictionary<int,List<SkillWeight>>(), new Dictionary<int,HoTroSinhVien.Entities.Semester>(),
            3m, coverage:coverage);
        Assert.Equal(!ready,profile.IsColdStart);
        Assert.Equal(0,profile.SpecializedCredits);
    }

    private static ProgressCourseItem Course(int id,string status,decimal? grade) =>
        new(id,null,"M"+id,3,null,status,null,grade,null,null,true,id);

    [Fact]
    public void SkipsPendingOutsideAndDuplicateResultsAndCapsElectives()
    {
        var fail = Course(1,"FAILED",0m);
        var pending = Course(2,"IN_PROGRESS",null);
        var group = new ProgressGroupItem(1,"Chọn một",null,3,6,true,
            [Course(3,"PASSED",4m),Course(4,"PASSED",3m)]);
        var plan = new ProgressResponse(1,"Demo",null,false,new(9,3,3,2,0,1,0,1,1),
            [new(1,[fail,pending],[group])],[Course(5,"PASSED",4m)]);
        var coverage=StudyCoverageCalculator.Calculate(plan);
        Assert.Equal(2,coverage.GradedCourses);
        Assert.Equal(3,coverage.TotalCourses);
        Assert.Equal(6,coverage.GradedCredits);
        Assert.Contains("M1",coverage.Overview);
        Assert.Contains("M3",coverage.Overview);
        Assert.True(coverage.EstimatedCourseCount);
        var repeated = plan with { Semesters = [new(1,[fail,fail],[])] };
        Assert.Equal(1,StudyCoverageCalculator.Calculate(repeated).GradedCourses);
    }
}
