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

        var className = Normalize(request.ClassName)?.ToUpperInvariant();

        if (user.Role != UserRoles.Student && className is not null)
        {
            throw new BusinessRuleException("Lớp hành chính chỉ dành cho tài khoản sinh viên.");
        }

        if (user.Role == UserRoles.Student)
        {
            var codeInfo = StudentAccountRules.TryParse(user.UserId);

            // Đổi lớp khi chia chuyên ngành vẫn phải cùng khóa: CT8B -> CT8D được, CT8B -> CT9A thì không.
            if (className is not null && codeInfo is not null && !StartsWithCohort(className, codeInfo.Cohort))
            {
                throw new BusinessRuleException(
                    $"Lớp hành chính phải thuộc khóa {codeInfo.Cohort} của bạn, VD {codeInfo.Cohort}A.");
            }

            user.StudentProfile ??= new StudentProfile
            {
                UserId = user.UserId,
                Major = codeInfo?.MajorName,
                Cohort = codeInfo?.Cohort
            };

            // Để trống -> quay về lớp suy ra từ mã SV
            user.StudentProfile.ClassName = className ?? codeInfo?.ClassName;
        }

        // Ngành và khóa giữ nguyên theo mã SV
        user.Gender = Normalize(request.Gender)?.ToUpperInvariant();
        user.DateOfBirth = request.DateOfBirth;
        user.Phone = Normalize(request.Phone);
        user.UpdatedAt = _timeProvider.GetVietnamNow();

        await _db.SaveChangesAsync(cancellationToken);

        // Không ghi giá trị số điện thoại / ngày sinh vào log (dữ liệu cá nhân)
        _logger.LogInformation("{UserId} cập nhật hồ sơ", user.UserId);
        return ToResponse(user);
    }

    /// <summary>
    /// "CT8D", "CT8-ATTT" bắt đầu bằng khóa "CT8"; nhưng "CT80A" thì không (sau khóa không được là chữ số).
    /// </summary>
    private static bool StartsWithCohort(string className, string cohort) =>
        className.StartsWith(cohort, StringComparison.OrdinalIgnoreCase)
        && (className.Length == cohort.Length || !char.IsDigit(className[cohort.Length]));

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
        user.StudentProfile is { } p && user.Role == UserRoles.Student
            ? new StudentInfoResponse(p.ClassName, StudentAccountRules.TryParse(user.UserId)?.ClassName, p.Cohort, p.Major)
            : null,
        user.UpdatedAt);
}