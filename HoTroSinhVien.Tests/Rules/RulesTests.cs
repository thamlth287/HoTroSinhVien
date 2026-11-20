using HoTroSinhVien.Common;

namespace HoTroSinhVien.Tests.Rules;

/// <summary>Các quy tắc nghiệp vụ nhỏ: mã sinh viên, học kỳ, góp ý, thông báo chung, tên phương án.</summary>
public class RulesTests
{
    [Theory]
    [InlineData("CT080201", "CT", "CT8", "CT8B")]
    [InlineData("at200105", "AT", "AT20", "AT20A")]
    [InlineData(" DT072601 ", "DT", "DT7", "DT7Z")]   // lớp 26 = Z
    public void StudentCode_TachNganhKhoaLop(string code, string major, string cohort, string className)
    {
        var info = StudentAccountRules.TryParse(code);

        Assert.NotNull(info);
        Assert.Equal(major, info.MajorCode);
        Assert.Equal(cohort, info.Cohort);
        Assert.Equal(className, info.ClassName);
    }

    [Theory]
    [InlineData("CT089901")]   // lớp 99 không tồn tại (chỉ 01-26)
    [InlineData("KT080101")]   // không có ngành KT
    [InlineData("CT08010")]    // thiếu chữ số
    [InlineData("admin")]
    public void StudentCode_SaiDinhDang_TraVeNull(string code)
    {
        Assert.Null(StudentAccountRules.TryParse(code));
    }

    [Fact]
    public void SchoolEmail_VietHoaMaSinhVien()
    {
        Assert.Equal("CT080101@actvn.edu.vn", StudentAccountRules.SchoolEmailOf(" ct080101 "));
    }

    [Theory]
    [InlineData("2025_2026_1", true, "2025-2026", 1)]
    [InlineData("2025_2026_3", true, "2025-2026", 3)]
    [InlineData("2025_2026_4", false, "", 0)]
    [InlineData("HK1-2025", false, "", 0)]
    public void SemesterName_TachNamHocVaKy(string name, bool ok, string year, byte term)
    {
        Assert.Equal(ok, SemesterRules.TryParseName(name, out var academicYear, out var termNo));
        Assert.Equal(year, academicYear);
        Assert.Equal(term, termNo);
    }

    [Theory]
    [InlineData("2025_2026_1", "Học kỳ 1 năm học 2025-2026")]
    [InlineData("2025_2026_3", "Học kỳ hè năm học 2025-2026")]
    public void SemesterName_TenHienThi(string name, string expected)
    {
        Assert.Equal(expected, SemesterRules.DisplayNameOf(name));
    }

    [Fact]
    public void SemesterWeek_TinhTuanTuNgayBatDauThuHai()
    {
        var start = new DateOnly(2026, 8, 3);    // thứ Hai
        var end = new DateOnly(2026, 11, 22);    // Chủ nhật, 16 tuần

        Assert.Equal(16, SemesterRules.WeeksBetween(start, end));
        Assert.Equal(1, SemesterRules.WeekOf(start, end, new DateOnly(2026, 8, 9)));
        Assert.Equal(2, SemesterRules.WeekOf(start, end, new DateOnly(2026, 8, 10)));
        Assert.Null(SemesterRules.WeekOf(start, end, new DateOnly(2026, 12, 1)));
    }

    [Theory]
    [InlineData("RESOLVED", true)]
    [InlineData("REJECTED", true)]
    [InlineData("IN_PROGRESS", false)]
    [InlineData("NEW", false)]
    public void Feedback_DaXuLyHoacTuChoi_PhaiCoTraLoi(string status, bool needsReply)
    {
        Assert.Equal(needsReply, FeedbackRules.Statuses.NeedsReply(status));
    }

    [Theory]
    [InlineData("ALL", null, "Tất cả sinh viên")]
    [InlineData("MAJOR", "CT", "Ngành Công nghệ thông tin (CT)")]
    [InlineData("COHORT", "AT20", "Khóa AT20")]
    public void Announcement_MoTaDoiTuongNhan(string audience, string? target, string expected)
    {
        Assert.Equal(expected, AnnouncementRules.Describe(audience, target));
    }

    [Theory]
    [InlineData("Bản nháp")]
    [InlineData("bản NHÁP")]
    [InlineData("#draft")]
    [InlineData("Đã đăng ký trên QLĐT")]
    [InlineData("Đã đăng ký trên QLĐT (2)")]
    public void TenPhuongAn_TenHeThong_BiChan(string name)
    {
        Assert.True(PlanRules.IsReservedName(name));
    }

    [Theory]
    [InlineData("Phương án A")]
    [InlineData("Bản nháp 2")]          // chỉ chặn đúng tên "Bản nháp"
    [InlineData("Lịch đã đăng ký trên QLĐT")]
    public void TenPhuongAn_TenThuong_DuocDung(string name)
    {
        Assert.False(PlanRules.IsReservedName(name));
    }

    [Fact]
    public void TenHienThi_BanNhap_LaBanNhap()
    {
        Assert.Equal("Bản nháp", PlanRules.DisplayName(PlanRules.Sources.Draft, PlanRules.DraftStoredName));
        Assert.Equal("PA A", PlanRules.DisplayName(PlanRules.Sources.Manual, "PA A"));
    }
}
