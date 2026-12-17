using HoTroSinhVien.Common;
using HoTroSinhVien.Controllers;
using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.AcademicIntelligence;
using Microsoft.AspNetCore.Authorization;
using static HoTroSinhVien.Services.AcademicIntelligence.CourseAffinityCalculator;

namespace HoTroSinhVien.Tests.AcademicIntelligence;

public class CourseAffinityTests
{
    static SkillWeight W(int i, decimal w = 1, bool verified = true) => new(i, w, "test", verified);
    static SkillProfile Profile(params decimal?[] scores)
    {
        var skills = scores.Select((s, i) => new SkillResult(i+10, $"S{i}", $"Skill{i}", s*100, s*4,
            s.HasValue ? 2 : 0, 6, 3, "SUFFICIENT", true, new(i+10, "STABLE", 0, []),
            s.HasValue ? [new(1,"M1","One","T",3,3,.5m,1.5m,0,"test",true),
                new(2,"M2","Two","T",3,3,.5m,1.5m,0,"test",true)] : [])).ToList();
        return new(3.08m,2,6,6,2,0,100,false,skills,[],[],[],[],new(false,0));
    }
    static CourseAffinity Run(SkillProfile profile, SkillWeight[]? weights, bool preview = false) =>
        Evaluate(new(90,"X","Target",3,2,"REQUIRED"),profile,weights,
            [new() {LetterGrade="A",GradePoint=3.8m,MinScore=8.5m,IsPassed=true},
             new() {LetterGrade="B",GradePoint=3,MinScore=7,IsPassed=true},
             new() {LetterGrade="F",GradePoint=0}],preview,new());

    [Fact]
    public void CosineHandlesEmptyOrthogonalAndZero()
    {
        Assert.Null(Cosine([]));
        Assert.Null(Cosine([(0,1)]));
        Assert.Null(Cosine([(1,0)]));
        Assert.Equal(0m,Cosine([(0,1),(1,0)]));
        Assert.Equal(1m,Cosine([(.5m,.5m),(.5m,.5m)]));
    }

    [Fact]
    public void SameDirectionDoesNotImplyHighGrade()
    {
        var r = Run(Profile(.1m),[W(10)]);
        Assert.Equal(1m,r.AffinityScore);
        Assert.Equal(.4m,r.ExpectedGrade);
        Assert.Equal("F",r.ExpectedLetterGrade);
    }

    [Fact]
    public void IndependentExampleAndReorderedWeights()
    {
        var p = Profile(.8094m,.8364m,.7138m);
        var r = Run(p,[W(12,.2m),W(10,.5m),W(11,.3m)]);
        Assert.Equal(.79838m,r.SkillFitScore);
        Assert.Equal(3.19352m,r.ExpectedGrade);
        Assert.Equal("B",r.ExpectedLetterGrade);
        Assert.Equal(2,r.EvidenceCount);
        Assert.Equal(6,r.EvidenceCredits);
        Assert.True(r.CanPersonalize);
        Assert.Equal(3.08m,p.CurrentGpa);
        Assert.Equal(2,r.GradeEffortOptions.Count);
        Assert.Equal(.60648m,r.GradeEffortOptions[0].RequiredImprovement);
        Assert.Equal(.60648m/(.2m+r.AffinityScore!.Value),r.GradeEffortOptions[0].EstimatedEffort!.Value,12);
        Assert.Equal(0m,r.GradeEffortOptions[1].EstimatedEffort);
        p.Skills.Reverse();
        Assert.Equal(r.AffinityScore,Run(p,[W(10,.5m),W(11,.3m),W(12,.2m)]).AffinityScore);
    }

    [Theory]
    [InlineData(0,"NO_DATA")]
    [InlineData(50,"INSUFFICIENT_DATA")]
    [InlineData(70,"SUFFICIENT")]
    [InlineData(100,"SUFFICIENT")]
    public void MissingDimensions(int coverage,string state)
    {
        var fraction = coverage/100m;
        var r = Run(Profile(1,null),coverage switch {
            0 => [W(11)],100 => [W(10)],_ => [W(10,fraction),W(11,1-fraction)] });
        Assert.Equal(fraction,r.SkillCoverage);
        Assert.Equal(state,r.ConfidenceLevel);
        Assert.Equal(coverage == 0 ? null : (decimal?)1,r.SkillFitScore);
        Assert.Equal(coverage < 70 ? null : (decimal?)4,r.ExpectedGrade);
        if (coverage < 70) Assert.All(r.GradeEffortOptions,g=>Assert.Null(g.EstimatedEffort));
    }

    [Fact]
    public void ZeroIsAnObservation()
    {
        var r = Run(Profile(0),[W(10)]);
        Assert.Equal(0m,r.ExpectedGrade);
        Assert.Null(r.AffinityScore);
        Assert.Null(r.EffortCost);
        Assert.Equal(1m,r.SkillCoverage);
    }

    [Fact]
    public void MappingAndVerification()
    {
        var p = Profile(.8m,.6m);
        foreach (var w in new SkillWeight[]?[]{ null, [], [W(10,.2m)], [W(10,.5m),W(10,.5m)],
            [W(88)], [W(10,1,false)], [W(10,.5m),W(11,.5m,false)] })
        {
            var r = Run(p,w);
            Assert.Equal("NO_MAPPING",r.ConfidenceLevel);
            Assert.Null(r.SkillCoverage);
            Assert.Null(r.ExpectedGrade);
        }
        var preview = Run(p,[W(10,1,false)],true);
        Assert.False(preview.IsVerified);
        Assert.False(preview.CanPersonalize);
        Assert.Equal(3.2m,preview.ExpectedGrade);
        Assert.Equal("LIMITED",Run(p with { IsColdStart=true },[W(10)]).ConfidenceLevel);
    }

    [Fact]
    public void StudentRoleAndNoIdentityParameter()
    {
        var type = typeof(CourseAffinityController);
        Assert.Equal(UserRoles.Student,Assert.Single(type.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>()).Roles);
        Assert.Single(typeof(AffinityRequest).GetProperties());
        Assert.All(type.GetMethods().Where(m=>m.DeclaringType==type),
            m=>Assert.DoesNotContain(m.GetParameters(),p=>p.ParameterType==typeof(string)));
    }
    [Fact]
    public void BacktestUsesOnlyEarlierOfficialAttemptsAndPairsTheBaseline()
    {
        static AffinityBacktest.Observation Row(int id, int term, decimal grade, bool official = true) =>
            new(new() { CourseId = id, CourseName = $"M{id}", StudentCourseId = term*10+id,
                SemesterId = term, Credits = 3, Grade4 = grade, IncludeInGpa = true,
                IsOfficial = official, Status = "PASSED" }, DateTime.MinValue);
        var terms = Enumerable.Range(1,3).ToDictionary(i => i, i => new Semester {
            SemesterId = i, Name = $"T{i}", StartDate = new(2020+i,1,1) });
        var matrix = Enumerable.Range(1,4).ToDictionary(i => i, i => new List<SkillWeight> { W(10) });
        var rows = AffinityBacktest.Run([Row(1,1,2),Row(2,2,3),Row(3,2,4),Row(1,3,4),Row(4,1,4,false)],
            terms,[new Skill { SkillId=10, SkillCode="SYSTEM", IsActive=true }],matrix,[],false,new());
        Assert.Null(rows[0].Expected);
        Assert.Equal(2m,rows[1].Expected);
        Assert.Equal(2m,rows[2].PriorGpa);
        Assert.Equal(3.5m,rows[3].Expected);
        var metrics = AffinityBacktest.Summarize(rows);
        Assert.Equal(.75m,metrics.Coverage);
        Assert.Equal(3.5m/3,metrics.Mae);
        Assert.Equal(Math.Sqrt(5.25/3),metrics.Rmse!.Value,10);
        Assert.Null(AffinityBacktest.Summarize([]).Mae);
    }
}
