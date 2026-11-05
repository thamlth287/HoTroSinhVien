using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>A8 - Đặt lại mật khẩu bằng mã 6 số nhận qua email (POST /api/auth/reset-password).</summary>
public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã xác thực.")]
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Mã xác thực gồm 6 chữ số.")]
    public string Code { get; set; } = string.Empty;

    /// <summary>BR-02: 8-100 ký tự, có cả chữ và số.</summary>
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength, ErrorMessage = PasswordRules.LengthMessage)]
    [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.PatternMessage)]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu mới nhập lại không khớp.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}