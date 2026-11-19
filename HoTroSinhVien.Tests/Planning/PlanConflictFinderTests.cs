using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Services.Planning;

namespace HoTroSinhVien.Tests.Planning;

/// <summary>Phát hiện trùng lịch giữa lớp học phần và môn cá nhân trong một phương án.</summary>
public class PlanConflictFinderTests
{
    // Tạo lớp học phần với các buổi (thứ, tiết đầu, tiết cuối, tuần đầu, tuần cuối)
    private static SectionResponse Section(int id, int courseId, int? credits, params (byte Day, byte From, byte To, byte W1, byte W2)[] sessions) =>
        new(id, 1, "2026_2027_1", courseId, $"MH{courseId}", $"Môn {courseId}", credits, $"Lớp {id}", null, null,
            "PLANNED", null, null, "ADMIN",
            sessions.Select((s, i) => new SessionResponse(i + 1, s.Day, $"Thứ {s.Day}", s.From, s.To,
                new TimeOnly(7, 0), new TimeOnly(9, 30), null, "THEORY", s.W1, s.W2,
                new DateOnly(2026, 8, 10), new DateOnly(2026, 12, 20))).ToList());

    private static CustomCourseResponse Custom(int id, params (byte Day, byte From, byte To, byte W1, byte W2)[] sessions) =>
        new(id, $"Cá nhân {id}", null,
            sessions.Select((s, i) => new CustomSessionResponse(i + 1, s.Day, $"Thứ {s.Day}", s.From, s.To,
                new TimeOnly(7, 0), new TimeOnly(9, 30), null, s.W1, s.W2,
                new DateOnly(2026, 8, 10), new DateOnly(2026, 12, 20))).ToList());

    [Fact]
    public void Find_HaiLopCungThuTietGiaoNhau_BaoTrungDungKhoang()
    {
        var a = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var b = Section(2, 11, 3, (2, 2, 4, 5, 20));

        var conflict = Assert.Single(PlanConflictFinder.Find([a, b], []));

        Assert.Equal(2, conflict.DayOfWeek);
        Assert.Equal((2, 3), (conflict.FromPeriod, conflict.ToPeriod));   // chỉ phần giao nhau
        Assert.Equal((5, 15), (conflict.FromWeek, conflict.ToWeek));
        Assert.Equal("Lớp 1", conflict.First.Name);
        Assert.Equal("Lớp 2", conflict.Second.Name);
    }

    [Fact]
    public void Find_TietLienKeNhau_KhongTrung()
    {
        // Tiết 1-3 rồi 4-6: học liền nhau, không chồng
        var a = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var b = Section(2, 11, 3, (2, 4, 6, 1, 15));

        Assert.Empty(PlanConflictFinder.Find([a, b], []));
    }

    [Fact]
    public void Find_KhacThu_KhongTrung()
    {
        var a = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var b = Section(2, 11, 3, (3, 1, 3, 1, 15));

        Assert.Empty(PlanConflictFinder.Find([a, b], []));
    }

    [Fact]
    public void Find_KhacTuan_KhongTrung()
    {
        // Cùng thứ, cùng tiết nhưng một lớp học nửa đầu, một lớp nửa sau
        var a = Section(1, 10, 3, (2, 1, 3, 1, 8));
        var b = Section(2, 11, 3, (2, 1, 3, 9, 16));

        Assert.Empty(PlanConflictFinder.Find([a, b], []));
    }

    [Fact]
    public void Find_MonCaNhanTrungLopTruong_BaoTrung()
    {
        var lop = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var tiengAnh = Custom(7, (2, 3, 5, 1, 15));

        var conflict = Assert.Single(PlanConflictFinder.Find([lop], [tiengAnh]));

        Assert.Equal("CUSTOM", conflict.Second.Kind);
        Assert.Equal((3, 3), (conflict.FromPeriod, conflict.ToPeriod));
    }

    [Fact]
    public void Find_NhieuChoTrung_SapXepTheoTuanRoiThu()
    {
        var a = Section(1, 10, 3, (4, 1, 3, 1, 15), (2, 7, 9, 10, 15));
        var b = Section(2, 11, 3, (4, 2, 3, 3, 15), (2, 7, 8, 1, 15));

        var conflicts = PlanConflictFinder.Find([a, b], []);

        Assert.Equal(2, conflicts.Count);
        Assert.Equal(3, conflicts[0].FromWeek);   // thứ 4 từ tuần 3 đứng trước
        Assert.Equal(10, conflicts[1].FromWeek);  // thứ 2 từ tuần 10
    }

    [Fact]
    public void TotalCredits_HaiLopCungMon_TinhMotLan_MonChuaRoTinChiBoQua()
    {
        var lt = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var th = Section(2, 10, 3, (5, 1, 3, 1, 15));   // lớp thực hành cùng môn 10
        var khac = Section(3, 11, 2, (3, 1, 2, 1, 15));
        var chuaRo = Section(4, 12, null, (6, 1, 2, 1, 15));

        Assert.Equal(5, PlanConflictFinder.TotalCredits([lt, th, khac, chuaRo]));
    }

    [Fact]
    public void LopDaHuy_KhongTinhTrung_KhongTinhTinChi()
    {
        var a = Section(1, 10, 3, (2, 1, 3, 1, 15));
        var huy = Section(2, 11, 2, (2, 1, 3, 1, 15)) with { Status = "CANCELLED" };   // cùng giờ nhưng lớp đã huỷ

        Assert.Empty(PlanConflictFinder.Find([a, huy], []));
        Assert.Equal(3, PlanConflictFinder.TotalCredits([a, huy]));
    }
}
