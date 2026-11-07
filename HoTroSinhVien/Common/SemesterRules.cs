namespace HoTroSinhVien.Common;

/// <summary>Quy tắc học kỳ (D1).</summary>
public static class SemesterRules
{
    /// <summary>
    /// Tên học kỳ theo cách đặt của trường: &lt;năm đầu&gt;_&lt;năm sau&gt;_&lt;kỳ&gt;.
    /// KMA: kỳ 1 từ đầu tháng 8 đến giữa tháng 1, kỳ 2 từ giữa tháng 1 đến đầu tháng 7,
    /// kỳ 3 là học kỳ hè (có năm có, có năm không), VD 2025_2026_3.
    /// </summary>
    public const string NamePattern = @"^\s*(\d{4})_(\d{4})_([1-3])\s*$";

    public const string NameMessage = "Tên học kỳ có dạng năm_năm_kỳ, VD 2025_2026_1 (kỳ 1 năm học 2025-2026).";

    /// <summary>
    /// "2025_2026_1" -> "Học kỳ 1 năm học 2025-2026"; "2025_2026_3" -> "Học kỳ hè năm học 2025-2026".
    /// Tên không đúng dạng thì giữ nguyên.
    /// </summary>
    public static string DisplayNameOf(string name)
    {
        var match = System.Text.RegularExpressions.Regex.Match(name, NamePattern);
        if (!match.Success)
        {
            return name;
        }

        var term = match.Groups[3].Value == "3" ? "hè" : match.Groups[3].Value;
        return $"Học kỳ {term} năm học {match.Groups[1].Value}-{match.Groups[2].Value}";
    }

    /// <summary>
    /// Tách tên học kỳ thành năm học và kỳ: "2025_2026_1" -> ("2025-2026", 1).
    /// Module GPA lọc và hiển thị theo năm học/kỳ, không lưu thêm cột riêng.
    /// </summary>
    public static bool TryParseName(string name, out string academicYear, out byte termNo)
    {
        var match = System.Text.RegularExpressions.Regex.Match(name, NamePattern);
        academicYear = match.Success ? $"{match.Groups[1].Value}-{match.Groups[2].Value}" : string.Empty;
        termNo = match.Success ? byte.Parse(match.Groups[3].Value) : (byte)0;
        return match.Success;
    }

    /// <summary>Học kỳ dài nhất (tuần). HK chính của KMA khoảng 20 tuần.</summary>
    public const int MaxWeeks = 30;

    /// <summary>Số tuần của học kỳ (bắt đầu thứ Hai, kết thúc Chủ nhật).</summary>
    public static int WeeksBetween(DateOnly start, DateOnly end) => (end.DayNumber - start.DayNumber + 1) / 7;

    /// <summary>Tuần thứ mấy của học kỳ chứa ngày date (1, 2, ...). Ngày ngoài học kỳ -> null.</summary>
    public static int? WeekOf(DateOnly start, DateOnly end, DateOnly date) =>
        date < start || date > end ? null : (date.DayNumber - start.DayNumber) / 7 + 1;
}
