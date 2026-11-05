using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;

namespace HoTroSinhVien.Services.Admin;

/// <summary>Nghiệp vụ quản lý tài khoản của Admin (Module A, phía quản trị).</summary>
public interface IAdminUserService
{
    /// <summary>
    /// BR-05: cấp mật khẩu tạm cho sinh viên. Đăng xuất mọi thiết bị của sinh viên,
    /// gỡ khoá tạm, bật must_change_password.
    /// </summary>
    Task<MessageResponse> SetTemporaryPasswordAsync(string adminId, string studentId, SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken = default);
}