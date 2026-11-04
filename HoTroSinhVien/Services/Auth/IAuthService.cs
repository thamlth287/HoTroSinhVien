using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;

namespace HoTroSinhVien.Services.Auth;

/// <summary>
/// Hợp đồng của nghiệp vụ tài khoản. Controller chỉ biết interface này (Dependency Injection).
/// Các chức năng làm mới token, đăng xuất, đổi mật khẩu, quên mật khẩu sẽ được thêm dần vào đây.
/// </summary>
public interface IAuthService
{
    /// <summary>A1 - Đăng ký: tạo tài khoản PENDING và gửi mã xác thực tới email trường (BR-01..03, BR-30).</summary>
    Task<RegisterResponse> RegisterAsync(RegisterRequest request, string? requestIp, CancellationToken cancellationToken = default);

    /// <summary>Xác thực email bằng mã 6 số: PENDING -> ACTIVE (BR-03, BR-26).</summary>
    Task<MessageResponse> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gửi lại mã xác thực email (BR-27, BR-31).</summary>
    Task<MessageResponse> ResendVerificationAsync(ResendVerificationRequest request, string? requestIp, CancellationToken cancellationToken = default);

    /// <summary>A2 - Đăng nhập: kiểm tra mật khẩu, khoá tạm khi sai nhiều lần, cấp token, ghi nhật ký (BR-04, BR-05, BR-31, H4).</summary>
    Task<LoginResponse> LoginAsync(LoginRequest request, string? requestIp, string? userAgent, CancellationToken cancellationToken = default);

    /// <summary>A3 - Thông tin tài khoản đang đăng nhập.</summary>
    Task<CurrentUserResponse> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default);
}