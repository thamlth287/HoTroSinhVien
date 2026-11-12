namespace HoTroSinhVien.Common;

/// <summary>Quy tắc nhắc lịch và thông báo (UC09, UC17; thiết kế v3 nhóm C, F).</summary>
public static class ReminderRules
{
    public const int MinMinutesBefore = 5;
    public const int MaxMinutesBefore = 1440;   // tối đa 1 ngày
    public const int DefaultMinutesBefore = 30;

    /// <summary>Gửi email lỗi thì thử lại tối đa bấy nhiêu lần (CHECK retry_count &lt;= 5).</summary>
    public const int MaxRetries = 5;

    public const int TitleMaxLength = 200;
    public const int ContentMaxLength = 1000;
    public const int ErrorMaxLength = 500;

    public static class Channels
    {
        public const string Web = "WEB";        // chỉ hiện trong hộp thông báo trên web
        public const string Email = "EMAIL";
        public const string Both = "BOTH";
        public const string Pattern = "^(WEB|EMAIL|BOTH)$";

        public static bool SendsEmail(string channel) => channel is Email or Both;
    }

    public static class Types
    {
        public const string ScheduleReminder = "SCHEDULE_REMINDER";
        public const string System = "SYSTEM";
        public const string Announcement = "ANNOUNCEMENT";   // thông báo chung của quản trị viên
        public const string Feedback = "FEEDBACK";           // góp ý của sinh viên được xử lý, trả lời
    }

    public static class DeliveryStatuses
    {
        public const string NotRequired = "NOT_REQUIRED";   // chỉ WEB
        public const string Pending = "PENDING";
        public const string Sent = "SENT";
        public const string Failed = "FAILED";
    }

    /// <summary>Mục được nhắc: lớp trên trường hoặc lịch cá nhân (giống Kind của Lịch học).</summary>
    public static class ItemKinds
    {
        public const string Section = "SECTION";
        public const string Personal = "PERSONAL";
    }
}
