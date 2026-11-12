using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Admin;

/// <summary>Admin tự đặt mật khẩu tạm rồi báo trực tiếp cho sinh viên (không gửi qua API/email</summary>
public class SetTemporaryPasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu tạm.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength, ErrorMessage = PasswordRules.LengthMessage)]
    [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.PatternMessage)]
    public string TemporaryPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu tạm.")]
    [Compare(nameof(TemporaryPassword), ErrorMessage = "Mật khẩu tạm nhập lại không khớp.")]
    public string ConfirmTemporaryPassword { get; set; } = string.Empty;
}
