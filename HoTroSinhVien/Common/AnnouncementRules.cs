namespace HoTroSinhVien.Common;

/// <summary>Quy tắc thông báo chung do quản trị viên gửi cho sinh viên (module C).</summary>
public static class AnnouncementRules
{
    public const int TitleMaxLength = ReminderRules.TitleMaxLength;      // 200, bằng cột notifications.title
    public const int ContentMaxLength = ReminderRules.ContentMaxLength;  // 1000, bằng cột notifications.content

    /// <summary>Gửi cho ai.</summary>
    public static class Audiences
    {
        public const string All = "ALL";        // mọi sinh viên
        public const string Major = "MAJOR";    // theo ngành: AT, CT, DT
        public const string Cohort = "COHORT";  // theo khóa: CT8, AT20...
        public const string Pattern = "^(ALL|MAJOR|COHORT)$";
    }

    /// <summary>Ba ngành của Học viện, là 2 chữ đầu của mã sinh viên.</summary>
    public static readonly IReadOnlyDictionary<string, string> Majors = new Dictionary<string, string>
    {
        ["AT"] = "An toàn thông tin",
        ["CT"] = "Công nghệ thông tin",
        ["DT"] = "Kỹ thuật điện tử viễn thông",
    };

    /// <summary>Mô tả đối tượng nhận để hiện trên giao diện.</summary>
    public static string Describe(string audience, string? target) => audience switch
    {
        Audiences.Major when target is not null && Majors.TryGetValue(target, out var name) => $"Ngành {name} ({target})",
        Audiences.Cohort => $"Khóa {target}",
        _ => "Tất cả sinh viên",
    };
}
