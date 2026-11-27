using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Courses;

/// <summary>GET /api/courses?search=mat%20ma&amp;countsTowardGpa=true&amp;page=1&amp;pageSize=20</summary>
public class CourseListQuery
{
    /// <summary>Tìm theo mã hoặc tên học phần.</summary>
    [StringLength(100, ErrorMessage = "Từ khoá tìm kiếm tối đa 100 ký tự.")]
    public string? Search { get; set; }

    /// <summary>true: chỉ môn chưa có mã; false: chỉ môn đã có mã; bỏ trống: tất cả.</summary>
    public bool? MissingCode { get; set; }

    /// <summary>true: chỉ môn tính GPA; false: chỉ môn không tính; bỏ trống: tất cả.</summary>
    public bool? CountsTowardGpa { get; set; }

    [Range(1, 100000, ErrorMessage = "page phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "pageSize từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}