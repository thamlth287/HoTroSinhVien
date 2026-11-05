using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>Cấu hình ghi nhật ký gọi API (mục "RequestLog") - H5, BR-25.</summary>
public class RequestLogOptions
{
    public const string SectionName = "RequestLog";

    /// <summary>Tắt/bật ghi nhật ký.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Số bản ghi tối đa chờ trong hàng đợi. Đầy -> bỏ bản ghi mới (không làm chậm request).</summary>
    [Range(100, 1_000_000)]
    public int QueueCapacity { get; set; } = 10_000;

    /// <summary>Số bản ghi tối đa mỗi lần INSERT.</summary>
    [Range(1, 5_000)]
    public int BatchSize { get; set; } = 200;

    /// <summary>Bao lâu ghi xuống CSDL một lần (giây).</summary>
    [Range(1, 60)]
    public int FlushIntervalSeconds { get; set; } = 2;

    /// <summary>Giữ nhật ký bao nhiêu ngày; cũ hơn thì tự xoá (BR-25).</summary>
    [Range(1, 3650)]
    public int RetentionDays { get; set; } = 90;
}