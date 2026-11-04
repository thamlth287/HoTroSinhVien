namespace HoTroSinhVien.Entities;

/// <summary>
/// Phiên đăng nhập (bảng auth_sessions). Chỉ lưu BẢN BĂM của refresh token.
/// Đăng xuất hoặc đổi mật khẩu -> đặt RevokedAt để thu hồi phiên (BR-28).
/// </summary>
public class AuthSession
{
    public long AuthSessionId { get; set; }

    public string UserId { get; set; } = string.Empty;

    /// <summary>SHA-256 (64 ký tự hex) của refresh token.</summary>
    public string RefreshTokenHash { get; set; } = string.Empty;

    public string? UserAgent { get; set; }

    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    /// <summary>Khác null = đã đăng xuất hoặc bị thu hồi.</summary>
    public DateTime? RevokedAt { get; set; }

    public User User { get; set; } = null!;
}