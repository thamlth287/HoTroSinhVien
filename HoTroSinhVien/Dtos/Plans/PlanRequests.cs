using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Plans;

/// <summary>POST /api/plans - tạo phương án mới (trống).</summary>
public class CreatePlanRequest
{
    [Required(ErrorMessage = "Chọn học kỳ.")]
    [Range(1, int.MaxValue, ErrorMessage = "Học kỳ không hợp lệ.")]
    public int? SemesterId { get; set; }

    [Required(ErrorMessage = "Nhập tên phương án.")]
    [StringLength(PlanRules.NameMaxLength, ErrorMessage = "Tên phương án tối đa {1} ký tự.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(PlanRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    public string? Note { get; set; }
}

/// <summary>PUT /api/plans/{id} - đổi tên, ghi chú.</summary>
public class UpdatePlanRequest
{
    [Required(ErrorMessage = "Nhập tên phương án.")]
    [StringLength(PlanRules.NameMaxLength, ErrorMessage = "Tên phương án tối đa {1} ký tự.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(PlanRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    public string? Note { get; set; }
}

/// <summary>POST /api/plans/draft - lấy (chưa có thì tạo) bản nháp của học kỳ.</summary>
public class DraftRequest
{
    [Required(ErrorMessage = "Chọn học kỳ.")]
    [Range(1, int.MaxValue, ErrorMessage = "Học kỳ không hợp lệ.")]
    public int? SemesterId { get; set; }
}

/// <summary>POST /api/plans/{id}/save - lưu bản nháp thành phương án, đặt tên ở bước này.</summary>
public class SaveDraftRequest
{
    [Required(ErrorMessage = "Nhập tên phương án.")]
    [StringLength(PlanRules.NameMaxLength, ErrorMessage = "Tên phương án tối đa {1} ký tự.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(PlanRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    public string? Note { get; set; }
}

/// <summary>POST /api/plans/{id}/copy - sao chép phương án sang phương án mới cùng học kỳ.</summary>
public class CopyPlanRequest
{
    [Required(ErrorMessage = "Nhập tên phương án mới.")]
    [StringLength(PlanRules.NameMaxLength, ErrorMessage = "Tên phương án tối đa {1} ký tự.")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>POST /api/plans/{id}/sections - thêm lớp học phần vào phương án.</summary>
public class AddPlanSectionRequest
{
    [Required(ErrorMessage = "Chọn lớp học phần.")]
    [Range(1, int.MaxValue, ErrorMessage = "Lớp học phần không hợp lệ.")]
    public int? SectionId { get; set; }

    /// <summary>true: nếu phương án đã có lớp khác của cùng môn thì đổi sang lớp này.</summary>
    public bool ReplaceSameCourse { get; set; }
}

/// <summary>POST /api/plans/{id}/custom-courses, PUT …/custom-courses/{customId} - môn cá nhân.</summary>
public class CustomCourseRequest : IValidatableObject
{
    [Required(ErrorMessage = "Nhập tên môn.")]
    [StringLength(PlanRules.CustomNameMaxLength, ErrorMessage = "Tên môn tối đa {1} ký tự.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(PlanRules.NoteMaxLength, ErrorMessage = "Ghi chú tối đa {1} ký tự.")]
    public string? Note { get; set; }

    [Required(ErrorMessage = "Thêm ít nhất 1 buổi.")]
    [MinLength(1, ErrorMessage = "Thêm ít nhất 1 buổi.")]
    [MaxLength(PlanRules.MaxCustomSessions, ErrorMessage = "Một môn cá nhân tối đa 10 buổi.")]
    public List<HoTroSinhVien.Dtos.Sections.SessionRequest> Sessions { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // DataAnnotations không tự kiểm tra từng phần tử của danh sách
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
