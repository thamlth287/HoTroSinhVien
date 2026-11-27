using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>Đọc trang Đăng ký học của QLĐT (StudyRegister/StudyRegister.aspx).</summary>
public static partial class QldtStudyRegisterPage
{
    public const string Path = KmaQldtClient.Root + "/StudyRegister/StudyRegister.aspx";

    public record CourseOption(string QldtValue, string Name, byte? Credits);

    public record RegisteredClass(string SectionCode, string CourseCode);

    public record Result(
        int? Term,
        string? AcademicYear,
        IReadOnlyList<CourseOption> Courses,
        IReadOnlyList<RegisteredClass> Registered,
        bool HasCourseSelect,
        string? RegistrationPeriod);

    public static Result Parse(string html)
    {
        var doc = KmaQldtClient.Load(html);
        var root = doc.DocumentNode;

        // Học kỳ từ tiêu đề
        int? term = null;
        string? year = null;
        var title = Text(root.SelectSingleNode("//*[@id='lblTitle']"));
        var m = TitleRegex().Match(title ?? "");
        if (m.Success)
        {
            term = int.Parse(m.Groups[1].Value);
            year = $"{m.Groups[2].Value}_{m.Groups[3].Value}";
        }

        // Môn được đăng ký
        var select = root.SelectSingleNode("//select[@name='drpCourse']");
        var courses = new List<CourseOption>();
        foreach (var option in select?.SelectNodes("./option") ?? Enumerable.Empty<HtmlNode>())
        {
            var value = option.GetAttributeValue("value", "").Trim();
            var text = Text(option);
            if (value.Length == 0 || string.IsNullOrEmpty(text))
            {
                continue;   // dòng "Chọn học phần để hiển thị các lớp học"
            }

            var cm = CourseTextRegex().Match(text);
            var name = cm.Success ? cm.Groups[1].Value.Trim() : text;
            byte? credits = cm.Success && byte.TryParse(cm.Groups[2].Value, out var c) ? c : null;
            if (courses.All(x => x.QldtValue != value))
            {
                courses.Add(new CourseOption(value, name, credits));
            }
        }

        // Lớp đã đăng ký
        var registered = new List<RegisteredClass>();
        for (var i = 0; ; i++)
        {
            var section = Text(root.SelectSingleNode($"//*[@id='gridRegistered_lblCourseClass_{i}']"));
            if (section is null)
            {
                break;
            }
            var code = Text(root.SelectSingleNode($"//*[@id='gridRegistered_lblCourseCode_{i}']")) ?? "";
            registered.Add(new RegisteredClass(section, code.ToUpperInvariant()));
        }

        var period = Text(root.SelectSingleNode("//*[@id='lblDuration']"));
        return new Result(term, year, courses, registered, select is not null, string.IsNullOrEmpty(period) ? null : period);
    }

    /// <summary>Một dòng lớp trong bảng lớp của QLĐT (bảng lớp có thể đăng ký hoặc bảng lớp đã đăng ký).</summary>
    public record ClassRow(
        string SectionCode,
        string CourseCode,
        string TimeText,
        string? Location,
        string? Lecturer,
        short? Capacity,
        string? QldtCourseValue,
        byte? Credits = null);

    /// <summary>Đọc bảng lớp (gridRegistration / gridRegistered) THEO TIÊU ĐỀ CỘT</summary>
    public static List<ClassRow> ParseClassGrid(string html, string gridId)
    {
        var doc = KmaQldtClient.Load(html);
        var table = doc.DocumentNode.SelectSingleNode($"//table[@id='{gridId}']");
        var rows = new List<ClassRow>();
        if (table is null)
        {
            return rows;
        }

        var trs = table.SelectNodes("./tr|./tbody/tr")?.ToList() ?? [];
        if (trs.Count == 0)
        {
            return rows;
        }

        // Tiêu đề cột.
        var headers = trs[0].SelectNodes("./td|./th")?
            .Select(c => (Text(c) ?? "").Replace('Ð', 'Đ').Replace('ð', 'đ').ToLowerInvariant()).ToList() ?? [];
        int Col(Func<string, bool> match) => headers.FindIndex(h => match(h));
        var sectionCol = Col(h => h.Contains("lớp học phần"));
        var courseCol = Col(h => h == "học phần" || h == "mã học phần");
        var timeCol = Col(h => h.Contains("thời gian"));
        var placeCol = Col(h => h.Contains("địa điểm"));
        var lecturerCol = Col(h => h.Contains("giảng viên"));
        var capacityCol = Col(h => h.Contains("sĩ số"));
        var creditsCol = Col(h => h == "số tc" || h == "tín chỉ" || h == "số tín chỉ");
        if (sectionCol < 0 || courseCol < 0 || timeCol < 0)
        {
            return rows;
        }

        foreach (var tr in trs.Skip(1))
        {
            var cells = tr.SelectNodes("./td")?.ToList();
            if (cells is null || cells.Count <= Math.Max(sectionCol, Math.Max(courseCol, timeCol)))
            {
                continue;   // dòng phân nhóm / dòng trống
            }

            var section = Text(cells[sectionCol]);
            var code = Text(cells[courseCol]);
            var time = MultilineText(cells[timeCol]);
            if (string.IsNullOrEmpty(section) || string.IsNullOrEmpty(code) || string.IsNullOrEmpty(time))
            {
                continue;
            }

            string? Cell(int i, bool multiline = false) =>
                i >= 0 && i < cells.Count ? (multiline ? MultilineText(cells[i]) : Text(cells[i])) : null;

            var lecturer = Cell(lecturerCol, multiline: true)?.Replace("\n", ", ");
            short? capacity = short.TryParse(Cell(capacityCol), out var cap) ? cap : null;
            var hidden = tr.SelectSingleNode(".//input[@id='hidRgsCourseId']")?.GetAttributeValue("value", null);

            byte? credits = byte.TryParse(Cell(creditsCol), out var tc) && tc is > 0 and <= 20 ? tc : null;

            rows.Add(new ClassRow(section, code.ToUpperInvariant(), time, Cell(placeCol), lecturer, capacity, hidden, credits));
        }
        return rows;
    }

    /// <summary>
    /// Trang trả về sau khi bấm "Hiển thị lớp" mà không đọc được lớp nào: vì sao?
    /// Chỉ nêu cấu trúc trang và lời báo của QLĐT, không chứa dữ liệu cá nhân.
    /// </summary>
    public static string DescribeEmptyClassPage(string html, string gridId, string expectedCourseValue)
    {
        var root = KmaQldtClient.Load(html).DocumentNode;
        var error = Text(root.SelectSingleNode("//*[@id='lblErrorInfo']"));
        if (!string.IsNullOrEmpty(error))
        {
            return $"QLĐT báo \"{(error.Length > 150 ? error[..150] + "..." : error)}\"";
        }
        if (root.SelectSingleNode("//input[@name='txtPassword']") is not null)
        {
            return "QLĐT trả về trang đăng nhập (phiên đã hết)";
        }
        var select = root.SelectSingleNode("//select[@name='drpCourse']");
        if (select is null)
        {
            return "trang trả về không có ô chọn học phần";
        }
        var chosen = select.SelectSingleNode("./option[@selected]")?.GetAttributeValue("value", "") ?? "";
        if (!chosen.Equals(expectedCourseValue, StringComparison.OrdinalIgnoreCase))
        {
            return chosen.Length == 0 ? "QLĐT không nhận môn đã chọn (trang trả về chưa chọn môn nào)" : "QLĐT trả về lớp của môn khác";
        }
        var table = root.SelectSingleNode($"//table[@id='{gridId}']");
        if (table is null)
        {
            return "trang trả về không có bảng lớp";
        }
        var count = table.SelectNodes("./tr|./tbody/tr")?.Count ?? 0;
        return count <= 1
            ? "bảng lớp trên QLĐT trống"
            : $"bảng lớp có {count - 1} dòng nhưng không đọc được (tiêu đề cột đã đổi?)";
    }

    /// <summary>Chữ trong ô, giữ xuống dòng ở các thẻ br (mỗi dòng đã gộp khoảng trắng).</summary>
    private static string? MultilineText(HtmlNode node)
    {
        var html = BrRegex().Replace(node.InnerHtml, "\n");
        var text = KmaQldtClient.Load(html).DocumentNode.InnerText;
        var lines = System.Net.WebUtility.HtmlDecode(text)
            .Split('\n')
            .Select(l => KmaQldtClient.Clean(l)?.Normalize(NormalizationForm.FormC))
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BrRegex();

    /// <summary>Lấy chữ của thẻ: giải mã HTML, gộp khoảng trắng, chuẩn hoá Unicode dựng sẵn (NFC).</summary>
    private static string? Text(HtmlNode? node)
    {
        var text = KmaQldtClient.Clean(node?.InnerText);
        return text?.Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"học\s*kỳ\s*(\d)\s*năm\s*học\s*(\d{4})\s*[_-]\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^(.*?)\s*\(\s*(\d+)\s*TC\s*\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CourseTextRegex();
}
