using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HoTroSinhVien.Services.Chatbot;

public static class PersonalQuestion
{
    public static JsonElement? Parse(string message)
    {
        var normalized = message.ToLowerInvariant().Replace('đ','d').Normalize(NormalizationForm.FormD);
        var value = new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c)
            != UnicodeCategory.NonSpacingMark).ToArray());
        value = Regex.Replace(value.Trim().TrimEnd('?','!','.'), @"\s+", " ");
        bool Has(string pattern) => Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant);
        JsonElement Topic(string topic) => JsonSerializer.SerializeToElement(new { topic });

        if (Has(@"\b(quy che|quy dinh|dieu kien|hoc bong|canh bao|cach tinh|cong thuc|la gi)\b"))
            return null;
        if (Has(@"^(mon nay|mon do) (can dat|may tin chi|bao nhieu tin chi)")) return Topic("course_info");
        var change = Regex.Match(value,
            @"^neu (?:mon )?(.{1,120}?) (?:chi )?(?:duoc|dat) ([abcd]\+?|f)(?: thi)? gpa\b");
        if (change.Success)
            return JsonSerializer.SerializeToElement(new { topic="what_if", course=change.Groups[1].Value,
                grade=change.Groups[2].Value.ToUpperInvariant() });
        if (!Has(@"\b(em|minh|toi|cua ban than|hien tai)\b")) return null;
        if (Has(@"\b(the manh|diem manh|diem yeu|nang luc|hoc tot mon|hoc yeu mon)\b")) return Topic("skills");
        if (Has(@"\btu chon\b")) return Topic("elective");
        if (Has(@"\b(ke hoach gpa|gpa muc tieu|gpa du kien|ke hoach hoc tap)\b")) return Topic("plan");
        if (Has(@"\b(gpa|diem trung binh tich luy)\b") && !Has(@"\b(neu|dat|can|ky|nam|tang|giam)\b|\d"))
            return Topic("gpa");
        return null;
    }
}
