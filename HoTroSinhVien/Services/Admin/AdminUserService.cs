using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Admin;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Admin;

/// <summary>
/// Quản trị tài khoản. Quy tắc an toàn:
/// - Admin không khoá chính mình, không tự cấp mật khẩu tạm cho mình.
/// - Luôn còn ít nhất 1 Admin ACTIVE (không khoá được Admin cuối cùng).
/// - Không bao giờ ghi mật khẩu vào log hay trả về response.
/// </summary>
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

    // ===================== DANH SÁCH =====================

    public async Task<PagedResponse<AdminUserResponse>> GetUsersAsync(UserListQuery query, CancellationToken cancellationToken = default)
    {
        var users = _db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var role = query.Role.Trim().ToUpperInvariant();
            users = users.Where(u => u.Role == role);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim().ToUpperInvariant();
            users = users.Where(u => u.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // EF Core tạo LIKE có tham số -> không bị SQL injection; collation CI -> không phân biệt hoa thường
            var keyword = query.Search.Trim();
            users = users.Where(u => u.UserId.Contains(keyword)
                                     || u.FullName.Contains(keyword)
                                     || u.Email.Contains(keyword));
        }

        var totalCount = await users.CountAsync(cancellationToken);
        var items = await users
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.UserId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(u => new AdminUserResponse(
                u.UserId, u.FullName, u.Email, u.Role, u.Status,
                u.MustChangePassword, u.LockedUntil, u.LastLoginAt, u.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AdminUserResponse>(items, query.Page, query.PageSize, totalCount);
    }

    // ===================== TẠO ADMIN =====================

    public async Task<AdminUserResponse> CreateAdminAsync(string actorId, CreateAdminRequest request, CancellationToken cancellationToken = default)
    {
        var userId = request.UserId.Trim().ToLowerInvariant();
        var email = request.Email.Trim();

        if (await _db.Users.AnyAsync(u => u.UserId == userId, cancellationToken))
        {
            throw new ConflictException($"Tên đăng nhập {userId} đã được sử dụng.");
        }

        if (await _db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new ConflictException($"Email {email} đã được sử dụng.");
        }

        var admin = new User
        {
            UserId = userId,
            Email = email,
            FullName = request.FullName.Trim(),
            Role = UserRoles.Admin,          // vai trò do SERVER đặt, không lấy từ request
            Status = UserStatuses.Active,
            MustChangePassword = true,       // BR-05: đổi mật khẩu ở lần đăng nhập đầu
            PasswordChangedAt = _timeProvider.GetVietnamNow()
        };
        admin.PasswordHash = _passwordHasher.HashPassword(admin, request.TemporaryPassword);
        _db.Users.Add(admin);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("Tên đăng nhập hoặc email đã được sử dụng.");
        }

        _logger.LogInformation("Admin {ActorId} tạo Admin mới {AdminId}", actorId, userId);
        return AdminUserResponse.From(admin);
    }

    // ===================== KHOÁ / MỞ KHOÁ =====================

    public async Task<MessageResponse> LockAsync(string actorId, string userId, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(userId, cancellationToken);
        EnsureNotSelf(actorId, user, "khoá");

        if (user.Status == UserStatuses.Locked)
        {
            throw new ConflictException($"Tài khoản {user.UserId} đã bị khoá từ trước.");
        }

        if (user.Status == UserStatuses.Pending)
        {
            throw new ConflictException($"Tài khoản {user.UserId} chưa xác thực email nên chưa đăng nhập được, không cần khoá.");
        }

        if (user.Role == UserRoles.Admin)
        {
            await EnsureAnotherActiveAdminAsync(user.UserId, cancellationToken);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        user.Status = UserStatuses.Locked;
        user.UpdatedAt = _timeProvider.GetVietnamNow();
        await _db.SaveChangesAsync(cancellationToken);

        // Đăng xuất ngay khỏi mọi thiết bị (access token cũng mất hiệu lực nhờ kiểm tra phiên mỗi request)
        var revoked = await _sessionService.RevokeAllAsync(
            user.UserId, SessionRevokeReasons.AccountLocked, cancellationToken: cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} khoá tài khoản {UserId}, thu hồi {Count} phiên", actorId, user.UserId, revoked);
        return new MessageResponse($"Đã khoá tài khoản {user.UserId}.");
    }

    public async Task<MessageResponse> UnlockAsync(string actorId, string userId, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var user = await FindUserAsync(userId, cancellationToken);

        var isTemporarilyLocked = user.LockedUntil is { } lockedUntil && lockedUntil > now;
        if (user.Status != UserStatuses.Locked && !isTemporarilyLocked)
        {
            throw new ConflictException($"Tài khoản {user.UserId} không bị khoá.");
        }

        if (user.Status == UserStatuses.Locked)
        {
            user.Status = UserStatuses.Active;
        }

        user.LockedUntil = null;        // gỡ khoá tạm 15 phút (BR-04)
        user.FailedLoginCount = 0;
        user.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Admin {ActorId} mở khoá tài khoản {UserId}", actorId, user.UserId);
        return new MessageResponse($"Đã mở khoá tài khoản {user.UserId}.");
    }

    // ===================== MẬT KHẨU TẠM =====================

    public async Task<MessageResponse> SetTemporaryPasswordAsync(string actorId, string userId, SetTemporaryPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var user = await FindUserAsync(userId, cancellationToken);

        // Tự đổi mật khẩu của mình thì dùng /api/auth/change-password
        EnsureNotSelf(actorId, user, "cấp mật khẩu tạm cho");

        if (user.Status == UserStatuses.Pending)
        {
            throw new ConflictException(
                $"Tài khoản {user.UserId} chưa xác thực email. Sinh viên cần xác thực email hoặc đăng ký lại.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(user, request.TemporaryPassword);
        user.MustChangePassword = true;      // BR-05: bắt buộc đổi ở lần đăng nhập kế tiếp
        user.PasswordChangedAt = now;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;             // gỡ khoá tạm do nhập sai
        user.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);

        // Mật khẩu cũ có thể đã lộ -> đăng xuất khỏi mọi thiết bị
        var revoked = await _sessionService.RevokeAllAsync(
            user.UserId, SessionRevokeReasons.PasswordChanged, cancellationToken: cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        // Ghi AI làm, cho AI - KHÔNG ghi mật khẩu
        _logger.LogInformation("Admin {ActorId} cấp mật khẩu tạm cho {UserId}, thu hồi {Count} phiên",
            actorId, user.UserId, revoked);

        var lockedNote = user.Status == UserStatuses.Locked
            ? " Lưu ý: tài khoản đang bị khoá, chưa đăng nhập được cho tới khi được mở khoá."
            : string.Empty;
        return new MessageResponse(
            $"Đã cấp mật khẩu tạm cho {user.UserId}. Người dùng phải đổi mật khẩu ở lần đăng nhập kế tiếp.{lockedNote}");
    }

    // ===================== Hàm dùng chung (private) =====================

    private async Task<User> FindUserAsync(string userId, CancellationToken cancellationToken)
    {
        var id = userId.Trim();
        return await _db.Users.FirstOrDefaultAsync(u => u.UserId == id, cancellationToken)
               ?? throw new NotFoundException($"Không tìm thấy tài khoản {id}.");
    }

    private static void EnsureNotSelf(string actorId, User target, string action)
    {
        if (string.Equals(actorId, target.UserId, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException($"Bạn không thể tự {action} tài khoản của chính mình.");
        }
    }

    /// <summary>Phải còn ít nhất một Admin ACTIVE khác -> hệ thống không bao giờ mất quyền quản trị.</summary>
    private async Task EnsureAnotherActiveAdminAsync(string exceptUserId, CancellationToken cancellationToken)
    {
        var otherActiveAdmins = await _db.Users.CountAsync(
            u => u.Role == UserRoles.Admin && u.Status == UserStatuses.Active && u.UserId != exceptUserId,
            cancellationToken);

        if (otherActiveAdmins == 0)
        {
            throw new BusinessRuleException(
                "Không thể khoá Admin cuối cùng đang hoạt động. Hãy tạo hoặc mở khoá một Admin khác trước.");
        }
    }
}