namespace HoTroSinhVien.Services.Email;

/// <summary>Gửi email.</summary>
public interface IEmailService
{
    /// <summary>Gửi một email dạng HTML.</summary>
    Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default);
}
