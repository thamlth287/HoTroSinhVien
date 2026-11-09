namespace HoTroSinhVien.Common;

/// <summary>Quy tắc lớp học phần và buổi học (D3).</summary>
public static class SectionRules
{
    /// <summary>Tên lớp học phần KMA khá dài, VD "Cơ sở lý thuyết mật mã-1-26 (A21C902)".</summary>
    public const int CodeMaxLength = 150;

    public const int LecturerMaxLength = 100;

    public const int CohortGroupMaxLength = 50;

    public const int RoomMaxLength = 50;

    public const int NoteMaxLength = 255;

    /// <summary>Tiết 1..16 (lịch KMA có buổi "13->16").</summary>
    public const int MinPeriod = 1;
    public const int MaxPeriod = 16;

    /// <summary>Thứ theo cách gọi của trường: 2 = Thứ Hai ... 7 = Thứ Bảy, 8 = Chủ nhật.</summary>
    public const int MinDay = 2;
    public const int MaxDay = 8;

    /// <summary>Một lớp tối đa 20 buổi/tuần khác nhau (đủ cho lớp có nhiều khoảng ngày, nhiều phòng).</summary>
    public const int MaxSessions = 20;

    public const int MaxCapacity = 1000;

    public static class Statuses
    {
        public const string Planned = "PLANNED";     // dự kiến mở
        public const string Cancelled = "CANCELLED"; // huỷ (không đủ SV...)
        public const string Pattern = "^(?i:PLANNED|CANCELLED)$";
    }

    /// <summary>Nguồn của lớp (D4.4): Admin nhập (tay/file) hay hệ thống tự lấy từ QLĐT khi sinh viên đồng bộ.</summary>
    public static class Sources
    {
        public const string Admin = "ADMIN";
        public const string Qldt = "QLDT";
    }

    public static class SessionTypes
    {
        public const string Theory = "THEORY";
        public const string Practice = "PRACTICE";
        public const string Pattern = "^(?i:THEORY|PRACTICE)$";
    }

    /// <summary>"Thứ 2" ... "Thứ 7", "Chủ nhật".</summary>
    public static string DayName(int day) => day == 8 ? "Chủ nhật" : $"Thứ {day}";

    /// <summary>
    /// Ngày cụ thể của thứ <paramref name="day"/> trong tuần <paramref name="week"/> (tuần 1 = tuần bắt đầu học kỳ).
    /// Học kỳ luôn bắt đầu thứ Hai nên Thứ Hai tuần 1 = ngày bắt đầu học kỳ.
    /// </summary>
    public static DateOnly DateOf(DateOnly semesterStart, int week, int day) =>
        semesterStart.AddDays((week - 1) * 7 + (day - MinDay));

    /// <summary>Gộp khoảng trắng thừa.</summary>
    public static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
