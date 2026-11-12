using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Notifications;

/// <summary>Cấu hình nhắc lịch hiện tại. Email = địa chỉ nhận nhắc (email trường của chính SV).</summary>
public record ReminderSettingsResponse(bool IsEnabled, int MinutesBefore, string Channel, string Email, DateTime? UpdatedAt);

public class UpdateReminderSettingsRequest
{
    public bool IsEnabled { get; set; }

    [Range(ReminderRules.MinMinutesBefore, ReminderRules.MaxMinutesBefore, ErrorMessage = "Nhắc trước từ 5 phút đến 1440 phút (1 ngày).")]
    public int MinutesBefore { get; set; } = ReminderRules.DefaultMinutesBefore;

    /// <summary>WEB (chỉ trên web) | EMAIL | BOTH.</summary>
    [Required(ErrorMessage = "Chọn kênh nhận nhắc.")]
    [RegularExpression(ReminderRules.Channels.Pattern, ErrorMessage = "Kênh chỉ là WEB, EMAIL hoặc BOTH.")]
    public string Channel { get; set; } = ReminderRules.Channels.Web;
}

/// <summary>Một thông báo trong hộp thông báo.</summary>
/// <param name="DeliveryStatus">NOT_REQUIRED (chỉ web) | PENDING | SENT | FAILED (trạng thái gửi email).</param>
public record NotificationResponse(
    long Id,
    string Type,
    string Title,
    string Content,
    string? ItemKind,
    DateTime? StartsAt,
    string Channel,
    string DeliveryStatus,
    bool IsRead,
    DateTime CreatedAt,
    DateTime? SentAt);

public record NotificationListResponse(IReadOnlyList<NotificationResponse> Items, int Total, int UnreadCount, int Page, int PageSize);

public record UnreadCountResponse(int UnreadCount);

/// <summary>Kết quả "Gửi thử".</summary>
public record ReminderTestResponse(string Message, NotificationResponse Notification);
