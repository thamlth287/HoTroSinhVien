using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Auth;

/// <summary>Nghiệp vụ mật khẩu. Không bao giờ ghi mật khẩu (cũ hay mới) vào log.</summary>
public class PasswordService : IPasswordService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ISessionService _sessionService;
    private readonly LoginOptions _loginOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PasswordService> _logger;

    public PasswordService(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        ISessionService sessionService,
        IOptions<LoginOptions> loginOptions,
        TimeProvider timeProvider,
        ILogger<PasswordService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _sessionService = sessionService;
        _loginOptions = loginOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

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

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        user.PasswordChangedAt = now;
        user.MustChangePassword = false;   // đã đổi xong mật khẩu tạm (BR-05)
        user.FailedLoginCount = 0;
        user.UpdatedAt = now;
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
}