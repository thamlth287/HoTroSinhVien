using System.Text.RegularExpressions;

namespace HoTroSinhVien.Services.Chatbot;

public sealed record ScheduleWindow(DateOnly Date, bool WholeWeek, string Period);

public static class ChatDateParser
{
    private const string Day = @"\b(thu ?([2-7]|hai|ba|tu|nam|sau|bay)|chu nhat|cn|t[2-7])\b";
    private const string Numeric = @"\b(\d{1,2})(?:[./-]| thang )(\d{1,2})(?:(?:[./-]| nam )(\d{4}))?\b";
    public static bool HasTime(string text) => Regex.IsMatch(text, Day) ||
        Regex.IsMatch(text, Numeric) ||
        Regex.IsMatch(text, @"\b(hom nay|mai|mot ngay nua|ngay kia|ngay mot|hom qua|tuan|sang|chieu|buoitoi|toi nay|buoi toi)\b");

    // Input has already been normalized by PersonalQuestion.
    public static ScheduleWindow? Parse(string text, DateOnly today)
    {
        bool Has(string pattern) => Regex.IsMatch(text, pattern);
        var period = Has(@"\bsang\b") ? "sáng" : Has(@"\bchieu\b") ? "chiều" :
            Has(@"\b(buoitoi|buoi toi|toi nay|toi mai|toi thu|toi chu nhat)\b") ? "tối" : "";
        var date = Regex.Match(text, Numeric);
        if (date.Success && !Has(@"\d[./-]\d{1,2}[./-]\d{1,3}\b"))
        {
            var year = date.Groups[3].Success ? int.Parse(date.Groups[3].Value) : today.Year;
            var month = int.Parse(date.Groups[2].Value);
            var day = int.Parse(date.Groups[1].Value);
            if (year < 2000 || year > 2100 || month is < 1 or > 12 ||
                day < 1 || day > DateTime.DaysInMonth(year,month)) return null;
            return new(new DateOnly(year,month,day),false,period);
        }
        if (Has(@"\d[./-]\d|\bngay \d|\bthang \d|\btuan \d")) return null;
        var weekday=Regex.Match(text,Day);
        var offset=Has(@"\btuan (sau|toi|ke tiep)\b") ? 7 : Has(@"\btuan (truoc|vua roi)\b") ? -7 : 0;
        if (weekday.Success || Has(@"\btuan\b"))
        {
            var monday=today.AddDays(-(((int)today.DayOfWeek+6)%7)+offset);
            if (!weekday.Success) return new(monday,true,period);
            int index=weekday.Value.Replace(" ","") switch
            {
                "thu2" or "thuhai" or "t2"=>0, "thu3" or "thuba" or "t3"=>1,
                "thu4" or "thutu" or "t4"=>2, "thu5" or "thunam" or "t5"=>3,
                "thu6" or "thusau" or "t6"=>4, "thu7" or "thubay" or "t7"=>5, _=>6
            };
            return new(monday.AddDays(index),false,period);
        }
        int days=Has(@"\b(ngay kia|ngay mot|ngay mot nua)\b") ? 2 :
            Has(@"\b(mai|mot ngay nua)\b") ? 1 : Has(@"\bhom qua\b") ? -1 : 0;
        return new(today.AddDays(days),false,period);
    }
}
