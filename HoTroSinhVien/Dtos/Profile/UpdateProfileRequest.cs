using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Profile;

/// <summary>
/// B2 - Cập nhật hồ sơ (PUT /api/profile). Gửi ĐỦ các trường: trường để null/trống nghĩa là xoá giá trị đó.
/// KHÔNG có mã SV, email, họ tên, vai trò (BR-01, BR-06), cũng KHÔNG có ngành/khóa/lớp:
/// ba thông tin này suy ra từ mã sinh viên nên không cho sửa tay.
/// </summary>
public class UpdateProfileRequest : IValidatableObject
{
    [RegularExpression(Genders.Pattern, ErrorMessage = "Giới tính chỉ nhận MALE, FEMALE hoặc OTHER.")]
    public string? Gender { get; set; }

    /// <summary>Định dạng yyyy-MM-dd, VD 2005-09-02.</summary>
    public DateOnly? DateOfBirth { get; set; }

    [RegularExpression(ProfileRules.PhonePattern, ErrorMessage = "Số điện thoại gồm 10 chữ số và bắt đầu bằng 0.")]
    public string? Phone { get; set; }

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