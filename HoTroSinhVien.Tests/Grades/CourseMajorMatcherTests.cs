using HoTroSinhVien.Services.Grades.Import;
using static HoTroSinhVien.Services.Grades.Import.CourseMajorMatcher;

namespace HoTroSinhVien.Tests.Grades;

/// <summary>Dòng PDF không ghi mã: môn chung nhiều ngành (cùng tên, khác mã) chọn theo ngành của SV.</summary>
public class CourseMajorMatcherTests
{
    private static readonly Dictionary<string, int> NoHistory = new();

    private static Candidate C(int id, string? code, byte? credits = 2, string[]? programs = null, Dictionary<string, int>? history = null) =>
        new(id, code, "Toán rời rạc", credits, programs ?? [], history ?? NoHistory);

    [Theory]
    [InlineData("A700103", "AT")]
    [InlineData("C701303", "CT")]
    [InlineData("D701402", "DT")]
    [InlineData("B701502", null)]
    [InlineData("CBTT6", null)]
    [InlineData("ATCBTT6", null)]
    public void NganhTheoMaKeHoach(string code, string? major) => Assert.Equal(major, MajorOfPlanCode(code));

    [Fact]
    public void ToanRoiRac_LuuTheoKeHoachGiangDay_DuLichSuDungMaKhac()
    {
        // Bảng điểm 2023-2024 ghi ATCBTT6 cho cả AT, CT, DT; nhưng kế hoạch giảng dạy:
        // B701502 (CNTT, ĐTVT), CBTT6 (ATTT) -> dòng không mã lưu theo kế hoạch.
        var history = new Dictionary<string, int> { ["AT"] = 324, ["CT"] = 208, ["DT"] = 114 };
        var candidates = new[]
        {
            C(1, "ATCBTT6", history: history),
            C(2, "B701502", programs: ["CT", "DT"]),
            C(3, "CBTT6", programs: ["AT"])
        };

        Assert.Equal(2, Choose(candidates, "CT090248", out _)!.CourseId);
        Assert.Equal(2, Choose(candidates, "DT070101", out _)!.CourseId);
        Assert.Equal(3, Choose(candidates, "AT220101", out _)!.CourseId);
    }

    [Fact]
    public void ChuongTrinhSinhVienDaChon_UuTienCaoNhat()
    {
        // Hai chuyên ngành CNTT ghi 2 mã khác nhau cho cùng môn -> theo chương trình SV đã chọn
        var candidates = new[]
        {
            new Candidate(1, "C701001", "Toán rời rạc", 3, ["CT"], NoHistory, [10]),
            new Candidate(2, "C702001", "Toán rời rạc", 3, ["CT"], NoHistory, [11])
        };

        Assert.Equal(2, Choose(candidates, "CT090248", 11, out _)!.CourseId);
        Assert.Equal(1, Choose(candidates, "CT090248", 10, out _)!.CourseId);
        Assert.Null(Choose(candidates, "CT090248", null, out _));
    }

    [Fact]
    public void KhongThuocChuongTrinhNao_MoiDungLichSu()
    {
        var history = new Dictionary<string, int> { ["CT"] = 208 };
        var candidates = new[] { C(1, "ATCBTT6", history: history), C(2, "XCBTT6") };

        Assert.Equal(1, Choose(candidates, "CT080101", out _)!.CourseId);
    }

    [Fact]
    public void TruongHopThat_ToanRoiRac_ChuaCoLichSu_DungChuongTrinh()
    {
        var candidates = new[]
        {
            C(1, "ATCBTT6"),
            C(2, "B701502", programs: ["CT", "DT"]),
            C(3, "CBTT6", programs: ["AT"])
        };

        Assert.Equal(2, Choose(candidates, "CT080101", out _)!.CourseId);
        Assert.Equal(3, Choose(candidates, "AT200101", out _)!.CourseId);
    }

    [Theory]
    [InlineData("ATTT - An toàn HTTT", null, "AT")]
    [InlineData("ĐTVT - ĐH Hệ thống nhúng", null, "DT")]
    [InlineData("TTNT ứng dụng", "Ngành Công nghệ thông tin (7480201) – Chuyên ngành Trí tuệ nhân tạo ứng dụng", "CT")]
    public void NganhTheoChuongTrinh(string name, string? note, string major) => Assert.Equal(major, MajorOfProgram(name, note));

    [Fact]
    public void MaMangKyHieuNganh_ChonDungNganhSinhVien()
    {
        var candidates = new[] { C(1, "ATCBTT6"), C(2, "CTCBTT6"), C(3, "DT1CBTT6") };

        Assert.Equal(1, Choose(candidates, "AT170101", out _)!.CourseId);
        Assert.Equal(2, Choose(candidates, "CT080101", out _)!.CourseId);
        Assert.Equal(3, Choose(candidates, "DT070101", out _)!.CourseId);
    }

    [Fact]
    public void MaKeHoachGiangDay_ChuCaiDauLaNganh()
    {
        var candidates = new[] { C(1, "A701502"), C(2, "C701502") };

        Assert.Equal(2, Choose(candidates, "CT090215", out _)!.CourseId);
    }

    [Fact]
    public void MaKhongMangNganh_DungChuongTrinhDaoTao()
    {
        var candidates = new[] { C(1, "CBTT6", programs: ["AT"]), C(2, "B701502", programs: ["CT", "DT"]) };

        Assert.Equal(1, Choose(candidates, "AT200101", out _)!.CourseId);
        Assert.Equal(2, Choose(candidates, "DT080101", out _)!.CourseId);
    }

    [Fact]
    public void KhongCoGi_DungLichSuGhiDiem()
    {
        var candidates = new[]
        {
            C(1, "TRR1", history: new() { ["AT"] = 120, ["CT"] = 2 }),
            C(2, "TRR2", history: new() { ["CT"] = 95 })
        };

        Assert.Equal(1, Choose(candidates, "AT210101", out _)!.CourseId);
        Assert.Equal(2, Choose(candidates, "CT100101", out _)!.CourseId);
    }

    [Fact]
    public void KhongPhanBietDuoc_BaoLoiKhongDoan()
    {
        var candidates = new[] { C(1, "TRR1"), C(2, "TRR2") };

        Assert.Null(Choose(candidates, "CT080101", out var problem));
        Assert.Contains("ngành CT", problem);
    }

    [Fact]
    public void MotMonDuyNhat_ChonLuon()
    {
        Assert.Equal(7, Choose([C(7, "B701502")], "DT070101", out _)!.CourseId);
    }
}
