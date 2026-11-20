using System.Security.Cryptography;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Email;
using HoTroSinhVien.Services.Grades.Import;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Xử lý nghiệp vụ tài khoản.</summary>
public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IVerificationCodeService _verificationCodes;
    private readonly IEmailService _emailService;
    private readonly IGradeImportService _gradeImports;
    private readonly ISessionService _sessionService;
    private readonly VerificationCodeOptions _codeOptions;
    private readonly LoginOptions _loginOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        IVerificationCodeService verificationCodes,
        IEmailService emailService,
        IGradeImportService gradeImports,
        ISessionService sessionService,
        IOptions<VerificationCodeOptions> codeOptions,
        IOptions<LoginOptions> loginOptions,
        TimeProvider timeProvider,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _verificationCodes = verificationCodes;
        _emailService = emailService;
        _gradeImports = gradeImports;
        _sessionService = sessionService;
        _codeOptions = codeOptions.Value;
        _loginOptions = loginOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // A1 - ĐĂNG KÝ

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, string? requestIp, CancellationToken cancellationToken = default)
    {
        // 1.
        var studentCode = request.StudentCode.Trim().ToUpperInvariant();
        var email = StudentAccountRules.SchoolEmailOf(studentCode);
        var fullName = request.FullName.Trim();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == studentCode, cancellationToken);

        if (user is not null && user.Status != UserStatuses.Pending)
        {
            // Mã SV đã xác thực (ACTIVE) hoặc bị khoá (LOCKED) -> không cho đăng ký lại
            throw new ConflictException($"Mã sinh viên {studentCode} đã được đăng ký.");
        }

        if (user is not null)
        {
            // BR-30: mã SV đang PENDING -> cập nhật họ tên (sửa chỗ gõ nhầm) và gửi mã mới.
            // Không còn mật khẩu để ghi đè: mật khẩu chỉ được đặt khi nhập đúng mã trong email trường.
            user.FullName = fullName;
            user.UpdatedAt = _timeProvider.GetVietnamNow();
        }
        else
        {
            if (await _db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            {
                throw new ConflictException($"Email {email} đã được sử dụng.");
            }

            // Vai trò luôn là STUDENT (BR-03), trạng thái PENDING cho tới khi xác thực email
            user = new User
            {
                UserId = studentCode,
                Email = email,
                FullName = fullName,
                Role = UserRoles.Student,
                Status = UserStatuses.Pending,
                StudentProfile = NewStudentProfile(studentCode)
            };
            // Cột password_hash bắt buộc: điền mã băm của một chuỗi ngẫu nhiên không ai biết.
            // Tài khoản PENDING không đăng nhập được; mật khẩu thật đặt ở bước xác thực email.
            user.PasswordHash = _passwordHasher.HashPassword(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            _db.Users.Add(user);
        }

        try
        {
            // Một SaveChanges = một transaction (users + student_profiles)
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConflictException("Mã sinh viên hoặc email đã được đăng ký.");
        }

        // 2.
        await SendVerificationEmailAsync(user, requestIp, cancellationToken);

        _logger.LogInformation("Sinh viên {StudentCode} đăng ký, chờ xác thực email", studentCode);

        return new RegisterResponse(
            user.UserId,
            user.FullName,
            user.Email,
            user.Role,
            user.Status,
            user.CreatedAt,
            $"Đã gửi mã xác thực tới {user.Email}. Nhập mã và đặt mật khẩu trong {_codeOptions.LifetimeMinutes} phút.");
    }

    public async Task<MessageResponse> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        var user = await FindStudentByEmailAsync(request.Email, cancellationToken);

        if (user.Status == UserStatuses.Active)
        {
            throw new ConflictException("Email này đã được xác thực. Bạn có thể đăng nhập.");
        }

        if (user.Status == UserStatuses.Locked)
        {
            throw new ForbiddenException("Tài khoản đã bị khoá. Vui lòng liên hệ quản trị viên.");
        }

        // Sai hoặc hết hạn -> BusinessRuleException (422) từ VerificationCodeService
        await _verificationCodes.VerifyAsync(user, VerificationPurposes.EmailVerification, request.Code, cancellationToken);

        // Nhập đúng mã = chủ email trường -> người này đặt mật khẩu (sửa 20/11/2026: trước đây mật khẩu đặt lúc
        // đăng ký nên người khác đăng ký lại mã SV đang chờ có thể chiếm tài khoản).
        var now = _timeProvider.GetVietnamNow();
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        user.PasswordChangedAt = now;
        user.Status = UserStatuses.Active;
        user.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Sinh viên {StudentCode} đã xác thực email", user.UserId);

        // Điểm Khảo thí đã nhập trước khi SV có tài khoản -> ghi vào bảng điểm ngay (lỗi không chặn việc xác thực)
        var gradeNote = string.Empty;
        try
        {
            var applied = await _gradeImports.ApplyWaitingRowsAsync(user.UserId, cancellationToken);
            if (applied > 0)
            {
                gradeNote = $" Đã có {applied} môn trong bảng điểm từ dữ liệu Khảo thí.";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Không ghi được điểm đang chờ cho SV {StudentCode}", user.UserId);
        }

        return new MessageResponse("Xác thực email thành công. Bạn có thể đăng nhập." + gradeNote);
    }

    public async Task<MessageResponse> ResendVerificationAsync(ResendVerificationRequest request, string? requestIp, CancellationToken cancellationToken = default)
    {
        var user = await FindStudentByEmailAsync(request.Email, cancellationToken);

        if (user.Status != UserStatuses.Pending)
        {
            throw new ConflictException("Tài khoản này không ở trạng thái chờ xác thực.");
        }

        await SendVerificationEmailAsync(user, requestIp, cancellationToken);
        return new MessageResponse(
            $"Đã gửi lại mã xác thực tới {user.Email}. Mã có hiệu lực trong {_codeOptions.LifetimeMinutes} phút.");
    }

    // A2, A3 - ĐĂNG NHẬP

    public async Task<LoginResponse> LoginAsync(LoginRequest request, string? requestIp, string? userAgent, CancellationToken cancellationToken = default)
    {
        var loginName = request.UserId.Trim();
        var now = _timeProvider.GetVietnamNow();
        userAgent = Truncate(userAgent, 255);

        // Collation CI: "ct080101" tìm được "CT080101"
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == loginName, cancellationToken);

        // Các trường hợp bị từ chối trước khi kiểm tra mật khẩu
        if (user is null)
        {
            await RejectAsync(null, loginName, LoginFailureReasons.UserNotFound, requestIp, userAgent, now,
                new UnauthorizedException($"Tài khoản {loginName} không tồn tại."), cancellationToken);
        }

        if (user!.Status == UserStatuses.Pending)
        {
            // BR-31: chưa xác thực email -> chưa được đăng nhập
            await RejectAsync(user.UserId, loginName, LoginFailureReasons.NotVerified, requestIp, userAgent, now,
                new ForbiddenException($"Tài khoản chưa xác thực email. Vui lòng nhập mã đã gửi tới {user.Email} hoặc yêu cầu gửi lại mã."),
                cancellationToken);
        }

        if (user.Status == UserStatuses.Locked)
        {
            // BR-05: bị quản trị viên khoá
            await RejectAsync(user.UserId, loginName, LoginFailureReasons.AccountLocked, requestIp, userAgent, now,
                new ForbiddenException("Tài khoản đã bị khoá. Vui lòng liên hệ quản trị viên."), cancellationToken);
        }

        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            // BR-04: đang trong thời gian khoá tạm
            var minutesLeft = (int)Math.Ceiling((lockedUntil - now).TotalMinutes);
            await RejectAsync(user.UserId, loginName, LoginFailureReasons.TemporarilyLocked, requestIp, userAgent, now,
                new ForbiddenException($"Tài khoản đang tạm khoá do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau {minutesLeft} phút."),
                cancellationToken);
        }

        // Kiểm tra mật khẩu
        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

        if (result == PasswordVerificationResult.Failed)
        {
            // BR-04: báo rõ sai mật khẩu; đủ số lần thì khoá tạm
            user.FailedLoginCount++;
            string message;
            if (user.FailedLoginCount >= _loginOptions.MaxFailedAttempts)
            {
                user.FailedLoginCount = 0;
                user.LockedUntil = now.AddMinutes(_loginOptions.LockoutMinutes);
                message = $"Sai mật khẩu. Tài khoản bị tạm khoá {_loginOptions.LockoutMinutes} phút do nhập sai {_loginOptions.MaxFailedAttempts} lần.";
            }
            else
            {
                var remaining = _loginOptions.MaxFailedAttempts - user.FailedLoginCount;
                message = $"Sai mật khẩu. Bạn còn {remaining} lần thử.";
            }

            user.UpdatedAt = now;
            await RejectAsync(user.UserId, loginName, LoginFailureReasons.WrongPassword, requestIp, userAgent, now,
                new UnauthorizedException(message), cancellationToken);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Mật khẩu đúng nhưng băm theo thuật toán cũ -> băm lại theo chuẩn hiện tại
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        }

        // Thành công
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.LastLoginAt = now;
        user.UpdatedAt = now;

        _db.LoginHistories.Add(NewLoginHistory(user.UserId, loginName, null, requestIp, userAgent, now));

        // Tạo phiên + cấp token.
        var response = await _sessionService.StartSessionAsync(user, requestIp, userAgent, cancellationToken);

        _logger.LogInformation("{UserId} đăng nhập thành công", user.UserId);
        return response;
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
                   ?? throw new NotFoundException("Tài khoản không còn tồn tại.");
        return CurrentUserResponse.From(user);
    }

    // Hàm dùng chung (private)

    /// <summary>Ghi nhật ký đăng nhập thất bại (H4), lưu thay đổi, rồi ném lỗi tương ứng.</summary>
    private async Task RejectAsync(string? userId, string loginName, string reason, string? requestIp, string? userAgent,
        DateTime now, AppException error, CancellationToken cancellationToken)
    {
        _db.LoginHistories.Add(NewLoginHistory(userId, loginName, reason, requestIp, userAgent, now));
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogWarning("Đăng nhập thất bại: {LoginName} - {Reason}", loginName, reason);
        throw error;
    }

    private static LoginHistory NewLoginHistory(string? userId, string loginName, string? failureReason,
        string? requestIp, string? userAgent, DateTime now) => new()
    {
        UserId = userId,
        UsernameAttempted = Truncate(loginName, 150) ?? string.Empty,
        IsSuccess = failureReason is null,
        FailureReason = failureReason,
        IpAddress = requestIp,
        UserAgent = userAgent,
        AttemptedAt = now
    };

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];

    private async Task<User> FindStudentByEmailAsync(string rawEmail, CancellationToken cancellationToken)
    {
        // Collation của CSDL không phân biệt hoa thường -> SV gõ ct080101@... hay CT080101@... đều tìm được
        var email = rawEmail.Trim();
        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email && u.Role == UserRoles.Student, cancellationToken);

        // Báo rõ "chưa đăng ký", thống nhất với BR-04
        return user ?? throw new NotFoundException($"Email {email} chưa được đăng ký.");
    }

    private async Task SendVerificationEmailAsync(User user, string? requestIp, CancellationToken cancellationToken)
    {
        var code = await _verificationCodes.IssueAsync(user, VerificationPurposes.EmailVerification, requestIp, cancellationToken);
        var (subject, body) = EmailTemplates.EmailVerification(user.FullName, code, _codeOptions.LifetimeMinutes);
        await _emailService.SendAsync(user.Email, subject, body, cancellationToken);
    }

    /// <summary>Hồ sơ học tập suy ra từ mã SV: CT080248 -> ngành CNTT, khóa CT8, lớp CT8B.</summary>
    private static StudentProfile NewStudentProfile(string studentCode)
    {
        var info = StudentAccountRules.Parse(studentCode);
        return new StudentProfile { Major = info.MajorName, Cohort = info.Cohort, ClassName = info.ClassName };
    }

    /// <summary>SQL Server báo lỗi 2601/2627 khi vi phạm UNIQUE index/constraint.</summary>
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
