using HoTroSinhVien.Common;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Middleware;

/// <summary>
/// BR-05: người dùng đang dùng mật khẩu tạm chỉ được gọi các endpoint có [AllowWithTemporaryPassword].
/// Đặt SAU UseAuthentication/UseAuthorization (cần biết người dùng và endpoint đích).
/// </summary>
public sealed class MustChangePasswordMiddleware
{
    private readonly RequestDelegate _next;

    public MustChangePasswordMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IProblemDetailsService problemDetailsService)
    {
        var mustChange = context.User.HasClaim(AppClaimTypes.MustChangePassword, "true");
        var allowed = context.GetEndpoint()?.Metadata.GetMetadata<AllowWithTemporaryPasswordAttribute>() is not null;

        if (mustChange && !allowed)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Cần đổi mật khẩu",
                Detail = "Bạn đang dùng mật khẩu tạm do quản trị viên cấp. Vui lòng đổi mật khẩu trước khi tiếp tục.",
                Instance = $"{context.Request.Method} {context.Request.Path}"
            };
            problem.Extensions["code"] = "PASSWORD_CHANGE_REQUIRED";
            await problemDetailsService.WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
            return;
        }

        await _next(context);
    }
}