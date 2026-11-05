using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>A7 - Yêu cầu mã đặt lại mật khẩu (POST /api/auth/forgot-password).</summary>
public class ForgotPasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;
}