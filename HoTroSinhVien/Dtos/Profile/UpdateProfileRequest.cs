using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Profile;

/// <summary>
/// B2 - Cập nhật hồ sơ (PUT /api/profile). Gửi ĐỦ các trường: trường để null/trống nghĩa là xoá giá trị đó.
/// KHÔNG có mã SV, email, họ tên, vai trò (BR-01, BR-06), ngành và khóa (suy ra từ mã SV).
/// Lớp hành chính được sửa vì khi chia chuyên ngành, sinh viên chuyển sang lớp mới.
/// </summary>
public class UpdateProfileRequest : IValidatableObject
{
    [RegularExpression(Genders.Pattern, ErrorMessage = "Giới tính chỉ nhận MALE, FEMALE hoặc OTHER.")]
    public string? Gender { get; set; }

    /// <summary>Định dạng yyyy-MM-dd, VD 2005-09-02.</summary>
    public DateOnly? DateOfBirth { get; set; }

    [RegularExpression(ProfileRules.PhonePattern, ErrorMessage = "Số điện thoại gồm 10 chữ số và bắt đầu bằng 0.")]
    public string? Phone { get; set; }

    /// <summary>
    /// Lớp hành chính (chỉ sinh viên), VD CT8D. Để trống -> quay về lớp suy ra từ mã SV.
    /// </summary>
    [RegularExpression(ProfileRules.ClassNamePattern,
        ErrorMessage = "Lớp hành chính gồm 3-20 ký tự chữ, số hoặc dấu gạch ngang, VD CT8D.")]
    public string? ClassName { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateOfBirth is { } dob)
        {
            // Lấy "hôm nay" theo giờ Việt Nam từ TimeProvider đã đăng ký (test được bằng đồng hồ giả)
            var timeProvider = validationContext.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;
            var today = DateOnly.FromDateTime(timeProvider.GetVietnamNow());

            if (dob >= today)
            {
                yield return new ValidationResult("Ngày sinh phải trước ngày hôm nay.", new[] { nameof(DateOfBirth) });
            }
            else if (dob > today.AddYears(-ProfileRules.MinAge))
            {
                yield return new ValidationResult($"Bạn phải từ {ProfileRules.MinAge} tuổi trở lên.", new[] { nameof(DateOfBirth) });
            }
            else if (dob.Year < 1900)
            {
                yield return new ValidationResult("Ngày sinh không hợp lệ.", new[] { nameof(DateOfBirth) });
            }
        }
    }
}