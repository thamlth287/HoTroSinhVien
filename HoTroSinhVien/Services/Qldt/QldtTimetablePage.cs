using System.Text.RegularExpressions;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>Đọc trang "Thời khoá biểu sinh viên" của QLĐT (Reports/Form/StudentTimeTable.aspx).</summary>
public static partial class QldtTimetablePage
{
    public const string Path = KmaQldtClient.Root + "/Reports/Form/StudentTimeTable.aspx";

    public record SemesterOption(string Value, string Text, string? SemesterName, bool Selected);

    public record Result(bool HasSemesterSelect, IReadOnlyList<SemesterOption> Semesters, string? ShownSemester);

    public static Result Parse(string html)
    {
        var doc = KmaQldtClient.Load(html);
        var select = doc.DocumentNode.SelectSingleNode("//select[@name='drpSemester']");
        if (select is null)
        {
            return new Result(false, [], null);
        }

        var options = (select.SelectNodes("./option")?.ToList() ?? [])
            .Select(o =>
            {
                var text = KmaQldtClient.Clean(System.Net.WebUtility.HtmlDecode(o.InnerText)) ?? "";
                var m = OptionRegex().Match(text);
                var name = m.Success ? $"{m.Groups[2].Value}_{m.Groups[3].Value}_{m.Groups[1].Value}" : null;
                return new SemesterOption(o.GetAttributeValue("value", ""), text, name, o.Attributes["selected"] is not null);
            })
            .Where(o => o.Value.Length > 0)
            .ToList();

        var hidden = doc.DocumentNode.SelectSingleNode("//input[@name='hidSemester']")?.GetAttributeValue("value", null)?.Trim();
        var shown = hidden is { Length: > 0 } && Regex.IsMatch(hidden, @"^\d{4}_\d{4}_[1-3]$")
            ? hidden
            : options.FirstOrDefault(o => o.Selected)?.SemesterName;
        return new Result(true, options, shown);
    }

    /// <summary>"1_2026_2027" (kỳ_năm_năm).</summary>
    [GeneratedRegex(@"^\s*([1-3])_(\d{4})_(\d{4})\s*$")]
    private static partial Regex OptionRegex();
}
