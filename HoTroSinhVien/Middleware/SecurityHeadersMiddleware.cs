namespace HoTroSinhVien.Middleware;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    // Swagger UI dùng ảnh data: trong stylesheet.
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        // Ghi header khi gửi phản hồi để giữ chúng cả khi bộ xử lý lỗi xoá header cũ.
        context.Response.OnStarting(static state =>
        {
            var headers = ((HttpResponse)state).Headers;
            headers["Content-Security-Policy"] = ContentSecurityPolicy;
            headers["X-Frame-Options"] = "DENY";
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            return Task.CompletedTask;
        }, context.Response);

        return next(context);
    }
}

