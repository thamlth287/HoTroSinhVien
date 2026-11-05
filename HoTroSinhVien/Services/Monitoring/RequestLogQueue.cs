using System.Threading.Channels;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Options;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Monitoring;

/// <summary>
/// Hàng đợi trong bộ nhớ giữa middleware (ghi vào) và RequestLogWriter (lấy ra, ghi CSDL).
/// Singleton: cả ứng dụng dùng chung một hàng đợi.
/// </summary>
public sealed class RequestLogQueue
{
    private readonly Channel<ApiRequestLog> _channel;

    public RequestLogQueue(IOptions<RequestLogOptions> options)
    {
        _channel = Channel.CreateBounded<ApiRequestLog>(new BoundedChannelOptions(options.Value.QueueCapacity)
        {
            // Hàng đợi đầy (CSDL chậm/hỏng) -> bỏ bản ghi mới thay vì bắt request phải chờ
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false
        });
    }

    /// <summary>Thêm bản ghi, không bao giờ chờ. Trả false nếu hàng đợi đầy.</summary>
    public bool TryEnqueue(ApiRequestLog entry) => _channel.Writer.TryWrite(entry);

    public ChannelReader<ApiRequestLog> Reader => _channel.Reader;
}