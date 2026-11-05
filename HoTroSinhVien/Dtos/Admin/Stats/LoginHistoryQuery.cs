using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>Lọc nhật ký đăng nhập (H4): ?from=&amp;to=&amp;userId=ct0802&amp;isSuccess=false&amp;page=1&amp;pageSize=20</summary>
public class LoginHistoryQuery : StatsRangeQuery
{
    /// <summary>Tìm theo tên đăng nhập đã gõ (chứa chuỗi này).</summary>
    [StringLength(50, ErrorMessage = "userId tối đa 50 ký tự.")]
    public string? UserId { get; set; }

    /// <summary>true = chỉ lần thành công; false = chỉ lần thất bại; bỏ trống = tất cả.</summary>
    public bool? IsSuccess { get; set; }

    [Range(1, 100000, ErrorMessage = "page phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}