using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Quản lý phiên đăng nhập (bảng auth_sessions): tạo, làm mới, thu hồi.</summary>
public interface ISessionService
{
    /// <summary>Tạo phiên mới cho người dùng đã kiểm tra mật khẩu xong</summary>
    Task<LoginResponse> StartSessionAsync(User user, string? requestIp, string? userAgent, CancellationToken cancellationToken = default);

    /// <summary>A4 - Đổi refresh token cũ lấy cặp token mới (xoay vòng refresh token).</summary>
    Task<LoginResponse> RefreshAsync(string refreshToken, string? requestIp, string? userAgent, CancellationToken cancellationToken = default);

    /// <summary>A5 - Đăng xuất phiên ứng với refresh token.</summary>
    Task<MessageResponse> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Đăng xuất khỏi tất cả thiết bị.</summary>
    Task<MessageResponse> LogoutAllAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Thu hồi mọi phiên còn hiệu lực của người dùng (trừ exceptSessionId nếu có), ghi lý do vào revoked_reason.</summary>
    Task<int> RevokeAllAsync(string userId, string reason, long? exceptSessionId = null, CancellationToken cancellationToken = default);

    /// <summary>Phiên còn hiệu lực và tài khoản còn ACTIVE?</summary>
    Task<ActiveSessionInfo?> FindActiveSessionAsync(string userId, long sessionId, CancellationToken cancellationToken = default);
}

/// <summary>Thông tin lấy kèm khi kiểm tra phiên ở mỗi request.</summary>
public record ActiveSessionInfo(bool MustChangePassword);
