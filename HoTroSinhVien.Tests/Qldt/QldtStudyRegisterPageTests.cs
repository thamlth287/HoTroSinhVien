using HoTroSinhVien.Services.Qldt;

namespace HoTroSinhVien.Tests.Qldt;

/// <summary>
/// Đọc trang Đăng ký học QLĐT sau khi bấm "Hiển thị lớp".
/// Mẫu HTML rút gọn theo cấu trúc trang thật ngày 26/11/2026, đã bỏ VIEWSTATE và mọi thông tin cá nhân.
/// </summary>
public class QldtStudyRegisterPageTests
{
    private const string CourseA = "AAAA0000000000000000000000000001";
    private const string CourseB = "BBBB0000000000000000000000000002";

    private static string Row(int i, string section, string code, string slot) => $"""
        <tr class="cssRangeItem2" style="height:20px;">
          <td align="center"><span id="gridRegistration_lblOrder_{i}">{i + 1}</span></td>
          <td align="center" valign="middle">
            <input type="radio" id="rdiSelect" name="{code}{i + 1}" onclick="SelectCourse(this);" value="70">
            <span style="visibility:hidden"><input id="gridRegistration_chkSelect_{i}" type="checkbox" name="gridRegistration$ctl0{i + 2}$chkSelect"></span>
            <input name="gridRegistration$ctl0{i + 2}$hidMultiStudyTypeClass" type="hidden" value="2,">
          </td>
          <td style="font-weight:bold;"><span id="gridRegistration_lblCourseClass_{i}">{section}</span></td>
          <td><span id="gridRegistration_lblCourseName_{i}">{code}</span></td>
          <td> Từ 19/04/2027 đến 25/04/2027: <b>(1)</b><br>&nbsp;&nbsp;&nbsp;<b>Thứ 3 tiết {slot} (LT)</b><br>Từ 03/05/2027 đến 06/06/2027: <b>(2)</b><br>&nbsp;&nbsp;&nbsp;<b>Thứ 3 tiết {slot} (LT)</b><br> </td>
          <td> 601-TA1 TA1- 8T-HN </td>
          <td> </td>
          <td align="center">70</td>
          <td align="center">0</td>
        </tr>
        """;

    private static string Page(string rows, string selected = CourseA, string error = "") => $"""
        <html><body>
        <form method="post" action="./StudyRegister.aspx" id="Form1">
          <input type="hidden" name="__VIEWSTATE" value="vs">
          <span id="lblErrorInfo" style="color:Red;">{error}</span>
          <span id="lblTitle">Danh sách lớp học phần có thể đăng ký học kỳ 2 năm học 2026_2027 đợt học 1</span>
          <select name="drpCourse" id="drpCourse">
            <option value="">Chọn học phần để hiển thị các lớp học</option>
            <option {(selected == CourseA ? "selected=\"selected\" " : "")}value="{CourseA}">Môn thử A (3 TC)</option>
            <option {(selected == CourseB ? "selected=\"selected\" " : "")}value="{CourseB}">Môn thử B (2 TC)</option>
          </select>
          <input type="submit" name="btnViewCourseClass" value="Hiển thị lớp">
          <table cellspacing="0" rules="all" id="gridRegistration">
            <tr class="cssListHeader">
              <td>STT</td><td>Chọn</td><td>Lớp học phần</td><td>Học phần</td><td>Thời gian</td>
              <td>Địa điểm</td><td>Giảng viên</td><td>Sĩ số</td><td>Ðã ÐK</td>
            </tr>
            {rows}
          </table>
          <input name="hidCourseId" type="hidden" value="{selected}">
        </form>
        </body></html>
        """;

    [Fact]
    public void BangLopThat_DocDuMaHpThoiGianSiSo()
    {
        var html = Page(Row(0, "Môn thử A-2-26 (C802)", "CTCTHT13", "10,11,12") + Row(1, "Môn thử A-2-26 (C801)", "CTCTHT13", "4,5,6"));

        var rows = QldtStudyRegisterPage.ParseClassGrid(html, "gridRegistration");

        Assert.Equal(2, rows.Count);
        Assert.Equal("Môn thử A-2-26 (C802)", rows[0].SectionCode);
        Assert.Equal("CTCTHT13", rows[0].CourseCode);
        Assert.Equal((short)70, rows[0].Capacity);
        Assert.Equal("601-TA1 TA1- 8T-HN", rows[0].Location);
        Assert.Contains("Thứ 3 tiết 4,5,6 (LT)", rows[1].TimeText);
        Assert.Equal(4, rows[1].TimeText.Split('\n').Length);   // 2 giai đoạn x (dòng ngày + dòng tiết)
    }

    [Fact]
    public void DocForm_KhongGuiNutChonChuaChon_KhongGuiOBiKhoa()
    {
        var html = Page(Row(0, "Môn thử A-2-26 (C802)", "CTCTHT13", "1,2,3"))
            .Replace("<input name=\"hidCourseId\"", "<input type=\"radio\" name=\"daChon\" value=\"1\" checked><input name=\"oKhoa\" value=\"x\" disabled><input name=\"hidCourseId\"");

        var form = KmaQldtClient.ReadFormFields(KmaQldtClient.Load(html));

        Assert.DoesNotContain("CTCTHT131", form.Keys);          // nút chọn lớp chưa chọn: trình duyệt không gửi
        Assert.DoesNotContain("oKhoa", form.Keys);
        Assert.Equal("1", form["daChon"]);
        Assert.Equal(CourseA, form["drpCourse"]);
        Assert.Equal("vs", form["__VIEWSTATE"]);
        Assert.DoesNotContain("btnViewCourseClass", form.Keys);  // nút bấm do code tự thêm khi gửi
        Assert.DoesNotContain("gridRegistration$ctl02$chkSelect", form.Keys);
    }

    [Theory]
    [InlineData("./StudyRegister.aspx", "https://qldt.actvn.edu.vn/CMCSoft.IU.Web.info/StudyRegister/StudyRegister.aspx")]
    [InlineData("", "https://qldt.actvn.edu.vn/CMCSoft.IU.Web.info/StudyRegister/StudyRegister.aspx")]
    [InlineData("https://may-khac.vn/x.aspx", "https://qldt.actvn.edu.vn/CMCSoft.IU.Web.info/StudyRegister/StudyRegister.aspx")]
    [InlineData("/CMCSoft.IU.Web.Info/StudyRegister/StudyRegister.aspx?a=1", "https://qldt.actvn.edu.vn/CMCSoft.IU.Web.Info/StudyRegister/StudyRegister.aspx?a=1")]
    public void DiaChiGuiForm_TheoActionCuaForm(string action, string expected)
    {
        var page = new Uri("https://qldt.actvn.edu.vn/CMCSoft.IU.Web.info/StudyRegister/StudyRegister.aspx");
        var doc = KmaQldtClient.Load($"<form method=\"post\" action=\"{action}\"></form>");

        Assert.Equal(expected, KmaQldtClient.FormAction(doc, page).ToString());
    }

    [Fact]
    public void TrangKhongCoLop_QldtBaoLoi_NeuLoiCuaQldt()
    {
        var reason = QldtStudyRegisterPage.DescribeEmptyClassPage(Page("", error: "Ngoài thời gian đăng ký"), "gridRegistration", CourseA);
        Assert.Equal("QLĐT báo \"Ngoài thời gian đăng ký\"", reason);
    }

    [Fact]
    public void TrangKhongCoLop_ChuaChonMon_BaoQldtKhongNhanMon()
    {
        var reason = QldtStudyRegisterPage.DescribeEmptyClassPage(Page("", selected: ""), "gridRegistration", CourseA);
        Assert.Contains("không nhận môn", reason);
    }

    [Fact]
    public void TrangKhongCoLop_DangChonMonKhac_BaoMonKhac()
    {
        var reason = QldtStudyRegisterPage.DescribeEmptyClassPage(Page("", selected: CourseB), "gridRegistration", CourseA);
        Assert.Contains("môn khác", reason);
    }

    [Fact]
    public void TrangKhongCoLop_DungMonBangTrong_BaoBangTrong()
    {
        var reason = QldtStudyRegisterPage.DescribeEmptyClassPage(Page(""), "gridRegistration", CourseA);
        Assert.Equal("bảng lớp trên QLĐT trống", reason);
    }

    [Fact]
    public void TrangCoDongNhungDoiTieuDe_BaoKhongDocDuoc()
    {
        var html = Page(Row(0, "Môn thử A-2-26 (C802)", "CTCTHT13", "1,2,3")).Replace("<td>Thời gian</td>", "<td>Lịch</td>");

        Assert.Empty(QldtStudyRegisterPage.ParseClassGrid(html, "gridRegistration"));
        Assert.Contains("không đọc được", QldtStudyRegisterPage.DescribeEmptyClassPage(html, "gridRegistration", CourseA));
    }
}
