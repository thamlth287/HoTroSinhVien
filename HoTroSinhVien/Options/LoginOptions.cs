using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Options;

/// <summary>Cấu hình khoá đăng nhập khi nhập sai mật khẩu (mục "Login") - BR-04.</summary>
public class LoginOptions
{
    public const string SectionName = "Login";

    /// <summary>Số lần sai mật khẩu liên tiếp thì khoá tạm.</summary>
    [Range(1, 20)]
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>Thời gian khoá tạm (phút).</summary>
    [Range(1, 1440)]
    public int LockoutMinutes { get; set; } = 15;
}