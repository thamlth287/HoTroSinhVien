namespace HoTroSinhVien.Common;

/// <summary>
/// Lấy "bây giờ" theo giờ Việt Nam - cùng quy ước với CSDL v3 (cột thời gian lưu giờ VN).
/// Dùng TimeProvider (có sẵn từ .NET 8) thay cho DateTime.Now để unit test có thể "giả" thời gian.
/// </summary>
public static class TimeProviderExtensions
{
    /// <summary>Việt Nam dùng UTC+7 quanh năm (không có giờ mùa hè).</summary>
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static DateTime GetVietnamNow(this TimeProvider timeProvider)
    {
        var vietnamNow = timeProvider.GetUtcNow().ToOffset(VietnamOffset).DateTime;
        // Bỏ phần nhỏ hơn giây, khớp kiểu DATETIME2(0) trong CSDL
        return vietnamNow.AddTicks(-(vietnamNow.Ticks % TimeSpan.TicksPerSecond));
    }
}