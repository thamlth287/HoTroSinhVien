namespace HoTroSinhVien.Exceptions;

/// <summary>
/// Lớp cha của mọi lỗi nghiệp vụ "có chủ đích" trong hệ thống.
/// Mỗi lớp con gắn sẵn một HTTP status code và tiêu đề.
/// GlobalExceptionHandler đọc 2 thông tin này để tạo response.
/// </summary>
public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }

    protected AppException(int statusCode, string title, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }
}

/// <summary>401 - Chưa xác thực hoặc thông tin đăng nhập sai.</summary>
public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message)
        : base(StatusCodes.Status401Unauthorized, "Chưa xác thực", message) { }
}

/// <summary>403 - Đã đăng nhập nhưng không có quyền.</summary>
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(StatusCodes.Status403Forbidden, "Không có quyền truy cập", message) { }
}

/// <summary>404 - Không tìm thấy dữ liệu (hoặc dữ liệu không thuộc về người gọi).</summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(StatusCodes.Status404NotFound, "Không tìm thấy dữ liệu", message) { }
}

/// <summary>409 - Trùng dữ liệu phải duy nhất (mã SV, email...).</summary>
public sealed class ConflictException : AppException
{
    public ConflictException(string message)
        : base(StatusCodes.Status409Conflict, "Dữ liệu bị trùng", message) { }
}

/// <summary>
/// 422 - Dữ liệu đúng định dạng nhưng vi phạm quy tắc nghiệp vụ.
/// RuleCode = mã quy tắc trong tài liệu yêu cầu, ví dụ "BR-09".
/// </summary>
public sealed class BusinessRuleException : AppException
{
    public string? RuleCode { get; }

    public BusinessRuleException(string message, string? ruleCode = null)
        : base(StatusCodes.Status422UnprocessableEntity, "Vi phạm quy tắc nghiệp vụ", message)
    {
        RuleCode = ruleCode;
    }
}

/// <summary>503 - Dịch vụ bên ngoài (SMTP, ...) đang lỗi, client có thể thử lại sau.</summary>
public sealed class ExternalServiceException : AppException
{
    public ExternalServiceException(string message)
        : base(StatusCodes.Status503ServiceUnavailable, "Dịch vụ tạm thời không khả dụng", message) { }
}

/// <summary>429 - Gửi yêu cầu quá nhiều lần trong thời gian ngắn (VD: xin mã xác thực, BR-27).</summary>
public sealed class TooManyRequestsException : AppException
{
    public TooManyRequestsException(string message)
        : base(StatusCodes.Status429TooManyRequests, "Quá nhiều yêu cầu", message) { }
}