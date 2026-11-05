using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Admin;

/// <summary>
/// Admin tạo Admin khác (POST /api/admin/admins). Mật khẩu là mật khẩu TẠM:
/// Admin mới bắt buộc đổi ở lần đăng nhập đầu (BR-05). API không trả mật khẩu về.
/// </summary>
public class CreateAdminRequest : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [RegularExpression(AdminAccountRules.AdminIdPattern, ErrorMessage = AdminAccountRules.AdminIdMessage)]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài từ 2 đến 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(150, ErrorMessage = "Email tối đa 150 ký tự.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu tạm.")]
    [StringLength(PasswordRules.MaxLength, MinimumLength = PasswordRules.MinLength, ErrorMessage = PasswordRules.LengthMessage)]
    [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.PatternMessage)]
    public string TemporaryPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu tạm.")]
    [Compare(nameof(TemporaryPassword), ErrorMessage = "Mật khẩu tạm nhập lại không khớp.")]
    public string ConfirmTemporaryPassword { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // "ct080101" hợp lệ theo mẫu Admin nhưng trùng dạng mã SV -> sẽ chặn sinh viên đó đăng ký sau này
        if (System.Text.RegularExpressions.Regex.IsMatch(UserId, StudentAccountRules.StudentCodePattern))
        {
            yield return new ValidationResult(
                "Tên đăng nhập Admin không được có dạng mã sinh viên (2 chữ cái + 6 chữ số).",
                new[] { nameof(UserId) });
        }
    }
}