using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Profile;

/// <summary>
/// B2 - Cập nhật hồ sơ (PUT /api/profile). Gửi ĐỦ các trường: trường để null/trống nghĩa là xoá giá trị đó.
/// KHÔNG có mã SV, email, họ tên, vai trò: những thông tin này sinh viên không tự đổi (BR-01, BR-06).
/// </summary>
public class UpdateProfileRequest : IValidatableObject
{
    [RegularExpression(Genders.Pattern, ErrorMessage = "Giới tính chỉ nhận MALE, FEMALE hoặc OTHER.")]
    public string? Gender { get; set; }

    /// <summary>Định dạng yyyy-MM-dd, VD 2005-09-02.</summary>
    public DateOnly? DateOfBirth { get; set; }

    [RegularExpression(ProfileRules.PhonePattern, ErrorMessage = "Số điện thoại gồm 10 chữ số và bắt đầu bằng 0.")]
    public string? Phone { get; set; }

    /// <summary>Lớp hành chính, VD CT8D (chỉ sinh viên).</summary>
    [RegularExpression(ProfileRules.ClassNamePattern, ErrorMessage = "Lớp hành chính có dạng như CT8D, AT19A.")]
    public string? ClassName { get; set; }

    /// <summary>Khóa, VD CT8 (chỉ sinh viên).</summary>
    [RegularExpression(ProfileRules.CohortPattern, ErrorMessage = "Khóa có dạng như CT8, AT19.")]
    public string? Cohort { get; set; }

    /// <summary>Ngành học (chỉ sinh viên).</summary>
    [StringLength(100, ErrorMessage = "Tên ngành tối đa 100 ký tự.")]
    public string? Major { get; set; }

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

        // Lớp CT8D phải thuộc khóa CT8 (so sánh không phân biệt hoa thường)
        if (!string.IsNullOrWhiteSpace(ClassName) && !string.IsNullOrWhiteSpace(Cohort)
            && !ClassName.Trim().StartsWith(Cohort.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                $"Lớp {ClassName.Trim().ToUpperInvariant()} không thuộc khóa {Cohort.Trim().ToUpperInvariant()}.",
                new[] { nameof(ClassName) });
        }
    }
}