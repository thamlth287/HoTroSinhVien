using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Nghiệp vụ mật khẩu. Không bao giờ ghi mật khẩu (cũ hay mới) hay mã xác thực vào log.</summary>
public class PasswordService : IPasswordService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ISessionService _sessionService;
    private readonly IVerificationCodeService _verificationCodes;
    private readonly IEmailService _emailService;
    private readonly LoginOptions _loginOptions;
    private readonly VerificationCodeOptions _codeOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PasswordService> _logger;

    public PasswordService(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        ISessionService sessionService,
        IVerificationCodeService verificationCodes,
        IEmailService emailService,
        IOptions<LoginOptions> loginOptions,
        IOptions<VerificationCodeOptions> codeOptions,
        TimeProvider timeProvider,
        ILogger<PasswordService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _sessionService = sessionService;
        _verificationCodes = verificationCodes;
        _emailService = emailService;
        _loginOptions = loginOptions.Value;
        _codeOptions = codeOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // ===================== A6 - ĐỔI MẬT KHẨU =====================

    public async Task<MessageResponse> ChangePasswordAsync(string userId, long currentSessionId, ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
                   ?? throw new NotFoundException("Tài khoản không còn tồn tại.");

        // Dùng chung bộ đếm sai với đăng nhập (BR-04): người cầm token lấy cắp
        // cũng không thể thử mật khẩu hiện tại vô hạn lần.
        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            var minutesLeft = (int)Math.Ceiling((lockedUntil - now).TotalMinutes);
            throw new ForbiddenException(
                $"Bạn đã nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau {minutesLeft} phút.");
        }

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            string message;
            if (user.FailedLoginCount >= _loginOptions.MaxFailedAttempts)
            {
                user.FailedLoginCount = 0;
                user.LockedUntil = now.AddMinutes(_loginOptions.LockoutMinutes);
                message = $"Mật khẩu hiện tại không đúng. Tài khoản bị tạm khoá {_loginOptions.LockoutMinutes} phút do nhập sai {_loginOptions.MaxFailedAttempts} lần.";
            }
            else
            {
                var remaining = _loginOptions.MaxFailedAttempts - user.FailedLoginCount;
                message = $"Mật khẩu hiện tại không đúng. Bạn còn {remaining} lần thử.";
            }

            user.UpdatedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("{UserId} nhập sai mật khẩu hiện tại khi đổi mật khẩu", userId);
            throw new BusinessRuleException(message);
        }

        // Đổi mật khẩu + thu hồi phiên khác trong CÙNG một transaction:
        // hoặc cả hai thành công, hoặc không có gì thay đổi.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        SetNewPassword(user, request.NewPassword, now);
        await _db.SaveChangesAsync(cancellationToken);

        // BR-28: đăng xuất mọi thiết bị khác, giữ phiên đang dùng
        var revoked = await _sessionService.RevokeAllAsync(
            userId, SessionRevokeReasons.PasswordChanged, currentSessionId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("{UserId} đổi mật khẩu, thu hồi {Count} phiên khác", userId, revoked);
        return new MessageResponse(revoked > 0
            ? $"Đổi mật khẩu thành công. Đã đăng xuất {revoked} phiên trên thiết bị khác."
            : "Đổi mật khẩu thành công.");
    }

    // ===================== A7 - QUÊN MẬT KHẨU =====================

    public async Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, string? requestIp,
        CancellationToken cancellationToken = default)
    {
        var user = await FindStudentByEmailAsync(request.Email, cancellationToken);
        EnsureCanResetPassword(user);

        // Quá 3 mã / 15 phút -> 429 (BR-27); mã cũ chưa dùng bị vô hiệu (BR-26)
        var code = await _verificationCodes.IssueAsync(user, VerificationPurposes.PasswordReset, requestIp, cancellationToken);
        var (subject, body) = EmailTemplates.PasswordReset(user.FullName, code, _codeOptions.LifetimeMinutes);
        await _emailService.SendAsync(user.Email, subject, body, cancellationToken);

        _logger.LogInformation("{UserId} yêu cầu mã đặt lại mật khẩu", user.UserId);
        return new MessageResponse(
            $"Đã gửi mã đặt lại mật khẩu tới {user.Email}. Mã có hiệu lực trong {_codeOptions.LifetimeMinutes} phút.");
    }

    // ===================== A8 - ĐẶT LẠI MẬT KHẨU =====================

    public async Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var user = await FindStudentByEmailAsync(request.Email, cancellationToken);
        EnsureCanResetPassword(user);

        // Sai -> 422 kèm số lần còn lại; sai 5 lần -> huỷ mã; đúng -> mã bị đánh dấu đã dùng (BR-26)
        await _verificationCodes.VerifyAsync(user, VerificationPurposes.PasswordReset, request.Code, cancellationToken);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        SetNewPassword(user, request.NewPassword, now);
        // Người dùng đã chứng minh sở hữu email -> gỡ khoá tạm do nhập sai mật khẩu (BR-04)
        user.LockedUntil = null;
        await _db.SaveChangesAsync(cancellationToken);

        // BR-28: không biết ai đang giữ phiên cũ -> đăng xuất TẤT CẢ thiết bị
        var revoked = await _sessionService.RevokeAllAsync(
            user.UserId, SessionRevokeReasons.PasswordChanged, cancellationToken: cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("{UserId} đặt lại mật khẩu, thu hồi {Count} phiên", user.UserId, revoked);
        return new MessageResponse("Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.");
    }

    // ===================== Hàm dùng chung (private) =====================

    private void SetNewPassword(User user, string newPassword, DateTime now)
    {
        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.PasswordChangedAt = now;
        user.MustChangePassword = false;   // đã có mật khẩu do chính người dùng đặt (BR-05)
        user.FailedLoginCount = 0;
        user.UpdatedAt = now;
    }

    /// <summary>Chỉ tài khoản đã xác thực email (ACTIVE) mới được đặt lại mật khẩu.</summary>
    private static void EnsureCanResetPassword(User user)
    {
        if (user.Status == UserStatuses.Pending)
        {
            // BR-31: chưa chứng minh sở hữu email -> phải xác thực email trước
            throw new ForbiddenException(
                "Tài khoản chưa xác thực email. Vui lòng xác thực email (hoặc đăng ký lại) trước khi đặt lại mật khẩu.");
        }

        if (user.Status == UserStatuses.Locked)
        {
            throw new ForbiddenException("Tài khoản đã bị khoá. Vui lòng liên hệ quản trị viên.");
        }
    }

    private async Task<User> FindStudentByEmailAsync(string rawEmail, CancellationToken cancellationToken)
    {
        // Collation không phân biệt hoa thường -> ct080101@... hay CT080101@... đều tìm được
        var email = rawEmail.Trim();
        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email && u.Role == UserRoles.Student, cancellationToken);

        // Báo rõ "chưa đăng ký", thống nhất với BR-04
        return user ?? throw new NotFoundException($"Email {email} chưa được đăng ký.");
    }
}