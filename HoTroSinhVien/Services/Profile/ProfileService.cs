using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Dtos.Profile;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Services.Profile;

public class ProfileService : IProfileService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProfileService> _logger;

    public ProfileService(AppDbContext db, TimeProvider timeProvider, ILogger<ProfileService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ProfileResponse> GetAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Tài khoản không còn tồn tại.");

        return ToResponse(user);
    }

    public async Task<ProfileResponse> UpdateAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Tài khoản không còn tồn tại.");

        // Chỉ 3 thông tin tự khai; ngành/khóa/lớp đã suy ra từ mã SV lúc đăng ký
        user.Gender = Normalize(request.Gender)?.ToUpperInvariant();
        user.DateOfBirth = request.DateOfBirth;
        user.Phone = Normalize(request.Phone);
        user.UpdatedAt = _timeProvider.GetVietnamNow();

        await _db.SaveChangesAsync(cancellationToken);

        // Không ghi giá trị số điện thoại / ngày sinh vào log (dữ liệu cá nhân)
        _logger.LogInformation("{UserId} cập nhật hồ sơ", user.UserId);
        return ToResponse(user);
    }

    /// <summary>Chuỗi rỗng / toàn khoảng trắng -> null (xoá giá trị); còn lại bỏ khoảng trắng 2 đầu.</summary>
    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ProfileResponse ToResponse(User user) => new(
        user.UserId,
        user.FullName,
        user.Email,
        user.Role,
        user.Gender,
        user.DateOfBirth,
        user.Phone,
        user.StudentProfile is { } p ? new StudentInfoResponse(p.ClassName, p.Cohort, p.Major) : null,
        user.UpdatedAt);
}