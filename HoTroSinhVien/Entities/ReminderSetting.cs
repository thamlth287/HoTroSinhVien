namespace HoTroSinhVien.Entities;

/// <summary>Cấu hình nhắc lịch của sinh viên (bảng reminder_settings, 1-1 với users) - D6, UC09.</summary>
public class ReminderSetting
{
    public string StudentId { get; set; } = string.Empty;

    public bool IsEnabled { get; set; }

    /// <summary>Nhắc trước giờ học bao nhiêu phút (5..1440).</summary>
    public short MinutesBefore { get; set; }

    /// <summary>WEB | EMAIL | BOTH.</summary>
    public string Channel { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }

    public User Student { get; set; } = null!;
}
