using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>Khoảng ngày thống kê (giờ Việt Nam), VD ?from=2026-11-01&amp;to=2026-11-07.</summary>
public class StatsRangeQuery : IValidatableObject
{
    public const int MaxDays = 90;

    public DateOnly? From { get; set; }

    public DateOnly? To { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is { } from && To is { } to)
        {
            if (from > to)
            {
                yield return new ValidationResult("Ngày bắt đầu (from) phải trước hoặc bằng ngày kết thúc (to).",
                    new[] { nameof(From), nameof(To) });
            }
            else if (to.DayNumber - from.DayNumber + 1 > MaxDays)
            {
                yield return new ValidationResult($"Chỉ thống kê tối đa {MaxDays} ngày một lần.",
                    new[] { nameof(From), nameof(To) });
            }
        }
    }
}
