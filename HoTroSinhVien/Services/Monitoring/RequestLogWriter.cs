using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>
/// Dịch vụ chạy nền: cứ vài giây lấy các bản ghi trong hàng đợi và INSERT một lần (theo lô).
/// Mỗi giờ xoá nhật ký cũ hơn RetentionDays ngày (BR-25).
/// </summary>
public sealed class RequestLogWriter : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    private readonly RequestLogQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RequestLogOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RequestLogWriter> _logger;
    private DateTime _nextCleanupUtc = DateTime.MinValue;

    public RequestLogWriter(
        RequestLogQueue queue,
        IServiceScopeFactory scopeFactory,
        IOptions<RequestLogOptions> options,
        TimeProvider timeProvider,
        ILogger<RequestLogWriter> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(_options.FlushIntervalSeconds);
        using var timer = new PeriodicTimer(interval, _timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await FlushAsync(CancellationToken.None);
                await CleanupIfDueAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // App đang tắt
        }

        // Ghi nốt các bản ghi còn trong hàng đợi trước khi tắt hẳn
        await FlushAsync(CancellationToken.None);
    }

    /// <summary>Lấy hết bản ghi đang chờ, INSERT theo từng lô BatchSize.</summary>
    private async Task FlushAsync(CancellationToken cancellationToken)
    {
        var batch = new List<ApiRequestLog>(_options.BatchSize);
        while (true)
        {
            batch.Clear();
            while (batch.Count < _options.BatchSize && _queue.Reader.TryRead(out var entry))
            {
                batch.Add(entry);
            }

            if (batch.Count == 0)
            {
                return;
            }

            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.ApiRequestLogs.AddRange(batch);
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                // Lỗi ghi nhật ký không được làm hỏng app -> bỏ lô này, ghi cảnh báo
                _logger.LogWarning(ex, "Không ghi được {Count} bản ghi nhật ký API", batch.Count);
            }
        }
    }

    /// <summary>
    /// Mỗi giờ xoá dữ liệu theo dõi cũ hơn RetentionDays ngày (BR-25):
    /// nhật ký API, nhật ký đăng nhập, trình duyệt lâu không quay lại.
    /// </summary>
    private async Task CleanupIfDueAsync(CancellationToken cancellationToken)
    {
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (nowUtc < _nextCleanupUtc)
        {
            return;
        }

        _nextCleanupUtc = nowUtc + CleanupInterval;
        try
        {
            var cutoff = _timeProvider.GetVietnamNow().AddDays(-_options.RetentionDays);
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var apiLogs = await db.ApiRequestLogs
                .Where(l => l.OccurredAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);
            var loginLogs = await db.LoginHistories
                .Where(h => h.AttemptedAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);
            var visitors = await db.VisitorPresences
                .Where(v => v.LastSeenAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (apiLogs + loginLogs + visitors > 0)
            {
                _logger.LogInformation(
                    "Dọn dữ liệu cũ hơn {Days} ngày: {ApiLogs} nhật ký API, {LoginLogs} nhật ký đăng nhập, {Visitors} trình duyệt",
                    _options.RetentionDays, apiLogs, loginLogs, visitors);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Không dọn được dữ liệu theo dõi cũ");
        }
    }
}