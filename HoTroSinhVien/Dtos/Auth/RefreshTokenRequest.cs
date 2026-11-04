using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dùng cho POST /api/auth/refresh và POST /api/auth/logout.</summary>
public class RefreshTokenRequest
{
    /// <summary>Refresh token nhận được khi đăng nhập (hoặc lần refresh gần nhất).</summary>
    [Required(ErrorMessage = "Vui lòng gửi refresh token.")]
    [StringLength(200, ErrorMessage = "Refresh token không hợp lệ.")]
    public string RefreshToken { get; set; } = string.Empty;
}