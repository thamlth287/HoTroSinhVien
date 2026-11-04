using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dữ liệu đổi mật khẩu (POST /api/auth/change-password).</summary>
public class ChangePasswordRequest : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    [StringLength(PasswordRules.MaxLength, ErrorMessage = "Mật khẩu hiện tại không hợp lệ.")]
    public string CurrentPassword { get; set; } = string.Empty;

    /// <summary>BR-02: 8-100 ký tự, có cả chữ và số.</summary>
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength, ErrorMessage = PasswordRules.LengthMessage)]
    [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.PatternMessage)]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu mới nhập lại không khớp.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;

    /// <summary>Mật khẩu mới phải khác mật khẩu hiện tại.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (NewPassword == CurrentPassword)
        {
            yield return new ValidationResult(
                "Mật khẩu mới phải khác mật khẩu hiện tại.",
                new[] { nameof(NewPassword) });
        }
    }
}