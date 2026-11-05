using System.Diagnostics;
using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Monitoring;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HoTroSinhVien.Middleware;

/// <summary>
/// H5: ghi MỖI request tới /api: ai gọi, chức năng nào (mẫu route), kết quả (status), mất bao lâu (ms).
/// KHÔNG ghi body, query string, header, token (BR-25).
/// Không ghi trực tiếp CSDL: chỉ đẩy vào hàng đợi -> request không bị chậm thêm.
/// </summary>
public sealed class RequestLoggingMiddleware
{
    /// <summary>Các đường dẫn gọi rất dày, không có giá trị thống kê -> bỏ qua để bảng log không phình.</summary>
    private static readonly string[] ExcludedPaths = ["/api/presence/heartbeat"];

    private readonly RequestDelegate _next;
    private readonly RequestLogQueue _queue;
    private readonly RequestLogOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(
        RequestDelegate next,
        RequestLogQueue queue,
        IOptions<RequestLogOptions> options,
        TimeProvider timeProvider,
        ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _queue = queue;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ShouldLog(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var occurredAt = _timeProvider.GetVietnamNow();
        var startTimestamp = Stopwatch.GetTimestamp();
        int? statusFromException = null;

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            // Lỗi sẽ được GlobalExceptionHandler (đứng ngoài) đổi thành response -> tính trước status tương ứng
            statusFromException = ex switch
            {
                AppException appException => appException.StatusCode,
                BadHttpRequestException badRequest => badRequest.StatusCode,
                OperationCanceledException when context.RequestAborted.IsCancellationRequested => 499, // client huỷ
                _ => StatusCodes.Status500InternalServerError
            };
            throw;
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
            Enqueue(context, occurredAt, statusFromException ?? context.Response.StatusCode, elapsed);
        }
    }

    private bool ShouldLog(PathString path) =>
        _options.Enabled
        && path.StartsWithSegments("/api")
        && !ExcludedPaths.Any(excluded => path.StartsWithSegments(excluded));

    private void Enqueue(HttpContext context, DateTime occurredAt, int statusCode, TimeSpan elapsed)
    {
        // Mẫu route ("api/admin/users/{userId}/lock") chứ không phải URL thật -> gom được thống kê,
        // và không lộ dữ liệu trong URL. Không khớp route nào (404) -> ghi chung một nhãn.
        var routeTemplate = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(unmatched)";

        var entry = new ApiRequestLog
        {
            // Chỉ lấy mã người dùng từ token ĐÃ xác thực; khách / token sai -> null
            UserId = context.User.Identity?.IsAuthenticated == true
                ? context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                : null,
            HttpMethod = context.Request.Method,
            RouteTemplate = routeTemplate.Length <= 200 ? routeTemplate : routeTemplate[..200],
            StatusCode = (short)statusCode,
            DurationMs = (int)Math.Min(elapsed.TotalMilliseconds, int.MaxValue),
            OccurredAt = occurredAt
        };

        if (!_queue.TryEnqueue(entry))
        {
            _logger.LogWarning("Hàng đợi nhật ký API đầy - bỏ qua 1 bản ghi");
        }
    }
}