using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Admin;

/// <summary>Bộ lọc danh sách tài khoản: GET /api/admin/users?role=STUDENT&amp;status=ACTIVE&amp;search=ct08&amp;page=1&amp;pageSize=20</summary>
public class UserListQuery
{
    [RegularExpression($"^({UserRoles.Student}|{UserRoles.Admin})$", ErrorMessage = "role chỉ nhận STUDENT hoặc ADMIN.")]
    public string? Role { get; set; }

    [RegularExpression($"^({UserStatuses.Pending}|{UserStatuses.Active}|{UserStatuses.Locked})$",
        ErrorMessage = "status chỉ nhận PENDING, ACTIVE hoặc LOCKED.")]
    public string? Status { get; set; }

    /// <summary>Tìm theo mã SV / tên đăng nhập, họ tên hoặc email.</summary>
    [StringLength(100, ErrorMessage = "Từ khoá tìm kiếm tối đa 100 ký tự.")]
    public string? Search { get; set; }

    [Range(1, 100000, ErrorMessage = "page phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}