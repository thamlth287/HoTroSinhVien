namespace HoTroSinhVien.Common;

/// <summary>Quy tắc phương án thời khoá biểu - lập lịch học ảo.</summary>
public static class PlanRules
{
    public const int NameMaxLength = 100;

    public const int NoteMaxLength = 255;

    /// <summary>Mỗi sinh viên tối đa 10 phương án trong một học kỳ.</summary>
    public const int MaxPlansPerSemester = 10;

    /// <summary>Một phương án tối đa 15 lớp học phần (KMA thường 6-9 môn/kỳ).</summary>
    public const int MaxSectionsPerPlan = 15;

    /// <summary>Môn cá nhân (học thêm, câu lạc bộ, việc làm thêm…): tối đa 10 môn/phương án.</summary>
    public const int MaxCustomCoursesPerPlan = 10;

    public const int CustomNameMaxLength = 150;

    /// <summary>Một môn cá nhân tối đa 10 buổi/tuần khác nhau.</summary>
    public const int MaxCustomSessions = 10;

    /// <summary>
    /// Nguồn phương án: sinh viên tự lập và đã lưu (MANUAL), hệ thống tạo từ các lớp ĐÃ đăng ký trên QLĐT (QLDT),
    /// hay bản nháp đang xếp, chưa đặt tên (DRAFT - mỗi SV 1 bản nháp / học kỳ).
    /// </summary>
    public static class Sources
    {
        public const string Manual = "MANUAL";
        public const string Qldt = "QLDT";
        public const string Draft = "DRAFT";
    }

    /// <summary>Tên phương án tạo từ QLĐT.</summary>
    public const string QldtPlanName = "Đã đăng ký trên QLĐT";

    /// <summary>
    /// Tên lưu trong CSDL của bản nháp. Chỉ để thoả cột name bắt buộc và index (SV, học kỳ, tên) duy nhất
    /// - nhờ index này mỗi SV chỉ có 1 bản nháp / học kỳ. Giao diện hiện DraftDisplayName.
    /// </summary>
    public const string DraftStoredName = "#draft";

    public const string DraftDisplayName = "Bản nháp";

    /// <summary>Tên hệ thống dùng (bản nháp, lịch QLĐT): sinh viên không đặt được để tránh 2 phương án trông giống nhau.</summary>
    public static bool IsReservedName(string name) =>
        string.Equals(name, DraftStoredName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, DraftDisplayName, StringComparison.CurrentCultureIgnoreCase)
        || name.StartsWith(QldtPlanName, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Tên hiện cho người dùng.</summary>
    public static string DisplayName(string source, string name) =>
        source == Sources.Draft ? DraftDisplayName : name;

    public static class ItemKinds
    {
        public const string Section = "SECTION";   // lớp học phần của trường
        public const string Custom = "CUSTOM";     // môn cá nhân sinh viên tự thêm
    }

    /// <summary>Gộp khoảng trắng thừa trong tên/ghi chú.</summary>
    public static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
