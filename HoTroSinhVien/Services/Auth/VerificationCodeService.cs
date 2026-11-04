using System.Security.Cryptography;
using System.Text;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using HoTroSinhVien.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Services.Auth;

/// <summary>
/// Cấp và kiểm tra mã xác thực 6 số (BR-26, BR-27).
/// CSDL chỉ lưu HMAC-SHA256(khoá bí mật, "userId:purpose:mã") - lộ CSDL cũng không suy ra được mã.
/// </summary>
public class VerificationCodeService : IVerificationCodeService
{
    private readonly AppDbContext _db;
    private readonly VerificationCodeOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<VerificationCodeService> _logger;
    private readonly byte[] _hmacKey;

    public VerificationCodeService(
        AppDbContext db,
        IOptions<VerificationCodeOptions> options,
        TimeProvider timeProvider,
        IHostEnvironment environment,
        ILogger<VerificationCodeService> logger)
    {
        _db = db;
        _options = options.Value;
        _timeProvider = timeProvider;
        _environment = environment;
        _logger = logger;
        _hmacKey = Convert.FromBase64String(_options.HmacSecret);
    }

    public async Task<string> IssueAsync(User user, string purpose, string? requestIp, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();

        // BR-27: giới hạn số mã gửi trong một khoảng thời gian
        var windowStart = now.AddMinutes(-_options.RequestWindowMinutes);
        var recentCount = await _db.VerificationCodes.CountAsync(
            c => c.UserId == user.UserId && c.Purpose == purpose && c.CreatedAt >= windowStart,
            cancellationToken);
        if (recentCount >= _options.MaxRequestsPerWindow)
        {
            throw new TooManyRequestsException(
                $"Bạn đã yêu cầu {recentCount} mã trong {_options.RequestWindowMinutes} phút. Vui lòng thử lại sau.");
        }

        // BR-26: gửi mã mới thì mọi mã cũ chưa dùng (cùng mục đích) bị vô hiệu
        var oldCodes = await _db.VerificationCodes
            .Where(c => c.UserId == user.UserId && c.Purpose == purpose && c.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var oldCode in oldCodes)
        {
            oldCode.UsedAt = now;
        }

        // Mã 6 số từ bộ sinh số ngẫu nhiên AN TOÀN (không dùng Random vì đoán được)
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        _db.VerificationCodes.Add(new VerificationCode
        {
            UserId = user.UserId,
            Purpose = purpose,
            CodeHash = ComputeHash(user.UserId, purpose, code),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_options.LifetimeMinutes),
            RequestIp = requestIp
        });
        await _db.SaveChangesAsync(cancellationToken);

        if (_environment.IsDevelopment())
        {
            // CHỈ KHI PHÁT TRIỂN: in mã ra log để test với mã SV không có hộp thư thật.
            // Môi trường khác tuyệt đối không ghi mã (BR-25).
            _logger.LogWarning("[DEV] Mã {Purpose} của {Username}: {Code}", purpose, user.UserId, code);
        }

        return code;
    }

    public async Task VerifyAsync(User user, string purpose, string code, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetVietnamNow();

        // Mã mới nhất còn hiệu lực (chưa dùng, chưa hết hạn)
        var current = await _db.VerificationCodes
            .Where(c => c.UserId == user.UserId && c.Purpose == purpose && c.UsedAt == null && c.ExpiresAt > now)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (current is null)
        {
            throw new BusinessRuleException(
                "Mã xác thực đã hết hạn hoặc không còn hiệu lực. Vui lòng yêu cầu mã mới.", "BR-26");
        }

        // So sánh bằng FixedTimeEquals: thời gian so sánh không phụ thuộc mã đúng bao nhiêu ký tự
        var expected = Convert.FromHexString(current.CodeHash);
        var actual = Convert.FromHexString(ComputeHash(user.UserId, purpose, code.Trim()));

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            current.FailedAttempts++;
            var remaining = _options.MaxFailedAttempts - current.FailedAttempts;
            if (remaining <= 0)
            {
                current.UsedAt = now; // sai đủ số lần -> huỷ mã
            }

            await _db.SaveChangesAsync(cancellationToken);

            throw new BusinessRuleException(
                remaining > 0
                    ? $"Mã xác thực không đúng. Bạn còn {remaining} lần thử."
                    : "Mã xác thực không đúng và đã bị huỷ do nhập sai quá nhiều lần. Vui lòng yêu cầu mã mới.",
                "BR-26");
        }

        current.UsedAt = now; // dùng một lần
        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>HMAC-SHA256 -> 64 ký tự hex thường (khớp cột code_hash CHAR(64)).</summary>
    private string ComputeHash(string userId, string purpose, string code)
    {
        var message = Encoding.UTF8.GetBytes($"{userId}:{purpose}:{code}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(_hmacKey, message));
    }
}