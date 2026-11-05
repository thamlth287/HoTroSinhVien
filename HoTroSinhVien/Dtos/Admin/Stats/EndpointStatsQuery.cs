using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>Thống kê theo chức năng (H7): ?from=&amp;to=&amp;sort=calls|slowest|errors&amp;top=20</summary>
public class EndpointStatsQuery : StatsRangeQuery
{
    public const string SortByCalls = "calls";
    public const string SortBySlowest = "slowest";
    public const string SortByErrors = "errors";

    /// <summary>calls = dùng nhiều nhất; slowest = chậm nhất (trung bình); errors = nhiều lỗi hệ thống nhất.</summary>
    [RegularExpression("^(calls|slowest|errors)$", ErrorMessage = "sort chỉ nhận calls, slowest hoặc errors.")]
    public string Sort { get; set; } = SortByCalls;

    [Range(1, 100, ErrorMessage = "top từ 1 đến 100.")]
    public int Top { get; set; } = 20;
}