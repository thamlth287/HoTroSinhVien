using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Tạo access token (JWT) và refresh token.</summary>
public interface ITokenService
{
    /// <summary>JWT ký HMAC-SHA256</summary>
    (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user, long sessionId);

    /// <summary>Chuỗi ngẫu nhiên 64 byte (Base64Url).</summary>
    (string Token, string Hash) CreateRefreshToken();

    /// <summary>SHA-256 (64 ký tự hex) của refresh token - dùng khi client gửi token lên để tra cứu.</summary>
    string HashRefreshToken(string refreshToken);
}
