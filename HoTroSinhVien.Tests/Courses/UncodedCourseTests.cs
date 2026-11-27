using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Academic;

namespace HoTroSinhVien.Tests.Courses;

/// <summary>Môn chưa có mã HP: khoá so tên, kiểm tra form, điền mã theo tên.</summary>
public class UncodedCourseTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 17, 0, 0);

    [Theory]
    [InlineData("Triết học Mác – Lênin", "Triết học Mác - Lênin")]
    [InlineData("Triết học Mác—Lênin", "triết học mác-lênin")]
    [InlineData("  Pháp luật   đại cương ", "Pháp luật đại cương")]
    public void NameKey_CacCachVietKhac_CungKhoa(string a, string b)
    {
        Assert.Equal(CourseRules.NameKey(a), CourseRules.NameKey(b));
    }

    [Fact]
    public void NameKey_TenKhac_KhacKhoa()
    {
        Assert.NotEqual(CourseRules.NameKey("Tâm lý học"), CourseRules.NameKey("Tâm lý học đại cương"));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("AT.KH22", true)]
    [InlineData("MÃ SAI", false)]
    public void CourseRequest_MaKhongBatBuoc(string? code, bool valid)
    {
        var request = new CourseRequest { Code = code, Name = "Pháp luật đại cương", Credits = 2 };
        var results = new List<ValidationResult>();
        var ok = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        Assert.Equal(valid, ok);
    }

    [Fact]
    public void Claim_DungMotMonCungTen_DienMa()
    {
        var course = new Course { CourseId = 1, Code = null, Name = "Phương pháp tính" };
        var matcher = UncodedCourseMatcher.FromCourses([course, new Course { CourseId = 2, Code = "CTKH2", Name = "Lập trình căn bản" }]);

        var claimed = matcher.Claim("ctkt1.2", "Phương  pháp tính", Now);

        Assert.Same(course, claimed);
        Assert.Equal("CTKT1.2", course.Code);
        Assert.Equal(Now, course.UpdatedAt);
        // Đã điền rồi thì không ghép lần hai
        Assert.Null(matcher.Claim("KHAC1", "Phương pháp tính", Now));
    }

    [Fact]
    public void Claim_HaiMonChuaMaCungTen_KhongGhep()
    {
        var a = new Course { CourseId = 1, Name = "Kỹ năng mềm" };
        var b = new Course { CourseId = 2, Name = "Kỹ năng mềm" };
        var matcher = UncodedCourseMatcher.FromCourses([a, b]);

        Assert.Null(matcher.Claim("B702102", "Kỹ năng mềm", Now));
        Assert.Null(a.Code);
        Assert.Null(b.Code);
    }

    [Fact]
    public void Claim_MonDaCoMa_KhongDung()
    {
        var coded = new Course { CourseId = 1, Code = "B702102", Name = "Kỹ năng mềm" };
        var matcher = UncodedCourseMatcher.FromCourses([coded]);

        Assert.Null(matcher.Claim("LLKN1", "Kỹ năng mềm", Now));
        Assert.Equal("B702102", coded.Code);
    }
}
