namespace HoTroSinhVien.Entities;

/// <summary>
/// Nhật ký gọi API (bảng api_request_logs) - chức năng H5, H7.
/// KHÔNG ghi nội dung request/response (BR-25).
/// </summary>
public class ApiRequestLog
{
    public long ApiRequestLogId { get; set; }

    /// <summary>Null = khách chưa đăng nhập.</summary>
    public string? UserId { get; set; } = string.Empty;

    public string HttpMethod { get; set; } = string.Empty;

    /// <summary>Mẫu route, VD "api/semesters/{id}" - gom thống kê theo chức năng.</summary>
    public string RouteTemplate { get; set; } = string.Empty;

    public short StatusCode { get; set; }

    public int DurationMs { get; set; }

    public DateTime OccurredAt { get; set; }
}