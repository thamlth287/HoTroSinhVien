using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Auth;

/// <summary>Dữ liệu gửi lên để xin gửi lại mã xác thực (POST /api/auth/resend-verification).</summary>
public class ResendVerificationRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email trường.")]
    [RegularExpression(StudentAccountRules.SchoolEmailPattern,
        ErrorMessage = "Email phải là email trường dạng <mã SV>@actvn.edu.vn.")]
    public string Email { get; set; } = string.Empty;
}