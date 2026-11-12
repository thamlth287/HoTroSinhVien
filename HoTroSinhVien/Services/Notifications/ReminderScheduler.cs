using HoTroSinhVien.Options;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Notifications;

/// <summary>
/// UC17 - "Hệ thống nhắc lịch": dịch vụ chạy nền, cứ ScanIntervalSeconds (mặc định 5 phút) quét một lần:
/// tạo nhắc cho buổi học sắp tới rồi gửi email đang chờ. Mỗi lượt dùng scope (DbContext) riêng.
/// </summary>
public sealed class ReminderScheduler : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ReminderOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReminderScheduler> _logger;

    public ReminderScheduler(IServiceScopeFactory scopeFactory, IOptions<ReminderOptions> options,
        TimeProvider timeProvider, ILogger<ReminderScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.SchedulerEnabled)
        {
            _logger.LogInformation("Dịch vụ nhắc lịch đang TẮT (Reminder:SchedulerEnabled = false)");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.ScanIntervalSeconds), _timeProvider);
        try
        {
            do
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<IReminderService>();
                    var (created, sent) = await service.RunOnceAsync(stoppingToken);
                    if (created > 0 || sent > 0)
                    {
                        _logger.LogInformation("Nhắc lịch: tạo {Created} thông báo, gửi {Sent} email", created, sent);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // CSDL tạm lỗi... -> ghi log, lượt sau thử lại; không để dịch vụ nền chết
                    _logger.LogError(ex, "Lượt quét nhắc lịch bị lỗi");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // App đang tắt
        }
    }
}
