using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;

namespace HoTroSinhVien.Services.Admin;

/// <summary>Nghiệp vụ quản lý tài khoản của Admin (Module A, phía quản trị).</summary>
public interface IAdminUserService
{
    /// <summary>Danh sách tài khoản có lọc, tìm kiếm, phân trang.</summary>
    Task<PagedResponse<AdminUserResponse>> GetUsersAsync(UserListQuery query, CancellationToken cancellationToken = default);

    /// <summary>Tạo Admin mới với mật khẩu tạm (bắt buộc đổi - BR-05).</summary>
    Task<AdminUserResponse> CreateAdminAsync(string actorId, CreateAdminRequest request, CancellationToken cancellationToken = default);

    /// <summary>Khoá tài khoản (BR-05): đăng xuất mọi thiết bị, không đăng nhập được cho tới khi mở khoá.</summary>
    Task<MessageResponse> LockAsync(string actorId, string userId, CancellationToken cancellationToken = default);

    /// <summary>Mở khoá: LOCKED -> ACTIVE, đồng thời gỡ khoá tạm do nhập sai mật khẩu (BR-04).</summary>
    Task<MessageResponse> UnlockAsync(string actorId, string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// BR-05: cấp mật khẩu tạm cho tài khoản khác (sinh viên hoặc Admin khác). Đăng xuất mọi thiết bị
    /// của tài khoản đó, gỡ khoá tạm, bật must_change_password.
    /// </summary>
    Task<MessageResponse> SetTemporaryPasswordAsync(string actorId, string userId, SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken = default);
}