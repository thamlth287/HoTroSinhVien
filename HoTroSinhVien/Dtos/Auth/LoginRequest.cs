using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dữ liệu đăng nhập (POST /api/auth/login).</summary>
public class LoginRequest
{
    /// <summary>Sinh viên: mã SV (VD CT080101, không phân biệt hoa thường). Admin: tên đăng nhập.</summary>
    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên / tên đăng nhập.")]
    [StringLength(50, ErrorMessage = "Tên đăng nhập tối đa 50 ký tự.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(100, ErrorMessage = "Mật khẩu tối đa 100 ký tự.")]
    public string Password { get; set; } = string.Empty;
}