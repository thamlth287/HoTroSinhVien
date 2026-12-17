using HoTroSinhVien.Dtos.AcademicIntelligence;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.Extensions.Configuration;
using Xunit.Abstractions;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class OllamaLiveTests(ITestOutputHelper output)
{
    private sealed class LocalModelAttribute : FactAttribute
    {
        public LocalModelAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FR13_TEST_MODEL")))
                Skip = "Đặt FR13_TEST_MODEL để chạy với Ollama cục bộ.";
        }
    }

    [LocalModel]
    public async Task StreamsAdviceForSyntheticPlan()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Ollama:Model"] = Environment.GetEnvironmentVariable("FR13_TEST_MODEL");
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseProxy=false, UseCookies=false })
            { BaseAddress=new Uri("http://127.0.0.1:11434/") };
        var service = new StrategyReportService(http,config,null!,null!,null!);
        var profile = new SkillProfile(3.4m,6,18,18,6,0,1,false,[],[new(1,"Lập trình",85,3,"UP")],
            [],[],[],new(false,0));
        var plan = new OptimizationPlan {
            TargetGpa=3.4m, EffectiveTargetGpa=3.4m, PredictedGpa=3.425m, TotalGpaCredits=24,
            WeightSource="VERIFIED_ONLY", Details=[
                new(){CourseNameSnapshot="Môn thử 1",Credits=3,StrategyTag="Gánh điểm",
                    SuggestedGradeLetter="A+",SuggestedGrade4=4,ExpectedGrade=3.7m,AffinityScore=.9m},
                new(){CourseNameSnapshot="Môn thử 2",Credits=3,StrategyTag="Phòng thủ",
                    SuggestedGradeLetter="B",SuggestedGrade4=3,ExpectedGrade=2.5m,AffinityScore=.4m}
            ]
        };
        var report = StrategyReportService.Build(plan,profile,[]);
        var parts = new List<string>();
        var complete = await service.Write(report,part=>{parts.Add(part);return Task.CompletedTask;},default);
        output.WriteLine(string.Concat(parts));
        Assert.True(complete,"Ollama chưa trả lời đầy đủ. Kiểm tra dịch vụ, tên mô hình và thời gian chờ 90 giây.");
        Assert.Equal(report.Text,parts.First());
        Assert.False(string.IsNullOrWhiteSpace(string.Concat(parts.Skip(2))));
    }
}
