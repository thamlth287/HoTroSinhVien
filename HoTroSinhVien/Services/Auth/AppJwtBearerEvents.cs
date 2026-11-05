using System.Security.Claims;
using HoTroSinhVien.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HoTroSinhVien.Services.Auth;

/// <summary>
/// Móc vào quá trình kiểm tra JWT:
/// 1) Sau khi chữ ký/hạn dùng hợp lệ -> kiểm tra thêm phiên (sid) còn hiệu lực trong CSDL
///    => đăng xuất / bị khoá là token mất hiệu lực NGAY, không phải chờ hết 30 phút.
///    Đồng thời đánh dấu người dùng đang dùng mật khẩu tạm (BR-05).
/// 2) Trả lỗi 401/403 dạng ProblemDetails tiếng Việt, kèm "code" để frontend biết khi nào cần refresh.
/// </summary>
public sealed class AppJwtBearerEvents : JwtBearerEvents
{
    private readonly ISessionService _sessionService;
    private readonly IProblemDetailsService _problemDetailsService;

    public AppJwtBearerEvents(ISessionService sessionService, IProblemDetailsService problemDetailsService)
    {
        _sessionService = sessionService;
        _problemDetailsService = problemDetailsService;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var userId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var sid = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sid);

        var session = userId is not null && long.TryParse(sid, out var sessionId)
            ? await _sessionService.FindActiveSessionAsync(userId, sessionId, context.HttpContext.RequestAborted)
            : null;

        if (session is null)
        {
            context.Fail(new SessionEndedException());
            return;
        }

        if (session.MustChangePassword && context.Principal?.Identity is ClaimsIdentity identity)
        {
            // BR-05: đánh dấu để MustChangePasswordMiddleware chặn các chức năng khác
            identity.AddClaim(new Claim(AppClaimTypes.MustChangePassword, "true"));
        }
    }

    public override async Task Challenge(JwtBearerChallengeContext context)
    {
        // Tự viết response thay cho response rỗng mặc định
        context.HandleResponse();

        var (code, detail) = context.AuthenticateFailure switch
        {
            SecurityTokenExpiredException => ("TOKEN_EXPIRED",
                "Access token đã hết hạn. Gọi POST /api/auth/refresh để lấy token mới."),
            SessionEndedException => ("SESSION_ENDED",
                "Phiên đăng nhập đã kết thúc (đã đăng xuất hoặc tài khoản bị khoá). Vui lòng đăng nhập lại."),
            not null => ("TOKEN_INVALID", "Access token không hợp lệ."),
            null => ("TOKEN_MISSING", "Bạn cần đăng nhập để sử dụng chức năng này.")
        };

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        await WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Chưa xác thực", detail, code);
    }

    public override async Task Forbidden(ForbiddenContext context)
    {
        // Đã đăng nhập nhưng vai trò không đủ, VD sinh viên gọi API của ADMIN
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden, "Không có quyền truy cập",
            "Tài khoản của bạn không có quyền sử dụng chức năng này.", "FORBIDDEN");
    }

    private async Task WriteProblemAsync(HttpContext httpContext, int status, string title, string detail, string code)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}"
        };
        problem.Extensions["code"] = code;

        await _problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });
    }

    /// <summary>Đánh dấu "token hợp lệ nhưng phiên đã bị thu hồi".</summary>
    private sealed class SessionEndedException() : Exception("Phiên đăng nhập đã kết thúc.");
}