using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Planning;

namespace HoTroSinhVien.Tests.Planning;

/// <summary>Kiểm tra các buổi của môn cá nhân / lịch cá nhân trước khi lưu.</summary>
public class CustomSessionRulesTests
{
    private static SessionRequest S(byte day, byte from, byte to, byte w1, byte w2) =>
        new() { DayOfWeek = day, StartPeriod = from, EndPeriod = to, StartWeek = w1, EndWeek = w2 };

    [Fact]
    public void Validate_HopLe_KhongBaoLoi()
    {
        var ex = Record.Exception(() => CustomSessionRules.Validate([S(2, 1, 3, 1, 16), S(4, 1, 3, 1, 16)], 16, "2026_2027_1"));

        Assert.Null(ex);
    }

    [Fact]
    public void Validate_TuanVuotHocKy_BaoLoi()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => CustomSessionRules.Validate([S(2, 1, 3, 1, 18)], 16, "2026_2027_1"));

        Assert.Contains("16 tuần", ex.Message);
    }

    [Fact]
    public void Validate_HaiBuoiCuaCungMucChongNhau_BaoLoi()
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            CustomSessionRules.Validate([S(3, 1, 3, 1, 10), S(3, 3, 5, 8, 16)], 16, "2026_2027_1"));

        Assert.Contains("Buổi 1 và buổi 2", ex.Message);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Phòng   A1  ", "Phòng A1")]
    public void Clean_BoKhoangTrangThua(string? input, string? expected)
    {
        Assert.Equal(expected, CustomSessionRules.Clean(input));
    }
}
