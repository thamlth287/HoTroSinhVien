using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>Cấu hình nhắc lịch (mục "Reminder") - D6, UC17. Không có thông tin bí mật.</summary>
public class ReminderOptions
{
    public const string SectionName = "Reminder";

    /// <summary>false = tắt dịch vụ nền nhắc lịch (VD khi chạy nhiều bản app chung CSDL).</summary>
    public bool SchedulerEnabled { get; set; } = true;

    /// <summary>Dịch vụ nền quét bao lâu một lần (giây). Thiết kế v3: 5 phút.</summary>
    [Range(5, 3600)]
    public int ScanIntervalSeconds { get; set; } = 300;

    /// <summary>Mỗi lần quét gửi tối đa bấy nhiêu email.</summary>
    [Range(1, 500)]
    public int MaxEmailsPerScan { get; set; } = 50;

    /// <summary>Thông báo ĐÃ ĐỌC cũ hơn bấy nhiêu ngày thì xoá.</summary>
    [Range(7, 3650)]
    public int RetentionDays { get; set; } = 90;

    /// <summary>Nút "Gửi thử": tối đa bấy nhiêu lần / 10 phút / sinh viên (tránh spam email).</summary>
    [Range(1, 50)]
    public int MaxTestsPer10Minutes { get; set; } = 3;
}
