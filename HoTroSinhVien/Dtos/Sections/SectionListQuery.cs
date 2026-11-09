using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Sections;

/// <summary>GET /api/sections?semesterId=2&amp;search=mat%20ma&amp;cohortGroup=CT8&amp;page=1&amp;pageSize=20</summary>
public class SectionListQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "semesterId không hợp lệ.")]
    public int? SemesterId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "courseId không hợp lệ.")]
    public int? CourseId { get; set; }

    /// <summary>D4.3 - Chỉ lớp của các môn này (VD các môn được đăng ký lấy từ QLĐT): ?courseIds=1&amp;courseIds=5.</summary>
    [MaxLength(30, ErrorMessage = "Tối đa 30 môn trong một lần lọc.")]
    public List<int>? CourseIds { get; set; }

    /// <summary>Tìm theo mã HP, tên môn, tên lớp học phần hoặc giảng viên.</summary>
    [StringLength(100, ErrorMessage = "Từ khoá tìm kiếm tối đa 100 ký tự.")]
    public string? Search { get; set; }

    /// <summary>Lọc theo khóa: "CT8" khớp nhóm "CT8-DT7".</summary>
    [StringLength(20, ErrorMessage = "Khóa tối đa 20 ký tự.")]
    public string? CohortGroup { get; set; }

    [Range(1, 100000, ErrorMessage = "page phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}
