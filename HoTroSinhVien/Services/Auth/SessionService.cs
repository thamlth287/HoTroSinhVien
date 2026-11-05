using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Auth;

/// <summary>
/// Phiên đăng nhập. Mỗi lần đăng nhập = 1 dòng auth_sessions.
/// CSDL chỉ giữ BẢN BĂM của refresh token; token gốc chỉ client giữ.
/// </summary>
public class SessionService : ISessionService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly AppDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly JwtOptions _jwtOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SessionService> _logger;

    public SessionService(
        AppDbContext db,
        ITokenService tokenService,
        IOptions<JwtOptions> jwtOptions,
        TimeProvider timeProvider,
        ILogger<SessionService> logger)
    {
        _db = db;
        _tokenService = tokenService;
        _jwtOptions = jwtOptions.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<LoginResponse> StartSessionAsync(User user, string? requestIp, string? userAgent, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var (refreshToken, refreshTokenHash) = _tokenService.CreateRefreshToken();

        var session = new AuthSession
        {
            UserId = user.UserId,
            RefreshTokenHash = refreshTokenHash,
            UserAgent = Truncate(userAgent, 255),
            IpAddress = requestIp,
            CreatedAt = now,
            ExpiresAt = now.AddDays(_jwtOptions.RefreshTokenDays)
        };
        _db.AuthSessions.Add(session);

        // Lưu MỘT lần: phiên mới + các thay đổi khác đang chờ (cập nhật users, login_histories, thu hồi phiên cũ)
        await _db.SaveChangesAsync(cancellationToken);

        // Sau khi lưu mới có AuthSessionId -> đưa vào access token (claim "sid")
        var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user, session.AuthSessionId);

        return new LoginResponse(
            accessToken,
            accessExpiresAt.ToOffset(VietnamOffset),
            refreshToken,
            new DateTimeOffset(session.ExpiresAt, VietnamOffset),
            CurrentUserResponse.From(user));
    }

    public async Task<LoginResponse> RefreshAsync(string refreshToken, string? requestIp, string? userAgent, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        var hash = _tokenService.HashRefreshToken(refreshToken.Trim());

        var session = await _db.AuthSessions
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, cancellationToken);

        if (session is null)
        {
            throw new UnauthorizedException("Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.");
        }

        if (session.RevokedAt is not null)
        {
            if (session.RevokedReason == SessionRevokeReasons.Rotated)
            {
                // Refresh token ĐÃ được đổi lấy token mới mà vẫn bị gửi lại -> có thể đã bị đánh cắp.
                // An toàn nhất: thu hồi mọi phiên của tài khoản, buộc đăng nhập lại.
                var revoked = await RevokeAllAsync(session.UserId, SessionRevokeReasons.ReuseDetected,
                    cancellationToken: cancellationToken);
                _logger.LogWarning(
                    "Refresh token đã xoay vòng bị dùng lại - tài khoản {UserId}, thu hồi {Count} phiên",
                    session.UserId, revoked);
                throw new UnauthorizedException(
                    "Phiên đăng nhập đã kết thúc. Vì an toàn, tài khoản đã được đăng xuất khỏi mọi thiết bị. Vui lòng đăng nhập lại.");
            }

            // Đã đăng xuất / đổi mật khẩu / bị khoá: chỉ báo phiên kết thúc, không ảnh hưởng phiên khác
            throw new UnauthorizedException("Phiên đăng nhập đã kết thúc. Vui lòng đăng nhập lại.");
        }

        if (session.ExpiresAt <= now)
        {
            throw new UnauthorizedException("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
        }

        if (session.User.Status != UserStatuses.Active)
        {
            session.RevokedAt = now;
            session.RevokedReason = SessionRevokeReasons.AccountLocked;
            await _db.SaveChangesAsync(cancellationToken);
            throw new ForbiddenException("Tài khoản đã bị khoá. Vui lòng liên hệ quản trị viên.");
        }

        // Xoay vòng: thu hồi phiên cũ, tạo phiên mới (refresh token cũ hết giá trị)
        session.RevokedAt = now;
        session.RevokedReason = SessionRevokeReasons.Rotated;
        return await StartSessionAsync(session.User, requestIp, userAgent, cancellationToken);
    }

    public async Task<MessageResponse> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = _tokenService.HashRefreshToken(refreshToken.Trim());
        var session = await _db.AuthSessions.FirstOrDefaultAsync(
            s => s.RefreshTokenHash == hash && s.RevokedAt == null, cancellationToken);

        if (session is not null)
        {
            session.RevokedAt = _timeProvider.GetVietnamNow();
            session.RevokedReason = SessionRevokeReasons.Logout;
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("{UserId} đăng xuất phiên {SessionId}", session.UserId, session.AuthSessionId);
        }

        // Token sai / đã đăng xuất rồi vẫn trả thành công: đăng xuất 2 lần không phải lỗi
        return new MessageResponse("Đã đăng xuất.");
    }

    public async Task<MessageResponse> LogoutAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        var count = await RevokeAllAsync(userId, SessionRevokeReasons.LogoutAll, cancellationToken: cancellationToken);
        _logger.LogInformation("{UserId} đăng xuất khỏi {Count} phiên", userId, count);
        return new MessageResponse($"Đã đăng xuất khỏi {count} phiên đăng nhập.");
    }

    public async Task<int> RevokeAllAsync(string userId, string reason, long? exceptSessionId = null, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();

        // Một câu UPDATE trực tiếp trên CSDL, không cần tải từng dòng lên
        return await _db.AuthSessions
            .Where(s => s.UserId == userId
                        && s.RevokedAt == null
                        && s.ExpiresAt > now
                        && (exceptSessionId == null || s.AuthSessionId != exceptSessionId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.RevokedAt, now)
                .SetProperty(s => s.RevokedReason, reason), cancellationToken);
    }

    public async Task<ActiveSessionInfo?> FindActiveSessionAsync(string userId, long sessionId, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();
        return await _db.AuthSessions
            .Where(s => s.AuthSessionId == sessionId
                        && s.UserId == userId
                        && s.RevokedAt == null
                        && s.ExpiresAt > now
                        && s.User.Status == UserStatuses.Active)
            .Select(s => new ActiveSessionInfo(s.User.MustChangePassword))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];
}