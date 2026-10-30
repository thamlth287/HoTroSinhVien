using HoTroSinhVien.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Middleware;

/// <summary>
/// Bắt MỌI exception chưa được xử lý trong pipeline,
/// đổi thành HTTP response dạng ProblemDetails với status code phù hợp.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment environment)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        int statusCode;
        string title;
        string detail;

        if (exception is AppException appException)
        {
            // Lỗi nghiệp vụ có chủ đích: trả nguyên thông báo cho client
            statusCode = appException.StatusCode;
            title = appException.Title;
            detail = appException.Message;

            _logger.LogWarning(
                "Lỗi nghiệp vụ {StatusCode} tại {Method} {Path}: {Message}",
                statusCode, httpContext.Request.Method, httpContext.Request.Path, appException.Message);
        }
        else
        {
            // Lỗi bất ngờ: chỉ hiện chi tiết khi Development
            statusCode = StatusCodes.Status500InternalServerError;
            title = "Lỗi hệ thống";
            detail = _environment.IsDevelopment()
                ? exception.Message
                : "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.";

            _logger.LogError(
                exception,
                "Lỗi không xử lý tại {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}"
        };

        // Lỗi vi phạm quy tắc: gửi kèm mã BR để frontend/kiểm thử đối chiếu
        if (exception is BusinessRuleException { RuleCode: not null } ruleException)
        {
            problemDetails.Extensions["ruleCode"] = ruleException.RuleCode;
        }

        // Ghi JSON ProblemDetails ra response (tự thêm "type" và "traceId")
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }
}