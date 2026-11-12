using System.Security.Claims;
using HoTroSinhVien.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HoTroSinhVien.Common;

/// <summary>Đọc thông tin người dùng hiện tại từ token đã được xác thực.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>Mã người dùng (claim "sub" = users.user_id).</summary>
    public static string GetUserId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? throw new UnauthorizedException("Token không hợp lệ.");

    /// <summary>Mã phiên đăng nhập hiện tại (claim "sid" = auth_sessions.auth_session_id).</summary>
    public static long GetSessionId(this ClaimsPrincipal principal) =>
        long.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sid), out var sessionId)
            ? sessionId
            : throw new UnauthorizedException("Token không hợp lệ.");
}
