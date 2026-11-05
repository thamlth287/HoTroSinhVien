using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Admin;

public class AdminUserService : IAdminUserService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ISessionService _sessionService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminUserService> _logger;

    public AdminUserService(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        ISessionService sessionService,
        TimeProvider timeProvider,
        ILogger<AdminUserService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _sessionService = sessionService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<MessageResponse> SetTemporaryPasswordAsync(string adminId, string studentId, SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var code = studentId.Trim();

        // Chỉ cấp cho SINH VIÊN; Admin không dùng chức năng này với tài khoản Admin
        var student = await _db.Users.FirstOrDefaultAsync(
            u => u.UserId == code && u.Role == UserRoles.Student, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy sinh viên {code}.");

        if (student.Status == UserStatuses.Pending)
        {
            throw new ConflictException(
                $"Sinh viên {student.UserId} chưa xác thực email. Sinh viên cần xác thực email hoặc đăng ký lại.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        student.PasswordHash = _passwordHasher.HashPassword(student, request.TemporaryPassword);
        student.MustChangePassword = true;      // BR-05: bắt buộc đổi ở lần đăng nhập kế tiếp
        student.PasswordChangedAt = now;
        student.FailedLoginCount = 0;
        student.LockedUntil = null;             // gỡ khoá tạm do nhập sai
        student.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);

        // Mật khẩu cũ có thể đã lộ -> đăng xuất sinh viên khỏi mọi thiết bị
        var revoked = await _sessionService.RevokeAllAsync(
            student.UserId, SessionRevokeReasons.PasswordChanged, cancellationToken: cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        // Ghi AI làm, cho AI - KHÔNG ghi mật khẩu
        _logger.LogInformation("Admin {AdminId} cấp mật khẩu tạm cho {StudentId}, thu hồi {Count} phiên",
            adminId, student.UserId, revoked);

        var lockedNote = student.Status == UserStatuses.Locked
            ? " Lưu ý: tài khoản đang bị khoá, sinh viên chưa đăng nhập được cho tới khi được mở khoá."
            : string.Empty;
        return new MessageResponse(
            $"Đã cấp mật khẩu tạm cho {student.UserId}. Sinh viên phải đổi mật khẩu ở lần đăng nhập kế tiếp.{lockedNote}");
    }
}