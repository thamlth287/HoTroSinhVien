using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>
/// Dữ liệu sinh viên gửi lên khi đăng ký (POST /api/auth/register).
/// Các thuộc tính [Required], [StringLength]... được [ApiController] tự kiểm tra:
/// sai -> trả 400 trước khi vào Controller.
/// IValidatableObject: kiểm tra thêm quy tắc liên quan NHIỀU trường (email phải khớp mã SV).
/// </summary>
public class RegisterRequest : IValidatableObject
{
    /// <summary>Mã sinh viên, VD CT080101 (không phân biệt hoa thường khi nhập).</summary>
    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    [RegularExpression(StudentAccountRules.StudentCodePattern,
        ErrorMessage = "Mã sinh viên gồm 2 chữ cái và 6 chữ số, VD: CT080101.")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài từ 2 đến 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Email trường của chính sinh viên, VD ct080101@actvn.edu.vn (BR-01).</summary>
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn, VD: ct080101@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>BR-02: tối thiểu 8 ký tự, có cả chữ và số.</summary>
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu dài từ 8 đến 100 ký tự.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$",
        ErrorMessage = "Mật khẩu phải có cả chữ và số.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>
    /// Chạy SAU khi các thuộc tính trên đều hợp lệ: email phải đúng là email của mã SV đã nhập.
    /// </summary>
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