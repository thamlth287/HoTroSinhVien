using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Xác thực email và đặt mật khẩu (POST /api/auth/verify-email).</summary>
public class VerifyEmailRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã xác thực.")]
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Mã xác thực gồm 6 chữ số.")]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Mật khẩu đặt ở bước này (không đặt lúc đăng ký): ai có mã trong email trường thì người đó đặt mật khẩu,
    /// nên người khác đăng ký mã SV của bạn không chiếm được tài khoản - sửa 20/11/2026. BR-02: 8-100 ký tự, có chữ và số.
    /// </summary>
    [Required(ErrorMessage = "Vui lòng đặt mật khẩu.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu dài từ 8 đến 100 ký tự.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$",
        ErrorMessage = "Mật khẩu phải có cả chữ và số.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}