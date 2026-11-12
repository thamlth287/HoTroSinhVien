using HoTroSinhVien.Dtos.Notifications;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>
/// D6 - UC09 Quản lý nhắc lịch (cấu hình của sinh viên) và UC17 Gửi thông báo lịch học (dịch vụ nền gọi RunOnceAsync).
/// </summary>
public interface IReminderService
{
    Task<ReminderSettingsResponse> GetSettingsAsync(string studentId, CancellationToken cancellationToken = default);

    Task<ReminderSettingsResponse> UpdateSettingsAsync(string studentId, UpdateReminderSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gửi ngay một thông báo thử theo kênh đã lưu (để SV kiểm tra có nhận được email không).</summary>
    Task<ReminderTestResponse> SendTestAsync(string studentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Một lượt quét của dịch vụ nền: tạo nhắc cho các buổi sắp diễn ra rồi gửi email đang chờ.
    /// Trả số thông báo tạo mới và số email gửi được.
    /// </summary>
    Task<(int Created, int EmailsSent)> RunOnceAsync(CancellationToken cancellationToken = default);
}
