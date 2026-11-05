namespace HoTroSinhVien.Common;

/// <summary>Quy tắc học kỳ (D1).</summary>
public static class SemesterRules
{
    /// <summary>
    /// Tên học kỳ theo cách đặt của trường: &lt;năm đầu&gt;_&lt;năm sau&gt;_&lt;kỳ&gt;, VD 2025_2026_1 (kỳ 1), 2025_2026_2 (kỳ 2).
    /// Kỳ 3 dành cho học kỳ phụ (hè) nếu có.
    /// </summary>
    public const string NamePattern = @"^\s*(\d{4})_(\d{4})_([1-3])\s*$";

    public const string NameMessage = "Tên học kỳ có dạng năm_năm_kỳ, VD 2025_2026_1 (kỳ 1 năm học 2025-2026).";

    /// <summary>"2025_2026_1" -> "Học kỳ 1 năm học 2025-2026". Tên không đúng dạng thì giữ nguyên.</summary>
    public static string DisplayNameOf(string name)
    {
        var match = System.Text.RegularExpressions.Regex.Match(name, NamePattern);
        return match.Success
            ? $"Học kỳ {match.Groups[3].Value} năm học {match.Groups[1].Value}-{match.Groups[2].Value}"
            : name;
    }
    /// <summary>Học kỳ dài nhất (tuần). HK chính của KMA khoảng 20 tuần.</summary>
    public const int MaxWeeks = 30;

    /// <summary>Số tuần của học kỳ (bắt đầu thứ Hai, kết thúc Chủ nhật).</summary>
    public static int WeeksBetween(DateOnly start, DateOnly end) => (end.DayNumber - start.DayNumber + 1) / 7;

    /// <summary>Tuần thứ mấy của học kỳ chứa ngày date (1, 2, ...). Ngày ngoài học kỳ -> null.</summary>
    public static int? WeekOf(DateOnly start, DateOnly end, DateOnly date) =>
        date < start || date > end ? null : (date.DayNumber - start.DayNumber) / 7 + 1;
}