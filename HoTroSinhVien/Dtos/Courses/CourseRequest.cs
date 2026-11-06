using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Courses;

/// <summary>Tạo / sửa môn học (Admin).</summary>
public class CourseRequest
{
    /// <summary>Mã học phần, VD ATCBMM1. Gõ chữ thường cũng được, máy chủ tự viết hoa.</summary>
    [Required(ErrorMessage = "Vui lòng nhập mã học phần.")]
    [RegularExpression(CourseRules.CodePattern, ErrorMessage = CourseRules.CodeMessage)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên học phần.")]
    [StringLength(CourseRules.NameMaxLength, MinimumLength = 2, ErrorMessage = "Tên học phần dài từ 2 đến 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Số tín chỉ; để trống (null) nếu chưa rõ.</summary>
    [Range(CourseRules.MinCredits, CourseRules.MaxCredits, ErrorMessage = "Số tín chỉ từ 1 đến 15.")]
    public int? Credits { get; set; }

    /// <summary>Có tính vào GPA không. Không gửi = có.</summary>
    public bool CountsTowardGpa { get; set; } = true;
}