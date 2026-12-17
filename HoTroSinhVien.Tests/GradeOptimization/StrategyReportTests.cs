using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class StrategyReportTests
{
    private static CourseAffinity Elective(string name, decimal score, bool verified) =>
        new(new(43210, "private-code", name, 3, 5, "ELECTIVE"), score, .8m, 1m, 3.2m, "B", 1m,
            "SUFFICIENT", false, verified, [], [], [], []);

    [Fact]
    public void OnlyVerifiedElectivesAndAnonymousModelInput()
    {
        var plan = new OptimizationPlan { StudentId="private-id", Description="private-note",
            WeightSource="VERIFIED_ONLY", Details=[new() { CourseNameSnapshot="private-course",
                StrategyTag="private-tag", SuggestedGradeLetter="private-grade", SuggestedGrade4=4, Credits=3 }] };
        var profile = new SkillProfile(3,5,15,15,5,0,1,false,[],[new(1,"private-skill",90,5,"UP")],
            [],[],[],new(false,0));
        var report = StrategyReportService.Build(plan,profile,
            [Elective("private-low",.7m,true), Elective("private-best",.9m,true), Elective("private-unverified",1,false)]);
        Assert.Contains("private-best",report.Text);
        Assert.DoesNotContain("private-unverified",report.Text);
        Assert.DoesNotContain("private",report.ModelInput);
        Assert.DoesNotContain("43210",report.ModelInput);
        Assert.Contains("M1",report.ModelInput);
    }

    private sealed class Stub(string lines) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Assert.Equal("/api/generate",request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage { Content=new StringContent(lines) });
        }
    }

    [Theory]
    [InlineData("{\"response\":\"hai\",\"done\":true}", "hai")]
    [InlineData("{\"response\":\"hai\",\"done\":true,\"done_reason\":\"stop\"}", "hai")]
    [InlineData("{\"response\":\"hai\",\"done\":true,\"done_reason\":\"length\"}", "Không nhận được")]
    [InlineData("{", "Không nhận được")]
    [InlineData("", "Không nhận được")]
    [InlineData("{\"error\":\"private\"}", "Không nhận được")]
    public async Task StreamsTextAndDetectsIncompleteResponses(string last,string expected)
    {
        using var http = new HttpClient(new Stub("{\"response\":\"một\",\"done\":false}\n"+last))
            { BaseAddress=new Uri("http://127.0.0.1:11434/") };
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Ollama:Model"]="test";
        var service = new StrategyReportService(http,config,null!,null!,null!);
        var parts = new List<string>();
        var complete=await service.Write(new("facts","{}"),part=>{parts.Add(part);return Task.CompletedTask;},default);
        Assert.Equal(expected=="hai",complete);
        Assert.Equal("facts",parts.First());
        Assert.Contains("một",parts);
        Assert.Contains(expected,parts.Last());
        Assert.DoesNotContain("private",string.Concat(parts));
    }

    [Fact]
    public async Task NoModelKeepsFactsWithoutCallingOllama()
    {
        var service = new StrategyReportService(null!,new ConfigurationBuilder().Build(),null!,null!,null!);
        var parts = new List<string>();
        Assert.False(await service.Write(new("facts","{}"),part=>{parts.Add(part);return Task.CompletedTask;},default));
        Assert.Equal("facts",parts.First());
        Assert.Contains("Chưa cấu hình",parts.Last());
    }

    [Fact]
    public void ExplainsOnlyAssignedRolesAndDoesNotInventElectives()
    {
        var profile = new SkillProfile(3,5,15,15,5,0,1,false,[],[],[],[],[],new(false,0));
        var plan = new OptimizationPlan { Details=[
            new(){Credits=4,StrategyTag="Gánh điểm",SuggestedGrade4=4,ExpectedGrade=3.5m},
            new(){Credits=3,StrategyTag="Phòng thủ",IsLocked=true},
            new(){Credits=2,StrategyTag="LOCKED",IsLocked=true}] };
        var report=StrategyReportService.Build(plan,profile,[Elective("Không chọn",1,true) with { ConfidenceLevel="LIMITED" }]);
        Assert.Contains("Gánh điểm · M1 (4 TC)",report.Text);
        Assert.Contains("Phòng thủ · M2 (3 TC)",report.Text);
        Assert.Contains("Chưa đủ dữ liệu để đề xuất",report.Text);
        Assert.DoesNotContain("Không chọn",report.Text);
    }
}
