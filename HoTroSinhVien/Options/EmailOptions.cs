using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>
/// Cấu hình gửi email qua SMTP (đọc từ mục "Email" của cấu hình).
/// Phần không bí mật nằm trong appsettings.json; Username/Password nằm trong user-secrets.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    [Required]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; }

    /// <summary>true = dùng STARTTLS (Gmail cổng 587 bắt buộc).</summary>
    public bool EnableSsl { get; set; } = true;

    /// <summary>Địa chỉ Gmail của hệ thống, đồng thời là địa chỉ người gửi.</summary>
    [Required(ErrorMessage = "Thiếu Email:Username - đặt bằng dotnet user-secrets.")]
    [EmailAddress]
    public string Username { get; set; } = string.Empty;

    /// <summary>App Password 16 ký tự của Gmail - BÍ MẬT, chỉ đặt trong user-secrets / biến môi trường.</summary>
    [Required(ErrorMessage = "Thiếu Email:Password - đặt bằng dotnet user-secrets.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>Tên hiển thị của người gửi.</summary>
    [Required]
    public string FromName { get; set; } = string.Empty;
}