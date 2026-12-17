using HoTroSinhVien.Common;
using HoTroSinhVien.Controllers;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.GradeOptimization;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.GradeOptimization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using HoTroSinhVien.Exceptions;
using System.Text.Json;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class OptimizationPlanTests
{
    private sealed class Clock : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    }

    [Fact]
    public void PreviewIsPrivateImmutableAndExpiresAfterFifteenMinutes()
    {
        var clock=new Clock();
        using var cache=new MemoryCache(new MemoryCacheOptions { Clock=clock });
        var service=new OptimizationPlanService(null!,cache,null!,new ConfigurationBuilder().Build());
        var plan=new OptimizationPlan { StudentId="test",RequestId=Guid.NewGuid(),SolverStatus="OPTIMAL",
            TotalGpaCredits=4,PredictedGpa=4,Details=[new(){Credits=4,SuggestedGrade4=4}] };
        var ticket=service.Prepare(plan,new{})!.Ticket;
        Assert.Throws<ConflictException>(()=>service.Preview("other",ticket));
        service.Preview("test",ticket).Details.Clear();
        clock.UtcNow=clock.UtcNow.AddMinutes(14);
        Assert.Single(service.Preview("test",ticket).Details);
        clock.UtcNow=clock.UtcNow.AddMinutes(1);
        Assert.Throws<ConflictException>(()=>service.Preview("test",ticket));
    }

    private static OptimizationPlanDetail Subject()=>new()
        {CourseId=1,Credits=4,SuggestedGrade4=3.8m,OriginalGrade4=2m,StudentCourseId=10,IsImprovement=true};
    private static GpaCourseResult Result(long id,decimal grade)=>new()
        {CourseId=1,Credits=4,StudentCourseId=id,Grade4=grade,Attempts=2,IncludeInGpa=true,IsOfficial=true,Status="PASSED"};

    [Theory]
    [InlineData(10,2,"NOT_STARTED")]
    [InlineData(10,4,"NEEDS_REVIEW")]
    [InlineData(11,3.8,"ACHIEVED")]
    [InlineData(8,4,"EXCEEDED")]
    [InlineData(11,4,"EXCEEDED")]
    [InlineData(11,3,"BELOW_TARGET")]
    public void DistinguishesOldAttempt(long attempt,decimal grade,string expected)=>
        Assert.Equal(expected,OptimizationPlanService.Classify(Subject(),Result(attempt,grade)));

    [Fact]
    public void NoNameGuessForDraftOrMismatchedCredits()
    {
        var course=Subject();
        course.IsImprovement=false;
        Assert.Equal("NOT_STARTED",OptimizationPlanService.Classify(course,null));
        course.Credits=3;
        Assert.Equal("NEEDS_REVIEW",OptimizationPlanService.Classify(course,Result(11,4)));
        course.CourseId=null;
        course.SimulationCourseId=-1;
        Assert.Equal("NEEDS_REVIEW",OptimizationPlanService.Classify(course,null));
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("INFEASIBLE")]
    [InlineData("MODEL_INVALID")]
    [InlineData("UNAVAILABLE")]
    public void UnverifiedResultNeverGetsATicket(string status)
    {
        var service=new OptimizationPlanService(null!,null!,null!,null!);
        var plan=new OptimizationPlan { SolverStatus=status,TotalGpaCredits=4,TargetGpa=3,
            EffectiveTargetGpa=3,PredictedGpa=4,Details=[new(){Credits=4,SuggestedGrade4=4}] };
        Assert.Null(service.Prepare(plan,new{}));
    }

    [Fact]
    public void PlansRequireStudentAndRejectUntrustedResults()
    {
        Assert.Equal(UserRoles.Student,Assert.Single(typeof(OptimizationPlansController)
            .GetCustomAttributes(typeof(AuthorizeAttribute),false).Cast<AuthorizeAttribute>()).Roles);
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<NewPlan>("""{"Name":"x","PredictedGpa":4}"""));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<NewPlan>("""{"Name":"x","StudentId":"other"}"""));
    }
}
