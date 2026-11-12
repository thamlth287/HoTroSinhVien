using HoTroSinhVien.Entities;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Cấp và kiểm tra mã xác thực 6 số, dùng chung cho xác thực email và đặt lại mật khẩu.</summary>
public interface IVerificationCodeService
{
    /// <summary>Tạo mã mới (vô hiệu các mã cũ cùng mục đích), lưu bản băm, trả về MÃ GỐC để gửi email.</summary>
    Task<string> IssueAsync(User user, string purpose, string? requestIp, CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra mã.</summary>
    Task VerifyAsync(User user, string purpose, string code, CancellationToken cancellationToken = default);
}
