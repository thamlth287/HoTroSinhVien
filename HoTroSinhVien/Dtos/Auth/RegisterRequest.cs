using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dữ liệu sinh viên gửi lên khi đăng ký (POST /api/auth/register).</summary>
public class RegisterRequest : IValidatableObject
{
    /// <summary>Mã sinh viên, VD CT080101 (không phân biệt hoa thường khi nhập).</summary>
    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    [RegularExpression(StudentAccountRules.StudentCodePattern,
        ErrorMessage = StudentAccountRules.StudentCodeMessage)]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài từ 2 đến 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Email trường của chính sinh viên, VD ct080101@actvn.edu.vn (BR-01).</summary>
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn, VD: ct080101@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;

    // Không có mật khẩu: sinh viên đặt mật khẩu ở bước xác thực email (VerifyEmailRequest), để chỉ chủ email
    // mới đặt được mật khẩu - người khác đăng ký mã SV của bạn không chiếm được tài khoản (sửa 20/11/2026).

    /// <summary>Chạy SAU khi các thuộc tính trên đều hợp lệ: email phải đúng là email của mã SV đã nhập.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var expectedEmail = StudentAccountRules.SchoolEmailOf(StudentCode);
        if (!string.Equals(Email.Trim(), expectedEmail, StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                $"Email phải là email trường của mã sinh viên đã nhập: {expectedEmail}.",
                new[] { nameof(Email) });
        }
    }
}
