using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Dev;

/// <summary>Địa chỉ nhận email thử (chỉ dùng khi phát triển).</summary>
public class TestEmailRequest
{
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ nhận.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    public string To { get; set; } = string.Empty;
}