using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Semesters;

/// <summary>Tạo / sửa học kỳ (Admin).</summary>
public class SemesterRequest : IValidatableObject
{
    /// <summary>VD "2025_2026_1" = kỳ 1 năm học 2025-2026.</summary>
    [Required(ErrorMessage = "Vui lòng nhập tên học kỳ.")]
    [RegularExpression(SemesterRules.NamePattern, ErrorMessage = SemesterRules.NameMessage)]
    public string Name { get; set; } = string.Empty;

    /// <summary>yyyy-MM-dd, phải là thứ Hai.</summary>
    [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu.")]
    public DateOnly? StartDate { get; set; }

    /// <summary>yyyy-MM-dd, phải là Chủ nhật.</summary>
    [Required(ErrorMessage = "Vui lòng chọn ngày kết thúc.")]
    public DateOnly? EndDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Năm học phải là 2 năm liên tiếp: 2025_2026 đúng, 2025_2027 sai
        var nameMatch = System.Text.RegularExpressions.Regex.Match(Name ?? string.Empty, SemesterRules.NamePattern);
        int? firstYear = null;
        if (nameMatch.Success)
        {
            firstYear = int.Parse(nameMatch.Groups[1].Value);
            if (int.Parse(nameMatch.Groups[2].Value) != firstYear + 1)
            {
                yield return new ValidationResult(
                    $"Năm học phải là 2 năm liên tiếp, VD {firstYear}_{firstYear + 1}_1.", new[] { nameof(Name) });
                firstYear = null;
            }
        }

        if (StartDate is not { } start || EndDate is not { } end)
        {
            yield break; // [Required] đã báo lỗi
        }

        // Ngày bắt đầu phải nằm trong năm học ghi ở tên: 2025_2026_x bắt đầu trong năm 2025 hoặc 2026
        if (firstYear is { } y && start.Year != y && start.Year != y + 1)
        {
            yield return new ValidationResult(
                $"Học kỳ năm học {y}-{y + 1} phải bắt đầu trong năm {y} hoặc {y + 1}.", new[] { nameof(StartDate) });
        }

        if (start.DayOfWeek != DayOfWeek.Monday)
        {
            yield return new ValidationResult(
                $"Ngày bắt đầu phải là thứ Hai để đánh số tuần học ({start:dd/MM/yyyy} là {VietnameseDay(start)}).",
                new[] { nameof(StartDate) });
        }

        if (end.DayOfWeek != DayOfWeek.Sunday)
        {
            yield return new ValidationResult(
                $"Ngày kết thúc phải là Chủ nhật ({end:dd/MM/yyyy} là {VietnameseDay(end)}).",
                new[] { nameof(EndDate) });
        }

        if (end <= start)
        {
            yield return new ValidationResult("Ngày kết thúc phải sau ngày bắt đầu.", new[] { nameof(EndDate) });
        }
        else if (SemesterRules.WeeksBetween(start, end) > SemesterRules.MaxWeeks)
        {
            yield return new ValidationResult(
                $"Học kỳ dài tối đa {SemesterRules.MaxWeeks} tuần.", new[] { nameof(EndDate) });
        }
    }

    private static string VietnameseDay(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Monday => "thứ Hai",
        DayOfWeek.Tuesday => "thứ Ba",
        DayOfWeek.Wednesday => "thứ Tư",
        DayOfWeek.Thursday => "thứ Năm",
        DayOfWeek.Friday => "thứ Sáu",
        DayOfWeek.Saturday => "thứ Bảy",
        _ => "Chủ nhật"
    };
}