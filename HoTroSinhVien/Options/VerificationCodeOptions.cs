using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>
/// Cấu hình mã xác thực 6 số (mục "VerificationCode") - BR-26, BR-27.
/// HmacSecret là BÍ MẬT: chỉ đặt trong user-secrets / biến môi trường.
/// </summary>
public class VerificationCodeOptions
{
    public const string SectionName = "VerificationCode";

    /// <summary>Thời gian hiệu lực của mã (phút).</summary>
    [Range(1, 60)]
    public int LifetimeMinutes { get; set; } = 15;

    /// <summary>Số lần nhập sai tối đa; tối đa 5 vì CSDL có CHECK failed_attempts &lt;= 5.</summary>
    [Range(1, 5)]
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>Số mã tối đa được gửi trong một khoảng thời gian.</summary>
    [Range(1, 20)]
    public int MaxRequestsPerWindow { get; set; } = 3;

    /// <summary>Độ dài khoảng thời gian giới hạn gửi mã (phút).</summary>
    [Range(1, 1440)]
    public int RequestWindowMinutes { get; set; } = 15;

    /// <summary>Khoá bí mật để băm mã bằng HMAC-SHA256 (chuỗi Base64, tối thiểu 32 byte).</summary>
    [Required(ErrorMessage = "Thiếu VerificationCode:HmacSecret - đặt bằng dotnet user-secrets.")]
    [MinLength(44, ErrorMessage = "VerificationCode:HmacSecret phải là chuỗi Base64 của ít nhất 32 byte.")]
    public string HmacSecret { get; set; } = string.Empty;
}