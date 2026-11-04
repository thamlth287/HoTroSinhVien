using System.Net;
using System.Net.Mail;
using System.Text;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Email;

/// <summary>
/// Gửi email qua SMTP (Gmail: smtp.gmail.com, cổng 587, STARTTLS) bằng SmtpClient có sẵn của .NET.
/// </summary>
public class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(_options.Username, _options.FromName, Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = htmlBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true
        };
        message.To.Add(toAddress);

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_options.Username, _options.Password),
            Timeout = 15000 // 15 giây
        };

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation("Đã gửi email '{Subject}' tới {To}", subject, toAddress);
        }
        catch (SmtpException ex)
        {
            // Ghi log chi tiết để sửa lỗi - KHÔNG ghi mật khẩu (BR-25)
            _logger.LogError(ex, "Gửi email tới {To} thất bại: {StatusCode}", toAddress, ex.StatusCode);
            throw new ExternalServiceException("Không gửi được email. Vui lòng thử lại sau.");
        }
    }
}