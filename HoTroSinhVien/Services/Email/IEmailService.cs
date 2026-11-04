namespace HoTroSinhVien.Services.Email;

/// <summary>
/// Gửi email. Các Service khác (đăng ký, quên mật khẩu) chỉ biết interface này,
/// nên sau này đổi cách gửi (thư viện khác, dịch vụ khác) không phải sửa chúng.
/// </summary>
public interface IEmailService
{
    /// <summary>Gửi một email dạng HTML. Lỗi gửi -> ném ExternalServiceException (503).</summary>
    Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default);
}