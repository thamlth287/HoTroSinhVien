using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Gpa;

/// <summary>
/// Thêm / sửa một môn trong bảng điểm (POST, PUT /api/student-courses).
/// Giữ đúng tên trường như bản GPA-Nhaphockma. KHÔNG có studentId: mã SV lấy từ token.
/// </summary>
public class SaveStudentCourseRequest : IValidatableObject
{
    /// <summary>Môn trong danh mục. Bỏ trống thì máy chủ tìm theo CourseName.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Mã môn không hợp lệ.")]
    public int? CourseId { get; set; }

    [StringLength(CourseRules.NameMaxLength, ErrorMessage = "Tên môn không quá 200 ký tự.")]
    public string? CourseName { get; set; }

    /// <summary>Bắt buộc với môn không có trong danh mục.</summary>
    [Range(CourseRules.MinCredits, CourseRules.MaxCredits, ErrorMessage = "Số tín chỉ phải từ 1 đến 15.")]
    public byte? Credits { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn học kỳ.")]
    public int SemesterId { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm TP1 phải từ 0 đến 10.")]
    public decimal? TP1 { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm TP2 phải từ 0 đến 10.")]
    public decimal? TP2 { get; set; }

    [Range(0d, 10d, ErrorMessage = "Điểm thi phải từ 0 đến 10.")]
    public decimal? FinalExam { get; set; }

    /// <summary>N100, N25... (thay cho điểm thi).</summary>
    [RegularExpression(@"^\s*[Nn][0-9]{1,5}\s*$", ErrorMessage = GradeRules.SpecialGradeMessage)]
    public string? SpecialGradeCode { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CourseId is null && string.IsNullOrWhiteSpace(CourseName))
        {
            yield return new ValidationResult("Phải chọn môn hoặc nhập tên môn.", new[] { nameof(CourseName) });
        }

        if (!string.IsNullOrWhiteSpace(SpecialGradeCode) && FinalExam is not null)
        {
            yield return new ValidationResult("Không nhập đồng thời điểm thi và mã N.", new[] { nameof(SpecialGradeCode) });
        }
    }
}

/// <summary>Kết quả thêm / sửa.</summary>
public record StudentCourseSavedResponse(string Message, long StudentCourseId);

/// <summary>Một môn trong danh mục để sinh viên chọn (GET /api/student-courses/courses).</summary>
public record CourseOptionItem(int CourseId, string CourseCode, string CourseName, int? Credits, bool IsPersonal);
