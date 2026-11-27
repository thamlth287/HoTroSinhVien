using HoTroSinhVien.Common;
using HoTroSinhVien.Services.Grades.Import;

namespace HoTroSinhVien.Tests.Grades;

/// <summary>Đọc bảng điểm PDF của Khảo thí từ chữ + toạ độ (dữ liệu giả, không dùng file thật).</summary>
public class GradePdfParserTests
{
    /// <summary>Đặt các chữ của một dòng: (x trái, chữ), cùng toạ độ y.</summary>
    private static IEnumerable<PdfWord> Line(double y, params (double X, string Text)[] words) =>
        words.Select(w => new PdfWord(w.Text, w.X, w.X + 6 * w.Text.Length, y - 4, y + 4));

    private static PdfPageWords Page(int number, params IEnumerable<PdfWord>[] lines) =>
        new(number, lines.SelectMany(l => l).ToList());

    private static readonly IEnumerable<PdfWord> Title = Line(780, (150, "HỌC"), (180, "KỲ"), (200, "1"), (215, "NĂM"), (245, "HỌC"), (275, "2025_2026"));

    private static IEnumerable<PdfWord> CourseLine(double y) => Line(y,
        (30, "Học"), (55, "phần:"), (100, "Toán"), (130, "cao"), (155, "cấp"), (180, "A2"), (200, "-"), (210, "A20C8D7"),
        (330, "Số"), (350, "TC:"), (380, "3"), (420, "Mã"), (440, "học"), (465, "phần:"), (500, "ATCBTT2"));

    [Fact]
    public void BangDiemThuong_DocDuCot_TachHocKy_BoDuoiKhoa()
    {
        var page = Page(1, Title, CourseLine(740),
            Line(700, (300, "TP1"), (340, "TP2"), (380, "THI"), (420, "TKHP"), (470, "Chữ")),
            Line(670, (20, "1"), (60, "CT080101"), (120, "Nguyễn"), (160, "An"), (230, "CT8A"), (300, "8.0"), (340, "7,5"), (380, "6.0"), (420, "6.6"), (470, "C+")),
            Line(650, (20, "2"), (60, "CT080102"), (120, "Trần"), (160, "Bình"), (230, "CT8A"), (300, "N25"), (340, "5.0"), (420, ""), (470, "")));

        var result = GradePdfParser.Parse([page], "bang-diem.pdf");

        Assert.Equal("2025-2026", result.AcademicYear);
        Assert.Equal((byte)1, result.TermNo);
        Assert.Equal(GradeImportRules.Types.Original, result.ImportType);
        Assert.Equal(2, result.Rows.Count);

        var an = result.Rows[0];
        Assert.Equal("Toán cao cấp A2", an.CourseName);   // bỏ "- A20C8D7", giữ "A2"
        Assert.Equal("ATCBTT2", an.CourseCode);
        Assert.Equal((byte)3, an.Credits);
        Assert.Equal("CT8A", an.ClassName);
        Assert.Equal("Nguyễn An", an.StudentName);
        Assert.Equal(7.5m, an.ComponentScore2);            // dấu phẩy thập phân
        Assert.Equal("C+", an.LetterGrade);
        Assert.Null(an.ResultCode);

        Assert.Equal("N25", result.Rows[1].ResultCode);    // mã ở ô TP1
    }

    [Fact]
    public void PhucKhao_LayDiemSauPhucKhao_LoaiCorrection()
    {
        var page = Page(3,
            Line(800, (150, "KẾT"), (180, "QUẢ"), (210, "PHÚC"), (240, "KHẢO")),
            Title, CourseLine(740),
            Line(705, (360, "THI"), (430, "KQ"), (450, "chấm"), (520, "TKHP"), (570, "Chữ")),
            Line(695, (430, "Phúc"), (460, "khảo")),
            Line(670, (20, "1"), (60, "AT170427"), (120, "Lê"), (150, "Khiêm"), (230, "AT17DK"), (360, "1.3"), (445, "1,5"), (520, "3.3"), (570, "F")));

        var result = GradePdfParser.Parse([page], "x.pdf");

        var row = Assert.Single(result.Rows);
        Assert.Equal(GradeImportRules.Types.Correction, result.ImportType);
        Assert.Equal(GradePageLayouts.Review, row.Layout);
        Assert.Equal(1.3m, row.ExamBeforeReview);
        Assert.Equal(1.5m, row.FinalExamScore);
        Assert.Equal(3.3m, row.CourseScore);
        Assert.Null(row.ComponentScore1);
    }

    [Fact]
    public void DinhChinh_ChiLayBangDiemMoi()
    {
        var header = (double y) => Line(y, (300, "TP1"), (340, "TP2"), (380, "THI"), (420, "TKHP"), (470, "Chữ"));
        var page = Page(11,
            Line(800, (150, "ĐÍNH"), (180, "CHÍNH"), (210, "KẾT"), (240, "QUẢ")),
            Title,
            Line(760, (200, "Bảng"), (230, "điểm"), (260, "cũ")), CourseLine(740), header(720),
            Line(700, (20, "1"), (60, "AT180202"), (120, "Anh"), (230, "AT18BT"), (300, "8.0"), (340, "6.5"), (380, "K")),
            Line(660, (200, "Bảng"), (230, "điểm"), (260, "mới")), CourseLine(640), header(620),
            Line(600, (20, "1"), (60, "AT180202"), (120, "Anh"), (230, "AT18BT"), (300, "8.0"), (340, "6.5"), (380, "7.5"), (420, "7.5"), (470, "B")));

        var row = Assert.Single(GradePdfParser.Parse([page], "x.pdf").Rows);
        Assert.Equal(7.5m, row.FinalExamScore);
        Assert.Equal("B", row.LetterGrade);
        Assert.Null(row.ResultCode);
    }

    [Fact]
    public void KhongCoHocKyTrongPdf_DocTuTenFile()
    {
        var page = Page(1, CourseLine(740),
            Line(700, (300, "TP1"), (340, "TP2"), (380, "THI"), (420, "TKHP"), (470, "Chữ")),
            Line(670, (60, "DT070101"), (120, "An"), (230, "DT7A"), (300, "8"), (340, "8"), (380, "8"), (420, "8.0"), (470, "B+")));

        var result = GradePdfParser.Parse([page], "nam-24-25-hk3-thi-lai.pdf");

        Assert.Equal("2024-2025", result.AcademicYear);
        Assert.Equal((byte)3, result.TermNo);
        Assert.Equal(GradeImportRules.Types.Retake, result.ImportType);
    }

    [Fact]
    public void GhiChuThiLaiCuaMotSinhVien_KhongBienCaFileThanhDotThiLai()
    {
        var page = Page(1, Title, CourseLine(740),
            Line(700, (300, "TP1"), (340, "TP2"), (380, "THI"), (420, "TKHP"), (470, "Chữ"), (520, "Ghi"), (540, "chú")),
            Line(670, (60, "AT170125"), (120, "Huy"), (230, "AT17A"), (300, "5"), (340, "5"), (380, "4"), (420, "4,3"), (470, "D"),
                (520, "Thi"), (540, "lại"), (560, "HK2")));

        var result = GradePdfParser.Parse([page], "nam-24-25-hk1-dot-2-signed.pdf");

        Assert.Equal(GradeImportRules.Types.Original, result.ImportType);
    }

    [Fact]
    public void TieuDeThiLan2_LaDotThiLai()
    {
        var title = Line(800, (150, "HỌC"), (180, "KỲ"), (200, "1,"), (215, "NĂM"), (245, "HỌC"), (275, "2023_2024"), (340, "(thi"), (365, "lần"), (390, "2)"));
        var page = Page(1, title, CourseLine(740),
            Line(700, (300, "TP1"), (340, "TP2"), (380, "THI"), (420, "TKHP"), (470, "Chữ")),
            Line(670, (60, "AT170704"), (120, "An"), (230, "AT17G"), (300, "5"), (340, "5"), (380, "2"), (420, "2.3"), (470, "F")));

        var result = GradePdfParser.Parse([page], "bang-diem.pdf");

        Assert.Equal(GradeImportRules.Types.Retake, result.ImportType);
    }
}
