using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Ghép môn chưa có mã (code = NULL) với một mã vừa gặp trong file / QLĐT, theo tên.
/// Chỉ ghép khi có ĐÚNG một môn chưa mã cùng tên (so bằng CourseRules.NameKey) để không gán nhầm.
/// Môn được ghép là thực thể đang được theo dõi: gọi SaveChanges của DbContext là mã được lưu.</summary>
public sealed class UncodedCourseMatcher
{
    private readonly Dictionary<string, List<Course>> _byName;

    private UncodedCourseMatcher(IEnumerable<Course> uncoded) =>
        _byName = uncoded.GroupBy(c => CourseRules.NameKey(c.Name)).ToDictionary(g => g.Key, g => g.ToList());

    /// <summary>Dựng từ danh sách môn có sẵn (dùng khi đã nạp danh mục, và trong unit test). Môn đã có mã bị bỏ qua.</summary>
    public static UncodedCourseMatcher FromCourses(IEnumerable<Course> courses) => new(courses.Where(c => c.Code is null));

    /// <summary>Nạp các môn chưa có mã (có theo dõi thay đổi).</summary>
    public static async Task<UncodedCourseMatcher> LoadAsync(AppDbContext db, CancellationToken cancellationToken) =>
        new(await db.Courses.Where(c => c.Code == null).ToListAsync(cancellationToken));

    /// <summary>Có môn chưa mã cùng tên thì điền mã <paramref name="code"/> cho môn đó và trả về môn; không thì null.</summary>
    public Course? Claim(string code, string name, DateTime now)
    {
        var key = CourseRules.NameKey(name);
        if (!_byName.TryGetValue(key, out var list) || list.Count != 1)
        {
            return null;
        }

        var course = list[0];
        _byName.Remove(key);
        course.Code = CourseRules.NormalizeCode(code);
        course.UpdatedAt = now;
        return course;
    }
}
