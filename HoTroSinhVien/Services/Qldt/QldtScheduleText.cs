using System.Globalization;
using System.Text.RegularExpressions;
using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Services.Academic;

namespace HoTroSinhVien.Services.Qldt;

/// <summary>
/// Đổi cột "Thời gian" của QLĐT thành các buổi học theo tuần (D4.4). Ví dụ:
///   Từ 10/08/2026 đến 30/08/2026: (1)
///      Thứ 5 tiết 7,8,9 (LT)
///   Từ 21/09/2026 đến 11/10/2026: (4)
///      Thứ 3 tiết 7,8,9 (LT)
///      Thứ 5 tiết 7,8,9 (LT)
/// Tuần = (ngày - ngày bắt đầu học kỳ) / 7 + 1, giống D3. Các tuần liền nhau cùng thứ/tiết/phòng được gộp lại.
/// </summary>
public static partial class QldtScheduleText
{
    public static (List<SectionSession> Sessions, List<string> Problems) Parse(
        string timeText, DateOnly semesterStart, int semesterWeeks, string? room)
    {
        var sessions = new List<SectionSession>();
        var problems = new List<string>();
        int? fromWeek = null, toWeek = null;

        foreach (var raw in timeText.Split('\n'))
        {
            var line = raw.Trim();
            var range = RangeRegex().Match(line);
            if (range.Success)
            {
                fromWeek = WeekOf(range.Groups[1].Value, semesterStart);
                toWeek = WeekOf(range.Groups[2].Value, semesterStart);
                if (fromWeek is null || toWeek is null || fromWeek < 1 || toWeek > semesterWeeks || toWeek < fromWeek)
                {
                    problems.Add($"khoảng ngày \"{line.TrimEnd(':', ' ')}\" nằm ngoài học kỳ");
                    fromWeek = toWeek = null;
                }
                continue;
            }

            var slot = SlotRegex().Match(line);
            if (!slot.Success)
            {
                continue;
            }
            if (fromWeek is null || toWeek is null)
            {
                problems.Add($"buổi \"{line}\" không có khoảng ngày hợp lệ");
                continue;
            }

            var day = DayOf(slot.Groups[1].Value);
            var periods = slot.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => byte.TryParse(p, out var b) ? b : (byte)0).Where(p => p > 0).Distinct().OrderBy(p => p).ToList();
            if (day is null || periods.Count == 0 || periods[0] < SectionRules.MinPeriod || periods[^1] > SectionRules.MaxPeriod)
            {
                problems.Add($"không hiểu buổi \"{line}\"");
                continue;
            }

            var type = slot.Groups[3].Value.Trim().ToUpperInvariant().StartsWith("TH")
                ? SectionRules.SessionTypes.Practice
                : SectionRules.SessionTypes.Theory;

            // Tiết không liền nhau (hiếm, VD "1,2,4") -> tách thành nhiều buổi liền mạch
            var start = periods[0];
            for (var i = 1; i <= periods.Count; i++)
            {
                if (i == periods.Count || periods[i] != periods[i - 1] + 1)
                {
                    sessions.Add(new SectionSession
                    {
                        DayOfWeek = day.Value,
                        StartPeriod = start,
                        EndPeriod = periods[i - 1],
                        Room = room,
                        SessionType = type,
                        StartWeek = (byte)fromWeek.Value,
                        EndWeek = (byte)toWeek.Value
                    });
                    if (i < periods.Count) start = periods[i];
                }
            }
        }

        SectionImportService.MergeConsecutiveWeeks(sessions);
        return (sessions, problems);
    }

    private static int? WeekOf(string date, DateOnly semesterStart) =>
        DateOnly.TryParseExact(date, "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? (int)Math.Floor((d.DayNumber - semesterStart.DayNumber) / 7.0) + 1
            : null;

    private static byte? DayOf(string text)
    {
        var t = text.Trim().ToUpperInvariant();
        if (t is "CN" or "CHỦ NHẬT" or "8") return 8;
        return byte.TryParse(t, out var d) && d >= SectionRules.MinDay && d <= 7 ? d : null;
    }

    [GeneratedRegex(@"Từ\s*(\d{1,2}/\d{1,2}/\d{4})\s*đến\s*(\d{1,2}/\d{1,2}/\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"^(?:Thứ\s*)?(\d|CN|Chủ\s*nhật)\s*,?\s*tiết\s*([\d,\s]+?)\s*(?:\(([^)]*)\))?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex SlotRegex();
}
