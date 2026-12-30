using HoTroSinhVien.Dtos.Progress;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.AcademicIntelligence;
using Xunit;

namespace HoTroSinhVien.Tests.AcademicIntelligence;

public class CurriculumAdvisorTests
{
    [Theory]
    [InlineData("Học phần chuyên ngành bắt buộc 1","Lập trình và phần mềm")]
    [InlineData("Thực tập cơ sở chuyên ngành","Lập trình và phần mềm")]
    [InlineData("Thực tập tốt nghiệp","Lập trình và phần mềm")]
    [InlineData("Thực tập   tốt nghiệp (CNTT)","Lập trình và phần mềm")]
    [InlineData("Triết học Mác - Lênin","Lý luận chính trị")]
    [InlineData("Lịch sử Đảng Cộng sản Việt Nam","Lý luận chính trị")]
    [InlineData("Toán rời rạc","Tư duy và toán học")]
    [InlineData("Kiến trúc máy tính","Kỹ thuật và hệ thống")]
    [InlineData("Lập trình hướng đối tượng","Lập trình và phần mềm")]
    [InlineData("An toàn mạng máy tính","An toàn thông tin và mật mã")]
    [InlineData("Hệ quản trị cơ sở dữ liệu","Dữ liệu và AI")]
    [InlineData("Tiếng Anh chuyên ngành (ATTT)","Ngoại ngữ")]
    public void GroupsByTitle(string name,string expected) =>
        Assert.Equal(expected,CurriculumAdvisor.Classify(name));

    private static ProgressCourseItem Item(int id,string name,int credits,decimal? grade) =>
        new(id,null,name,credits,null,grade==null?"NOT_TAKEN":grade==0?"FAILED":"PASSED",
            null,grade,null,null,true,grade==null?null:id);

    [Fact]
    public void WeightedAverageIncludesFailuresButRetakeDoesNotPredictItself()
    {
        var courses=new[]{Item(1,"Giải tích",3,4), Item(2,"Đại số",1,0),
            Item(3,"Toán rời rạc",3,null), Item(4,"Triết học",2,null)};
        var plan=new ProgressResponse(1,"Demo",null,false,null,[new(1,courses,[])],[]);
        var report=CurriculumAdvisor.Build(plan,[
            new GradeConversion { LetterGrade="B",GradePoint=3,IsPassed=true },
            new GradeConversion { LetterGrade="A",GradePoint=4,IsPassed=true }]);
        Assert.Equal(3,report.Remaining.Count);
        Assert.Equal(4m,report.Remaining.Single(c=>c.Id==2).Estimate);
        Assert.Equal(3m,report.Remaining.Single(c=>c.Id==3).Estimate);
        Assert.Equal("B",report.Remaining.Single(c=>c.Id==3).Goal);
        Assert.Null(report.Remaining.Single(c=>c.Id==4).Estimate);
    }
}
