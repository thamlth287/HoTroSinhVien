using HoTroSinhVien.Dtos.Dev;
using HoTroSinhVien.Services.Email;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Công cụ CHỈ DÙNG KHI PHÁT TRIỂN (Development). Môi trường khác trả 404.
/// Sẽ xoá ở Giai đoạn 10.
/// </summary>
[ApiController]
[Route("api/dev")]
public class DevController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly IWebHostEnvironment _environment;

    public DevController(IEmailService emailService, IWebHostEnvironment environment)
    {
        _emailService = emailService;
        _environment = environment;
    }

    /// <summary>POST /api/dev/test-email - gửi một email thử để kiểm tra cấu hình SMTP.</summary>
    [HttpPost("test-email")]
    public async Task<IActionResult> SendTestEmail([FromBody] TestEmailRequest request, CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var sentAt = DateTimeOffset.Now.ToString("dd/MM/yyyy HH:mm:ss");
        var body = $"""
                    <p>Xin chào,</p>
                    <p>Đây là email thử từ <b>Hệ thống hỗ trợ sinh viên</b>, gửi lúc {sentAt}.</p>
                    <p>Nếu bạn nhận được email này, cấu hình SMTP đã hoạt động.</p>
                    """;

        await _emailService.SendAsync(request.To, "[HoTroSinhVien] Email thử", body, cancellationToken);
        return Ok(new { message = $"Đã gửi email thử tới {request.To}." });
    }
}