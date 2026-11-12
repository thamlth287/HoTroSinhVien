using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.Planning;

public static class CustomSessionRules
{
    /// <summary>Tuần không vượt quá học kỳ; các buổi của cùng một mục không chồng nhau.</summary>
    public static void Validate(IReadOnlyList<SessionRequest> sessions, int weeks, string semesterName)
    {
        for (var i = 0; i < sessions.Count; i++)
        {
            if (sessions[i].EndWeek > weeks)
            {
                throw new BusinessRuleException($"Buổi {i + 1}: học kỳ {semesterName} chỉ có {weeks} tuần.");
            }

            for (var j = 0; j < i; j++)
            {
                var a = sessions[i];
                var b = sessions[j];
                if (a.DayOfWeek == b.DayOfWeek && a.StartPeriod <= b.EndPeriod && b.StartPeriod <= a.EndPeriod
                    && a.StartWeek <= b.EndWeek && b.StartWeek <= a.EndWeek)
                {
                    throw new BusinessRuleException(
                        $"Buổi {j + 1} và buổi {i + 1} trùng nhau ({SectionRules.DayName(a.DayOfWeek)}, tiết và tuần giao nhau).");
                }
            }
        }
    }

    /// <summary>Chuỗi rỗng -> null, gộp khoảng trắng.</summary>
    public static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : PlanRules.Normalize(value);
}
