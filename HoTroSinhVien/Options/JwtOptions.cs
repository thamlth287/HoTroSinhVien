using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>
/// Cấu hình JWT (mục "Jwt"). SigningKey là BÍ MẬT: chỉ đặt trong user-secrets / biến môi trường.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Ai phát hành token (tên hệ thống).</summary>
    [Required]
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Token dành cho ai (ứng dụng frontend của hệ thống).</summary>
    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>Khoá ký HMAC-SHA256 (chuỗi Base64, tối thiểu 32 byte).</summary>
    [Required(ErrorMessage = "Thiếu Jwt:SigningKey - đặt bằng dotnet user-secrets.")]
    [MinLength(44, ErrorMessage = "Jwt:SigningKey phải là chuỗi Base64 của ít nhất 32 byte.")]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Thời gian sống của access token (phút).</summary>
    [Range(5, 1440)]
    public int AccessTokenMinutes { get; set; } = 30;

    /// <summary>Thời gian sống của refresh token (ngày).</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 7;
}