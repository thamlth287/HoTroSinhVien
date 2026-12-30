using HoTroSinhVien.Common;
using HoTroSinhVien.Controllers;
using HoTroSinhVien.Data.Configurations;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Grades;
using Microsoft.AspNetCore.Authorization;

namespace HoTroSinhVien.Tests.AcademicIntelligence;

public class SkillAnalysisTests
{
    private static GpaCourseResult Grade(int id, decimal value, int credits = 3, int term = 1) => new()
    {
        CourseId = id, StudentCourseId = id, CourseName = $"M{id}", SemesterId = term,
        IncludeInGpa = true, Grade4 = value, Credits = credits, IsOfficial = true,
        Status = value == 0 ? "FAILED" : "PASSED"
    };

    private static SkillWeight Weight(int id, decimal value = 1m, bool verified = true) =>
        new(id, value, "test", verified);

    private static SkillProfile Analyze(GpaCourseResult[] rows, Dictionary<int, List<SkillWeight>> matrix,
        bool proposals = false) => SkillScoreCalculator.Calculate(null, rows, SkillConfiguration.InitialSkills(),
        matrix, new Dictionary<int, Semester>
        {
            [1] = new() { SemesterId = 1, Name = "Later", StartDate = new(2026,1,1) },
            [2] = new() { SemesterId = 2, Name = "Earlier", StartDate = new(2025,1,1) }
        }, 3m, proposals);

    [Fact]
    public void NormalizesAndCombinesCreditsAndWeights()
    {
        Assert.Equal(.75m, SkillScoreCalculator.Normalize(3m));
        var p = Analyze([Grade(1,4,4), Grade(2,2,3)], new()
        {
            [1] = [Weight(1,.5m), Weight(2,.5m)], [2] = [Weight(1)]
        });
        Assert.Equal(70m, p.Skills[0].Score100);
        Assert.Equal(5m, p.Skills[0].WeightedCredits);
        Assert.Equal(100m, p.Skills[1].Score100);
        Assert.Equal(7, p.SpecializedCredits);
        Assert.Null(p.Skills[2].Score100);
        Assert.Equal("NO_DATA", p.Skills[2].Status);
    }

    [Fact]
    public void EmptyOrUnmappedTranscript()
    {
        var empty = Analyze([], new());
        Assert.Null(empty.CoverageRate);
        Assert.True(empty.IsColdStart);
        var p = Analyze([Grade(1,3)],new());
        Assert.Equal(0m,p.CoverageRate);
        Assert.Single(p.UnmappedCourses);
        Assert.Empty(p.TopStrengths);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.5")]
    [InlineData("1.1")]
    [InlineData("0.999999")]
    public void RejectsInvalidMatrix(string weight)
    {
        Assert.False(CourseSkillMappingService.Valid([Weight(1, decimal.Parse(weight, System.Globalization.CultureInfo.InvariantCulture))]));
        Assert.False(CourseSkillMappingService.Valid([Weight(1,.5m),Weight(1,.5m)]));
    }

    [Theory]
    [InlineData(14,true)]
    [InlineData(15,false)]
    public void ColdStartUsesDistinctTechnicalCredits(int credits, bool cold)
    {
        var p = Analyze([Grade(1,4,credits),Grade(2,3,4)],new()
        {
            [1]=[Weight(1,.5m),Weight(2,.5m)], [2]=[Weight(12)]
        });
        Assert.Equal(credits,p.SpecializedCredits);
        Assert.Equal(cold,p.IsColdStart);
    }

    [Fact]
    public void ExcludesPendingUnofficialAndGeneralEducationButCountsFailure()
    {
        var pending=Grade(2,4);
        pending.Status="PENDING";
        var manual=Grade(3,4);
        manual.IsOfficial=false;
        var general=Grade(4,4);
        general.CourseName="Triết học Mác – Lênin";
        var p=Analyze([Grade(1,0), pending, manual, general],new(){[1]=[Weight(1)]});
        Assert.Equal(1,p.AnalyzedCourseCount);
        Assert.Equal(0m,p.Skills[0].Score100);
        Assert.Empty(p.UnmappedCourses);
        Assert.Equal("INSUFFICIENT_DATA",p.Skills[0].Trend.Direction);
    }

    [Fact]
    public void UnverifiedRowsAreOnlyIncludedInPreview()
    {
        Dictionary<int,List<SkillWeight>> matrix = new(){[1]=[Weight(1,1,false)]};
        Assert.Null(Analyze([Grade(1,4)],matrix).Skills[0].Score100);
        var preview=Analyze([Grade(1,4)],matrix,true);
        Assert.False(preview.Skills[0].IsVerified);
        Assert.Equal(100m,preview.Skills[0].Score100);
    }

    [Fact]
    public void RanksOnlySufficientGroupsAndKeepsListsDisjoint()
    {
        int[] ids = [1,2,4,5,6];
        var rows=Enumerable.Range(1,10).Select(i=>Grade(i,4m-(i-1)/2*.5m)).ToArray();
        var matrix=rows.ToDictionary(c=>c.CourseId!.Value,
            c=>new List<SkillWeight>{Weight(ids[(c.CourseId!.Value-1)/2])});
        var profile=Analyze(rows,matrix);
        Assert.Equal([1,2,4],profile.TopStrengths.Select(s=>s.SkillId));
        Assert.Equal([6,5],profile.ImprovementAreas.Select(s=>s.SkillId));
        foreach(var row in rows) row.Credits=1;
        Assert.Empty(Analyze(rows,matrix).ImprovementAreas);
    }

    [Theory]
    [InlineData(4,2,"IMPROVING")]
    [InlineData(2,4,"DECLINING")]
    [InlineData(3,3,"STABLE")]
    public void UsesSemesterDates(int later,int earlier,string direction)
    {
        var p=Analyze([Grade(1,later),Grade(2,earlier,3,2)],new(){[1]=[Weight(1)],[2]=[Weight(1)]});
        Assert.Equal(direction,p.Skills[0].Trend.Direction);
        Assert.Equal((later-earlier)*25m,p.Skills[0].Trend.Change);
        Assert.Equal("Earlier",p.Skills[0].Trend.Terms.First().Semester);
    }

    [Fact]
    public void OnlyStudentRoleAndNoClientStudentId()
    {
        var type=typeof(AcademicIntelligenceController);
        var auth=Assert.Single(type.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>());
        Assert.Equal(UserRoles.Student,auth.Roles);
        Assert.All(type.GetMethods().Where(m=>m.DeclaringType==type),m=>
            Assert.DoesNotContain(m.GetParameters(),p=>p.ParameterType==typeof(string)));
    }

    [Fact]
    public void ProposedCsvMatchesCatalogAndSumsExactly()
    {
        var codes=SkillConfiguration.InitialSkills().Select(s=>s.SkillCode).ToHashSet();
        var rows=CourseSkillMappingService.ReadProposals();
        Assert.NotEmpty(rows);
        foreach(var group in rows.GroupBy(r=>r.CourseId))
        {
            Assert.Equal(1m,group.Sum(r=>r.Weight));
            Assert.Equal(group.Count(),group.DistinctBy(r=>r.SkillCode).Count());
            Assert.All(group,r=>Assert.True(codes.Contains(r.SkillCode) && r.Weight>0));
        }
    }

    private record Attempt(long Id, DateOnly SemesterStart) : CourseAttemptRules.IAttempt
    {
        public string SemesterName => SemesterStart.ToString();
        public DateTime UpdatedAt => DateTime.MinValue;
        public string Code => "";
        public string CourseName => "Same course";
    }

    [Fact]
    public void RetakeUsesLatestAttemptOnce()
    {
        var attempts=CourseAttemptRules.SelectLatest(new[]{new Attempt(1,new(2025,1,1)),new Attempt(2,new(2026,1,1))});
        var result=Analyze(attempts.Select(x=>Grade(1,x.Attempt.Id==2 ? 4 : 2)).ToArray(),new(){[1]=[Weight(1)]});
        Assert.Equal(100m,result.Skills[0].Score100);
        Assert.Equal(3,result.SpecializedCredits);
    }
}
