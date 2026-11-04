using System.Security.Claims;
using HoTroSinhVien.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HoTroSinhVien.Common;

/// <summary>Đọc thông tin người dùng hiện tại từ token đã được xác thực.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Mã người dùng (claim "sub" = users.user_id). Luôn lấy từ TOKEN, không bao giờ từ URL/body
    /// -> người dùng không thể giả làm người khác (BR-06).
    /// </summary>
    public static string GetUserId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? throw new UnauthorizedException("Token không hợp lệ.");
}