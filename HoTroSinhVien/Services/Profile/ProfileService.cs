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

        var isStudent = user.Role == UserRoles.Student;
        var className = Normalize(request.ClassName)?.ToUpperInvariant();
        var cohort = Normalize(request.Cohort)?.ToUpperInvariant();
        var major = Normalize(request.Major);

        if (!isStudent && (className is not null || cohort is not null || major is not null))
        {
            throw new BusinessRuleException("Lớp hành chính, khóa và ngành chỉ dành cho tài khoản sinh viên.");
        }

        // Thông tin chung (users)
        user.Gender = Normalize(request.Gender)?.ToUpperInvariant();
        user.DateOfBirth = request.DateOfBirth;
        user.Phone = Normalize(request.Phone);
        user.UpdatedAt = _timeProvider.GetVietnamNow();

        // Thông tin học tập (student_profiles)
        if (isStudent)
        {
            // Tài khoản tạo trước khi có hồ sơ -> tạo bổ sung
            user.StudentProfile ??= new StudentProfile { UserId = user.UserId };
            user.StudentProfile.ClassName = className;
            user.StudentProfile.Cohort = cohort;
            user.StudentProfile.Major = major;
        }

        // Một SaveChanges = một transaction cho cả users và student_profiles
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