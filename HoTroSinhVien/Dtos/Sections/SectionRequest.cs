using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Sections;

/// <summary>Tạo / sửa lớp học phần (Admin). Sửa = gửi lại TOÀN BỘ danh sách buổi học.</summary>
public class SectionRequest : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn học kỳ.")]
    public int SemesterId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn môn học.")]
    public int CourseId { get; set; }

    /// <summary>Tên lớp học phần như trên lịch của trường.</summary>
    [Required(ErrorMessage = "Vui lòng nhập tên lớp học phần.")]
    [StringLength(SectionRules.CodeMaxLength, MinimumLength = 2, ErrorMessage = "Tên lớp học phần dài từ 2 đến 150 ký tự.")]
    public string SectionCode { get; set; } = string.Empty;

    [StringLength(SectionRules.LecturerMaxLength, ErrorMessage = "Tên giảng viên tối đa 100 ký tự.")]
    public string? LecturerName { get; set; }

    [Range(1, SectionRules.MaxCapacity, ErrorMessage = "Sĩ số từ 1 đến 1000.")]
    public short? Capacity { get; set; }

    /// <summary>PLANNED (mặc định) | CANCELLED.</summary>
    [RegularExpression(SectionRules.Statuses.Pattern, ErrorMessage = "Trạng thái chỉ là PLANNED hoặc CANCELLED.")]
    public string? Status { get; set; }

    /// <summary>VD "AT21-CT9-DT8".</summary>
    [StringLength(SectionRules.CohortGroupMaxLength, ErrorMessage = "Nhóm khóa tối đa 50 ký tự.")]
    public string? CohortGroup { get; set; }

    [StringLength(SectionRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa 255 ký tự.")]
    public string? Note { get; set; }

    [Required(ErrorMessage = "Vui lòng thêm ít nhất 1 buổi học.")]
    [MinLength(1, ErrorMessage = "Vui lòng thêm ít nhất 1 buổi học.")]
    [MaxLength(SectionRules.MaxSessions, ErrorMessage = "Một lớp tối đa 20 buổi học.")]
    public List<SessionRequest> Sessions { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Kiểm tra từng buổi (DataAnnotations không tự đi vào phần tử của danh sách)
        for (var i = 0; i < Sessions.Count; i++)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(Sessions[i], new ValidationContext(Sessions[i]), results, validateAllProperties: true);
            foreach (var r in results)
            {
                yield return new ValidationResult($"Buổi {i + 1}: {r.ErrorMessage}", new[] { $"{nameof(Sessions)}[{i}]" });
            }
        }
    }
}

/// <summary>Một buổi học lặp lại hằng tuần.</summary>
public class SessionRequest : IValidatableObject
{
    /// <summary>2 = Thứ Hai ... 7 = Thứ Bảy, 8 = Chủ nhật.</summary>
    [Range(SectionRules.MinDay, SectionRules.MaxDay, ErrorMessage = "Thứ phải từ 2 (Thứ Hai) đến 8 (Chủ nhật).")]
    public byte DayOfWeek { get; set; }

    [Range(SectionRules.MinPeriod, SectionRules.MaxPeriod, ErrorMessage = "Tiết bắt đầu từ 1 đến 16.")]
    public byte StartPeriod { get; set; }

    [Range(SectionRules.MinPeriod, SectionRules.MaxPeriod, ErrorMessage = "Tiết kết thúc từ 1 đến 16.")]
    public byte EndPeriod { get; set; }

    [StringLength(SectionRules.RoomMaxLength, ErrorMessage = "Phòng học tối đa 50 ký tự.")]
    public string? Room { get; set; }

    /// <summary>THEORY (mặc định) | PRACTICE.</summary>
    [RegularExpression(SectionRules.SessionTypes.Pattern, ErrorMessage = "Loại buổi chỉ là THEORY hoặc PRACTICE.")]
    public string? SessionType { get; set; }

    [Range(1, SemesterRules.MaxWeeks, ErrorMessage = "Tuần bắt đầu từ 1 đến 30.")]
    public byte StartWeek { get; set; }

    [Range(1, SemesterRules.MaxWeeks, ErrorMessage = "Tuần kết thúc từ 1 đến 30.")]
    public byte EndWeek { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndPeriod < StartPeriod)
        {
            yield return new ValidationResult("Tiết kết thúc phải sau hoặc bằng tiết bắt đầu.", new[] { nameof(EndPeriod) });
        }

        if (EndWeek < StartWeek)
        {
            yield return new ValidationResult("Tuần kết thúc phải sau hoặc bằng tuần bắt đầu.", new[] { nameof(EndWeek) });
        }
    }
}
