using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Nghiệp vụ mật khẩu: đổi mật khẩu (bước này), quên / đặt lại mật khẩu (bước sau).</summary>
public interface IPasswordService
{
    /// <summary>
    /// A6 - Đổi mật khẩu khi đang đăng nhập. Thành công -> đăng xuất mọi thiết bị khác,
    /// giữ lại phiên hiện tại (BR-28).
    /// </summary>
    Task<MessageResponse> ChangePasswordAsync(string userId, long currentSessionId, ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}