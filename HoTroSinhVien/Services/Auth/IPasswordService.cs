using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Nghiệp vụ mật khẩu: đổi mật khẩu, quên mật khẩu, đặt lại mật khẩu.</summary>
public interface IPasswordService
{
    /// <summary>
    /// A6 - Đổi mật khẩu khi đang đăng nhập. Thành công -> đăng xuất mọi thiết bị khác,
    /// giữ lại phiên hiện tại (BR-28).
    /// </summary>
    Task<MessageResponse> ChangePasswordAsync(string userId, long currentSessionId, ChangePasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>A7 - Gửi mã 6 số đặt lại mật khẩu tới email trường (BR-26, BR-27).</summary>
    Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, string? requestIp,
        CancellationToken cancellationToken = default);

    /// <summary>A8 - Đặt lại mật khẩu bằng mã. Thành công -> đăng xuất MỌI thiết bị (BR-28).</summary>
    Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
}