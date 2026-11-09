using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Services.Planning;

/// <summary>
/// Tìm chỗ trùng lịch giữa các mục trong một phương án (lớp của trường và môn cá nhân).
/// Hai buổi trùng khi: cùng thứ, khoảng tiết giao nhau VÀ khoảng tuần giao nhau.
/// (Hai mục học cùng giờ nhưng ở các tuần khác nhau thì KHÔNG trùng.)
/// </summary>
public static class PlanConflictFinder
{
    private sealed record Slot(byte Day, byte StartPeriod, byte EndPeriod, byte StartWeek, byte EndWeek);

    private sealed record Item(PlanItemRef Ref, IReadOnlyList<Slot> Slots);

    public static List<PlanConflictResponse> Find(
        IReadOnlyList<SectionResponse> sections, IReadOnlyList<CustomCourseResponse> customCourses)
    {
        var items = sections
            .Select(s => new Item(new PlanItemRef(PlanRules.ItemKinds.Section, s.Id, s.SectionCode),
                s.Sessions.Select(x => new Slot(x.DayOfWeek, x.StartPeriod, x.EndPeriod, x.StartWeek, x.EndWeek)).ToList()))
            .Concat(customCourses.Select(c => new Item(new PlanItemRef(PlanRules.ItemKinds.Custom, c.Id, c.Name),
                c.Sessions.Select(x => new Slot(x.DayOfWeek, x.StartPeriod, x.EndPeriod, x.StartWeek, x.EndWeek)).ToList())))
            .ToList();

        var conflicts = new List<PlanConflictResponse>();
        for (var i = 0; i < items.Count; i++)
        {
            for (var j = i + 1; j < items.Count; j++)
            {
                foreach (var a in items[i].Slots)
                {
                    foreach (var b in items[j].Slots)
                    {
                        if (a.Day != b.Day
                            || a.StartPeriod > b.EndPeriod || b.StartPeriod > a.EndPeriod
                            || a.StartWeek > b.EndWeek || b.StartWeek > a.EndWeek)
                        {
                            continue;
                        }

                        conflicts.Add(new PlanConflictResponse(
                            items[i].Ref, items[j].Ref, a.Day, SectionRules.DayName(a.Day),
                            Math.Max(a.StartPeriod, b.StartPeriod), Math.Min(a.EndPeriod, b.EndPeriod),
                            Math.Max(a.StartWeek, b.StartWeek), Math.Min(a.EndWeek, b.EndWeek)));
                    }
                }
            }
        }

        return conflicts
            .OrderBy(c => c.FromWeek).ThenBy(c => c.DayOfWeek).ThenBy(c => c.FromPeriod)
            .ToList();
    }

    /// <summary>Tổng tín chỉ các lớp của trường, mỗi môn tính 1 lần; môn chưa rõ tín chỉ không tính.</summary>
    public static int TotalCredits(IEnumerable<SectionResponse> sections) =>
        sections.GroupBy(s => s.CourseId).Sum(g => g.First().Credits ?? 0);
}
