//check
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>Đọc trang "Thời khoá biểu sinh viên" của QLĐT (Reports/Form/StudentTimeTable.aspx).</summary>
public static partial class QldtTimetablePage
{
    public const string Path = KmaQldtClient.StudentTimeTablePath;

    public record SemesterOption(string Value, string Text, string? SemesterName, bool Selected);

    public record Result(bool HasSemesterSelect, IReadOnlyList<SemesterOption> Semesters, string? ShownSemester)
    {
        public string SemesterFieldName { get; init; } = "drpSemester";
        public string? SelectedSemester { get; init; }
        public string? HiddenSemester { get; init; }
        public string? CaptionSemester { get; init; }

        // QLĐT có thể giữ hidSemester của kỳ cũ sau postback.
        // Xác minh kỳ đang chọn và tiêu đề của bảng kết quả; hidden chỉ dùng để chẩn đoán.
        public bool IsShowing(string expected) => HasSemesterSelect
            && SelectedSemester == expected
            && CaptionSemester == expected;
    }

    // Hỗ trợ cả tên control trực tiếp và UniqueID WebForms (ví dụ ctl00$...$drpSemester).
    private static HtmlNode? FindControl(HtmlNode root, string tag, string name) =>
        (root.SelectNodes($"//{tag}[@name]") ?? Enumerable.Empty<HtmlNode>())
            .FirstOrDefault(n =>
            {
                var field = n.GetAttributeValue("name", "");
                return field == name || field.EndsWith("$" + name, StringComparison.Ordinal);
            });

    public static Result Parse(string html)
    {
        var doc = KmaQldtClient.Load(html);
        var select = FindControl(doc.DocumentNode, "select", "drpSemester");
        if (select is null)
        {
            return new Result(false, [], null);
        }

        var options = (select.SelectNodes(".//option")?.ToList() ?? [])
            .Select(o =>
            {
                var text = KmaQldtClient.Clean(o.InnerText) ?? "";
                var value = System.Net.WebUtility.HtmlDecode(o.GetAttributeValue("value", text));
                var name = NormalizeSemester(text) ?? NormalizeSemester(value);
                return new SemesterOption(value, text, name, o.Attributes["selected"] is not null);
            })
            .ToList();

        var hidden = FindControl(doc.DocumentNode, "input", "hidSemester")?.GetAttributeValue("value", "");
        var selected = options.FirstOrDefault(o => o.Selected) ?? options.FirstOrDefault();
        var hiddenName = NormalizeSemester(hidden);
        var caption = KmaQldtClient.Clean(doc.DocumentNode.SelectSingleNode("//*[@id='lblSemester']")?.InnerText);
        var match = Regex.Match(caption ?? "", @"Học\s*kỳ\s*([1-3])\s*Năm\s*học\s*(\d{4})\s*[_-]\s*(\d{4})", RegexOptions.IgnoreCase);
        var captionName = match.Success
            ? $"{match.Groups[2].Value}_{match.Groups[3].Value}_{match.Groups[1].Value}"
            : null;
        var shown = captionName ?? selected?.SemesterName ?? hiddenName;
        return new Result(true, options.Where(o => o.Value.Length > 0).ToList(), shown)
        {
            SemesterFieldName = select.GetAttributeValue("name", "drpSemester"),
            SelectedSemester = selected?.SemesterName,
            HiddenSemester = hiddenName,
            CaptionSemester = captionName
        };
    }

    /// <summary>Chuẩn bị postback đổi học kỳ, giống thao tác trên trình duyệt.</summary>
    public static Dictionary<string, string> BuildSemesterForm(HtmlDocument doc, Result page, SemesterOption option)
    {
        var form = KmaQldtClient.ReadFormFields(doc);
        // Select rỗng (ví dụ drpTerm khi kỳ tới chưa có đợt học) không được trình duyệt gửi.
        foreach (var select in doc.DocumentNode.SelectNodes("//form//select[@name]") ?? Enumerable.Empty<HtmlNode>())
        {
            if (select.SelectSingleNode(".//option") is null)
                form.Remove(select.GetAttributeValue("name", ""));
        }
        // Chỉ đổi lựa chọn học kỳ, không tự sửa hidSemester/hidTerm hay bấm xuất Excel.
        form.Remove("btnView");
        form[page.SemesterFieldName] = option.Value;
        form["__EVENTTARGET"] = page.SemesterFieldName;
        form["__EVENTARGUMENT"] = "";
        return form;
    }

    /// <summary>Chuẩn hóa kỳ_năm_năm hoặc năm_năm_kỳ về định dạng của CSDL.</summary>
    private static string? NormalizeSemester(string? value)
    {
        var text = value?.Trim() ?? "";
        if (Regex.IsMatch(text, @"^\d{4}_\d{4}_[1-3]$")) return text;
        var m = OptionRegex().Match(text);
        return m.Success ? $"{m.Groups[2].Value}_{m.Groups[3].Value}_{m.Groups[1].Value}" : null;
    }

    /// <summary>"1_2026_2027" (kỳ_năm_năm).</summary>
    [GeneratedRegex(@"^\s*([1-3])_(\d{4})_(\d{4})\s*$")]
    private static partial Regex OptionRegex();
}
