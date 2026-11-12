namespace HoTroSinhVien.Common;

/// <summary>Quy tắc góp ý, phản hồi của sinh viên (module G).</summary>
public static class FeedbackRules
{
    public const int TitleMinLength = 5;
    public const int TitleMaxLength = 150;
    public const int ContentMinLength = 10;
    public const int ContentMaxLength = 2000;
    public const int ReplyMaxLength = 1000;

    /// <summary>Mỗi sinh viên gửi tối đa bấy nhiêu góp ý trong 24 giờ (chống gửi tràn).</summary>
    public const int MaxPerDay = 5;

    public static class Categories
    {
        public const string Bug = "BUG";              // báo lỗi
        public const string Suggestion = "SUGGESTION"; // góp ý chức năng
        public const string Other = "OTHER";
        public const string Pattern = "^(BUG|SUGGESTION|OTHER)$";

        public static string Text(string value) => value switch
        {
            Bug => "Báo lỗi",
            Suggestion => "Góp ý chức năng",
            _ => "Khác",
        };
    }

    public static class Statuses
    {
        public const string New = "NEW";                 // vừa gửi, chưa ai xem
        public const string InProgress = "IN_PROGRESS";
        public const string Resolved = "RESOLVED";
        public const string Rejected = "REJECTED";       // không xử lý (trùng, ngoài phạm vi...)
        public const string Pattern = "^(NEW|IN_PROGRESS|RESOLVED|REJECTED)$";

        public static readonly string[] All = [New, InProgress, Resolved, Rejected];

        /// <summary>Đã xong hoặc từ chối thì phải có câu trả lời cho sinh viên.</summary>
        public static bool NeedsReply(string status) => status is Resolved or Rejected;

        public static string Text(string value) => value switch
        {
            New => "Mới gửi",
            InProgress => "Đang xử lý",
            Resolved => "Đã xử lý",
            _ => "Không xử lý",
        };
    }
}
