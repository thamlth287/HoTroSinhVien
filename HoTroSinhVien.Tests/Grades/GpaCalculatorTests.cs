using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Grades;

namespace HoTroSinhVien.Tests.Grades;

/// <summary>Quy tắc chấm điểm một môn và tính GPA theo quy chế KMA.</summary>
public class GpaCalculatorTests
{
    // Bảng quy đổi giống dữ liệu seed trong GradeConversionConfiguration
    private static readonly IReadOnlyList<GradeConversion> Kma =
    [
        new() { LetterGrade = "A+", MinScore = 9.0m, MaxScore = 10.0m, GradePoint = 4.0m, IsPassed = true },
        new() { LetterGrade = "A", MinScore = 8.5m, MaxScore = 8.9m, GradePoint = 3.8m, IsPassed = true },
        new() { LetterGrade = "B+", MinScore = 7.8m, MaxScore = 8.4m, GradePoint = 3.5m, IsPassed = true },
        new() { LetterGrade = "B", MinScore = 7.0m, MaxScore = 7.7m, GradePoint = 3.0m, IsPassed = true },
        new() { LetterGrade = "C+", MinScore = 6.3m, MaxScore = 6.9m, GradePoint = 2.4m, IsPassed = true },
        new() { LetterGrade = "C", MinScore = 5.5m, MaxScore = 6.2m, GradePoint = 2.0m, IsPassed = true },
        new() { LetterGrade = "D+", MinScore = 4.8m, MaxScore = 5.4m, GradePoint = 1.5m, IsPassed = true },
        new() { LetterGrade = "D", MinScore = 4.0m, MaxScore = 4.7m, GradePoint = 1.0m, IsPassed = true },
        new() { LetterGrade = "F", MinScore = 0.0m, MaxScore = 3.9m, GradePoint = 0.0m, IsPassed = false },
    ];

    // Điểm học phần ở biên mỗi mức -> điểm chữ, hệ 4
    [Theory]
    [InlineData(10.0, "A+", 4.0)]
    [InlineData(9.0, "A+", 4.0)]
    [InlineData(8.9, "A", 3.8)]
    [InlineData(8.5, "A", 3.8)]
    [InlineData(7.3, "B", 3.0)]
    [InlineData(6.3, "C+", 2.4)]
    [InlineData(5.5, "C", 2.0)]
    [InlineData(4.8, "D+", 1.5)]
    [InlineData(4.0, "D", 1.0)]
    public void Evaluate_DiemDat_QuyDoiDungMuc(decimal courseScore, string letter, decimal grade4)
    {
        var result = GpaCalculator.Evaluate(courseScore, examScore: 7m, specialGradeCode: null, Kma);

        Assert.Equal(GpaCalculator.Statuses.Passed, result.Status);
        Assert.Equal(letter, result.LetterGrade);
        Assert.Equal(grade4, result.Grade4);
        Assert.True(result.CountsInGpa);
    }

    [Fact]
    public void Evaluate_DiemHocPhanDuoi4_Truot()
    {
        var result = GpaCalculator.Evaluate(3.9m, 5m, null, Kma);

        Assert.Equal(GpaCalculator.Statuses.Failed, result.Status);
        Assert.Equal("F", result.LetterGrade);
        Assert.Equal(0m, result.Grade4);
        Assert.True(result.IsDebt);
    }

    [Fact]
    public void Evaluate_DiemThiDuoi2_LaF_DuDiemHocPhanDat()
    {
        // Điểm học phần 5.0 (D+) nhưng điểm thi 1.5 < 2 -> F, 0 điểm hệ 4
        var result = GpaCalculator.Evaluate(5.0m, 1.5m, null, Kma);

        Assert.Equal(GpaCalculator.Statuses.Failed, result.Status);
        Assert.Equal("F", result.LetterGrade);
        Assert.Equal(0m, result.Grade4);
    }

    [Fact]
    public void Evaluate_DiemThiDung2_KhongBiChanF()
    {
        var result = GpaCalculator.Evaluate(5.0m, 2.0m, null, Kma);

        Assert.Equal(GpaCalculator.Statuses.Passed, result.Status);
        Assert.Equal("D+", result.LetterGrade);
    }

    [Theory]
    [InlineData("N100")]
    [InlineData("N25")]
    public void Evaluate_CoMaN_NoMon_TinhKhongDiem(string code)
    {
        // Có mã N thì bỏ qua điểm số, kể cả khi điểm học phần cao
        var result = GpaCalculator.Evaluate(9.0m, 9.0m, code, Kma);

        Assert.Equal(GpaCalculator.Statuses.Debt, result.Status);
        Assert.Equal("F", result.LetterGrade);
        Assert.Equal(0m, result.Grade4);
        Assert.True(result.CountsInGpa);
    }

    [Theory]
    [InlineData(null, 7.0)]
    [InlineData(7.0, null)]
    [InlineData(null, null)]
    public void Evaluate_ChuaDuDiem_ChoDiem_KhongTinhGpa(double? courseScore, double? examScore)
    {
        var result = GpaCalculator.Evaluate((decimal?)courseScore, (decimal?)examScore, null, Kma);

        Assert.Equal(GpaCalculator.Statuses.Pending, result.Status);
        Assert.Null(result.Grade4);
        Assert.False(result.CountsInGpa);
    }

    [Fact]
    public void Evaluate_DiemNgoaiBangQuyDoi_KhongTinhGpa()
    {
        var result = GpaCalculator.Evaluate(7.0m, 7.0m, null, conversions: []);

        Assert.Equal(GpaCalculator.Statuses.Unmapped, result.Status);
        Assert.False(result.CountsInGpa);
    }

    [Fact]
    public void Average_TrungBinhCoTrongSoTinChi()
    {
        // (3.0 x 3 + 4.0 x 2) / 5 = 17 / 5 = 3.4
        var gpa = GpaCalculator.Average([(3.0m, 3), (4.0m, 2)]);

        Assert.Equal(3.4m, gpa);
    }

    [Fact]
    public void Average_LamTronHaiChuSo()
    {
        // (3.8 x 3 + 2.4 x 3 + 1.5 x 1) / 7 = 20.1 / 7 = 2.8714... -> 2.87
        var gpa = GpaCalculator.Average([(3.8m, 3), (2.4m, 3), (1.5m, 1)]);

        Assert.Equal(2.87m, gpa);
    }

    [Fact]
    public void Average_MonTruotVanKeoGpaXuong()
    {
        // Môn trượt 0 điểm vẫn tính tín chỉ: (4.0 x 3 + 0 x 3) / 6 = 2.0
        var gpa = GpaCalculator.Average([(4.0m, 3), (0m, 3)]);

        Assert.Equal(2.0m, gpa);
    }

    [Fact]
    public void Average_KhongCoTinChi_TraVeNull()
    {
        Assert.Null(GpaCalculator.Average([]));
        Assert.Null(GpaCalculator.Average([(4.0m, 0)]));
    }

    // ===== GPA v2: điểm Khảo thí và mã kết quả =====

    private static GpaCalculator.GradeInput Official(decimal? score, string? letter, string? code = null) =>
        new(CourseScore: 9m, FinalExamScore: 9m, SpecialGradeCode: null,
            OfficialCourseScore: score, OfficialLetterGrade: letter, OfficialResultCode: code, FromImport: true);

    [Fact]
    public void KhaoThi_UuTienDiemChuCongBo_KhongTinhLaiTuDiemThanhPhan()
    {
        // SV tự nhập ra 9.0 (A+) nhưng Khảo thí công bố 6.5 C+ -> lấy C+
        var r = GpaCalculator.Evaluate(Official(6.5m, "C+"), Kma);

        Assert.Equal(GpaCalculator.Statuses.Passed, r.Status);
        Assert.Equal("C+", r.LetterGrade);
        Assert.Equal(2.4m, r.Grade4);
        Assert.Equal(6.5m, r.CourseScore);
    }

    [Fact]
    public void KhaoThi_DiemChuF_Truot()
    {
        var r = GpaCalculator.Evaluate(Official(3.0m, "F"), Kma);
        Assert.Equal(GpaCalculator.Statuses.Failed, r.Status);
        Assert.Equal(0m, r.Grade4);
        Assert.True(r.CountsInGpa);
    }

    [Fact]
    public void MaV_ChoThiBu_KhongTinhTruotKhongTinhGpa()
    {
        var r = GpaCalculator.Evaluate(Official(null, null, "V"), Kma);
        Assert.Equal(GpaCalculator.Statuses.Pending, r.Status);
        Assert.False(r.CountsInGpa);
        Assert.False(r.IsDebt);
    }

    [Theory]
    [InlineData("TKD")]
    [InlineData("TDK")]
    [InlineData("DEBT")]
    [InlineData("n25")]
    public void MaNo_LaNoMon_F0Diem(string code)
    {
        var r = GpaCalculator.Evaluate(Official(null, null, code), Kma);
        Assert.Equal(GpaCalculator.Statuses.Debt, r.Status);
        Assert.Equal("F", r.LetterGrade);
        Assert.Equal(0m, r.Grade4);
        Assert.True(r.CountsInGpa);
    }

    [Theory]
    [InlineData("K", null)]
    [InlineData("DC", null)]
    [InlineData("Đ", null)]   // không phải mã trượt -> chưa rõ
    [InlineData(null, "I")]
    public void MaTruot_HoacDiemI(string? code, string? letter)
    {
        var r = GpaCalculator.Evaluate(Official(5m, letter, code), Kma);
        if (code == "Đ")
        {
            Assert.Equal(GpaCalculator.Statuses.Unmapped, r.Status);
            return;
        }

        Assert.Equal(GpaCalculator.Statuses.Failed, r.Status);
        Assert.Equal(0m, r.Grade4);
    }

    [Fact]
    public void KhaoThi_DiemChuLa_ChuaQuyDoiDuoc()
    {
        var r = GpaCalculator.Evaluate(Official(7m, "X"), Kma);
        Assert.Equal(GpaCalculator.Statuses.Unmapped, r.Status);
        Assert.False(r.CountsInGpa);
    }

    // ===== Học lại: lấy lần mới nhất =====

    private sealed record Attempt(long Id, string CourseName, DateOnly SemesterStart, string Code = "")
        : CourseAttemptRules.IAttempt
    {
        public string SemesterName => SemesterStart.ToString("yyyy_MM");
        public DateTime UpdatedAt => DateTime.MinValue;
    }

    [Fact]
    public void HocLai_LayLanMoiNhat_VaDemSoLan()
    {
        var rows = new[]
        {
            new Attempt(1, "Giải tích 1", new DateOnly(2024, 8, 1)),
            new Attempt(2, "  giải   TÍCH 1 ", new DateOnly(2025, 8, 1)),   // cùng môn, viết khác
            new Attempt(3, "Vật lý", new DateOnly(2024, 8, 1)),
        };

        var result = CourseAttemptRules.SelectLatest(rows).ToDictionary(x => x.Attempt.Id, x => x.Attempts);

        Assert.Equal(2, result.Count);
        Assert.Equal(2, result[2]);   // lần 2025 được tính, môn học 2 lần
        Assert.Equal(1, result[3]);
    }

    [Fact]
    public void HocLai_LanMoiDangV_VanTinhLanTruoc()
    {
        var rows = new[]
        {
            new Attempt(1, "Giải tích 1", new DateOnly(2024, 8, 1)),
            new Attempt(2, "Giải tích 1", new DateOnly(2025, 8, 1), "V"),
        };

        Assert.Equal(1, Assert.Single(CourseAttemptRules.SelectLatest(rows)).Attempt.Id);
    }

    [Fact]
    public void ChiCoLanV_VanGiuDeHienChoThiBu()
    {
        var rows = new[] { new Attempt(5, "Mạng máy tính", new DateOnly(2025, 8, 1), "V") };
        Assert.Equal(5, Assert.Single(CourseAttemptRules.SelectLatest(rows)).Attempt.Id);
    }
}

