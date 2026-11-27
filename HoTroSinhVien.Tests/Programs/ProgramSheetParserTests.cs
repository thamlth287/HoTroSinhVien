using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Programs;
using HoTroSinhVien.Services.Import;
using HoTroSinhVien.Services.Programs;
using Microsoft.AspNetCore.Http;

namespace HoTroSinhVien.Tests.Programs;

/// <summary>Đọc file Kế hoạch giảng dạy theo kỳ: nhóm tự chọn, hướng tốt nghiệp, đối chiếu tổng TC, mã trùng.</summary>
public class ProgramSheetParserTests
{
    private static readonly string[] Header = ["Học kỳ", "TT", "Mã HP", "Tên học phần", "Số TC", "Số tiết", "Loại", "Định hướng / Chuyên ngành", "Ghi chú"];

    private static string?[] Row(object? hk, string? code, string? name, int? tc, string? type, string? track = "Chung", string? note = null) =>
        [hk?.ToString(), null, code, name, tc?.ToString(), null, type, track, note];

    private static ProgramSheetParser.Result Parse(params string?[][] rows) =>
        ProgramSheetParser.Parse([new ExcelSheet("CT thử", [["Tiêu đề chương trình"], Header, .. rows])]);

    [Fact]
    public void NhomChon1_PhuongAnLayTinChiCuaNhom()
    {
        var result = Parse(
            Row(null, null, null, null, null, null),
            ["HỌC KỲ 2"],
            Row(2, null, "Lựa chọn (mã nhóm LLLM2) (chọn 1)", 2, "Tự chọn"),
            Row(2, "B701802", "   ↳ Pháp luật Việt Nam đại cương", null, "Phương án tự chọn"),
            Row(2, null, "   ↳ Kỹ năng mềm", null, "Phương án tự chọn"),
            Row(2, "B701303", "Đại số tuyến tính", 3, "Bắt buộc"),
            Row(null, null, "Tổng học kỳ 2", null, null, "Chung", "Tài liệu ghi: 5 TC / 84 tiết"));

        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
        var program = Assert.Single(result.Programs);
        Assert.Equal("Tiêu đề chương trình", program.Note);
        var group = Assert.Single(program.Groups);
        Assert.Equal("LLLM2", group.GroupCode);
        Assert.Equal(2, group.CreditsRequired);
        Assert.Equal(3, program.Entries.Count);
        var softSkills = program.Entries.Single(e => e.Name == "Kỹ năng mềm");
        Assert.Null(softSkills.Code);
        Assert.Same(group, softSkills.Group);
        Assert.Equal((byte)2, softSkills.Credits);
        Assert.Null(program.Entries.Single(e => e.Code == "B701303").Group);
    }

    [Fact]
    public void PhuongAnKhongCoDongNhom_BaoLoi()
    {
        var result = Parse(Row(3, "C700802", "Lý thuyết cơ sở dữ liệu", 2, "Bắt buộc"),
                           Row(3, "C706402", "   ↳ Tối ưu hóa", null, "Phương án tự chọn"));

        var error = Assert.Single(result.Errors);
        Assert.Equal(4, error.Row);
    }

    [Fact]
    public void TongTinChiKhacTaiLieu_CanhBao()
    {
        var result = Parse(Row(1, "B701102", "Giải tích 1", 2, "Bắt buộc"),
                           Row(null, null, "Tổng học kỳ 1", null, null, "Chung", "Tài liệu ghi: 4 TC"));

        Assert.Contains(result.Warnings, w => w.Message.Contains("tính được 2 TC, tài liệu ghi 4 TC"));
    }

    [Fact]
    public void HuongTotNghiep_TinhTongTheoTungHuong()
    {
        var result = Parse(
            Row(9, "C703803", "Thực tập tốt nghiệp", 3, "Bắt buộc", "Làm đồ án TN"),
            Row(9, "C703908", "Đồ án tốt nghiệp", 8, "Bắt buộc", "Làm đồ án TN"),
            Row(9, "C703803", "Thực tập tốt nghiệp", 3, "Bắt buộc", "Thi tốt nghiệp"),
            Row(9, "C706505", "Học phần Tổng hợp ngành", 5, "Bắt buộc", "Thi tốt nghiệp"),
            Row(null, null, "Tổng học kỳ 9 – Làm đồ án TN", null, null, "Làm đồ án TN", "Tài liệu ghi: 11 TC"),
            Row(null, null, "Tổng học kỳ 9 – Thi tốt nghiệp", null, null, "Thi tốt nghiệp", "Tài liệu ghi: 8 TC"));

        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
        Assert.Equal([ProgramRules.Tracks.Thesis, ProgramRules.Tracks.Thesis, ProgramRules.Tracks.Exam, ProgramRules.Tracks.Exam],
            result.Programs[0].Entries.Select(e => e.Track));
    }

    [Fact]
    public void CungMaKhacSoCuoi_Gop_KhacHan_BaoLoi()
    {
        var result = Parse(
            Row(1, "B701004", "Giáo dục thể chất 1", 1, "Bắt buộc"),
            Row(2, "B701004", "Giáo dục thể chất 2", 1, "Bắt buộc"),
            Row(3, "CTKT3", "Cấu trúc dữ liệu và giải thuật", 3, "Bắt buộc"),
            Row(4, "CTKT3", "Quản trị mạng máy tính", 3, "Bắt buộc"));
        var errors = new List<ProgramImportIssue>();
        var warnings = new List<ProgramImportIssue>();

        var merged = ProgramImportService.CheckCodes(result.Programs, errors, warnings);

        Assert.Equal(("Giáo dục thể chất", (byte?)2), merged["B701004"]);
        var error = Assert.Single(errors);
        Assert.Contains("CTKT3", error.Message);
    }

    [Fact]
    public async Task FileKeHoachDaSua_DocDu7ChuongTrinh_KhongLoi()
    {
        // Program.cs đăng ký bảng mã cho ExcelDataReader; test chạy riêng nên đăng ký lại
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "ke-hoach-giang-day-theo-ky.xlsx");
        using var stream = File.OpenRead(path);
        var file = new FormFile(stream, 0, stream.Length, "file", "ke-hoach.xlsx");

        var sheets = await ExcelTableReader.ReadAllSheetsAsync(file, 2000, CancellationToken.None);
        var result = ProgramSheetParser.Parse(sheets);
        var errors = result.Errors.ToList();
        var warnings = result.Warnings.ToList();
        var merged = ProgramImportService.CheckCodes(result.Programs, errors, warnings);

        Assert.Equal(7, result.Programs.Count);
        Assert.Equal(["Tổng hợp", "Nhật ký sửa"], result.Skipped);
        Assert.Empty(errors);
        // Tổng TC mọi học kỳ khớp "Tài liệu ghi"
        Assert.DoesNotContain(warnings, w => w.Message.Contains("tài liệu ghi"));
        Assert.True(merged.ContainsKey("B701004"));

        var attt = result.Programs.Single(p => p.Name == "ATTT - An toàn HTTT");
        var pool = attt.Groups.Single(g => g.SemesterNo == 7);
        Assert.Equal(9, pool.CreditsRequired);
        Assert.Equal(5, pool.OptionCount);
        Assert.Contains(attt.Entries, e => e.Code is null && e.Name == "Pháp luật đại cương");
    }
}
