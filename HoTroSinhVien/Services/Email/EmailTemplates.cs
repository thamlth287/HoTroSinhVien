using System.Net;

namespace HoTroSinhVien.Services.Email;

/// <summary>
/// Nội dung các email hệ thống gửi đi. Dữ liệu người dùng nhập (họ tên) luôn được HtmlEncode
/// để không ai chèn được thẻ HTML/script vào email.
/// </summary>
public static class EmailTemplates
{
    public static (string Subject, string HtmlBody) EmailVerification(string fullName, string code, int lifetimeMinutes)
    {
        var safeName = WebUtility.HtmlEncode(fullName);
        var subject = $"[HoTroSinhVien] Mã xác thực email: {code}";
        var body = $"""
                    <p>Xin chào {safeName},</p>
                    <p>Bạn vừa đăng ký tài khoản trên <b>Hệ thống hỗ trợ sinh viên</b>.
                       Mã xác thực email của bạn là:</p>
                    <p style="font-size:28px;font-weight:bold;letter-spacing:6px">{code}</p>
                    <p>Mã có hiệu lực trong {lifetimeMinutes} phút và chỉ dùng được một lần.</p>
                    <p>Nếu bạn không đăng ký, hãy bỏ qua email này - tài khoản sẽ không được kích hoạt.</p>
                    """;
        return (subject, body);
    }
}