using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Dtos.Schedule;
using HoTroSinhVien.Services.Chatbot;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class PersonalChatTests
{
    [Theory]
    [InlineData("Thứ hai tuần sau học gì?",2027,1,4,false,"")]
    [InlineData("Chủ nhật tuần này học gì?",2027,1,3,false,"")]
    [InlineData("Lịch học tuần này",2026,12,28,true,"")]
    [InlineData("Lịch học của tôi ngày 15/01/2027",2027,1,15,false,"")]
    [InlineData("Toi mai hoc gi",2027,1,1,false,"tối")]
    [InlineData("Chiều nay học gì?",2026,12,31,false,"chiều")]
    [InlineData("Sáng mai học phòng nào?",2027,1,1,false,"sáng")]
    public void ResolvesDates(string question,int y,int m,int d,bool week,string period)
    {
        var input=PersonalQuestion.Parse(question)!;
        Assert.Equal(PersonalTopic.Schedule,input.Topic);
        Assert.Equal(new ScheduleWindow(new DateOnly(y,m,d),week,period),
            ChatDateParser.Parse(input.Text,new DateOnly(2026,12,31)));
    }

    [Fact]
    public void InvalidDateIsNotToday() =>
        Assert.Null(ChatDateParser.Parse("lich hoc 31/02/2027",new DateOnly(2027,2,1)));

    [Fact]
    public void OnlySchoolClassesInRequestedPeriod()
    {
        var date=new DateOnly(2027,1,4);
        ScheduleItemResponse Lesson(string name,string kind,int hour) =>
            new(kind,null,null,name,null,null,null,1,3,new TimeOnly(hour,0),new TimeOnly(hour+2,0),"A101",null);
        var week=new ScheduleWeekResponse(date,date,date,date.AddDays(6),
            new(1,"HK","HK",date,date.AddDays(60),9),1,new(1,DateTime.UtcNow,2),null,3,
            [new(date,2,"Thứ hai",true,[Lesson("Java","SECTION",7),Lesson("SQL","SECTION",13),
                Lesson("Private","PERSONAL",8)])]);
        var scope=new ScheduleWindow(date,false,"sáng");
        var text=AcademicChatService.Classes(week,scope);
        Assert.Contains("Java",text);
        Assert.Contains("A101",text);
        Assert.DoesNotContain("SQL",text);
        Assert.DoesNotContain("Private",text);
        Assert.Contains("đồng bộ",AcademicChatService.Classes(week with {Timetable=null},scope));
    }

    [Fact]
    public void CurrentFailuresOnly()
    {
        var text=AcademicChatService.Failed([
            new GpaCourseResult {CourseName="Java",Status="FAILED",Credits=3},
            new GpaCourseResult {CourseName="SQL",Status="DEBT",Credits=2},
            new GpaCourseResult {CourseName="Web",Status="PASSED",Credits=3,Attempts=2}]);
        Assert.Contains("5 TC",text);
        Assert.DoesNotContain("Web",text);
    }

    [Fact]
    public void UntakenIsDistinctFromFailedAndInProgress()
    {
        ProgressCourseItem Item(string name,string status) =>
            new(null,null,name,3,null,status,null,null,null,null,true);
        var plan=new ProgressResponse(1,"Demo",null,false,null,
            [new(2,[Item("Web","NOT_TAKEN"),Item("Java","FAILED"),Item("SQL","IN_PROGRESS")],
                [new(1,"A",null,3,0,false,[Item("AI","NOT_TAKEN")])])],[]);
        var text=AcademicChatService.Remaining(plan,false);
        Assert.Contains("Web",text);
        Assert.Contains("AI",text);
        Assert.DoesNotContain("Java",text);
        Assert.DoesNotContain("SQL",text);
        Assert.DoesNotContain("AI",AcademicChatService.Remaining(plan,true));
    }
}
