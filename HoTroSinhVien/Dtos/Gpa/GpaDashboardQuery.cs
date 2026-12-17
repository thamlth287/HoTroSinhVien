using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Gpa;

/// <summary>GET /api/gpa/dashboard?academicYear=2025-2026&amp;termNo=1 (cả hai đều không bắt buộc).</summary>
public class GpaDashboardQuery
{
    internal bool OfficialOnly { get; init; }

    [RegularExpression(@"^\d{4}-\d{4}$", ErrorMessage = "Năm học có dạng 2025-2026.")]
    public string? AcademicYear { get; set; }

    [Range(1, 3, ErrorMessage = "Học kỳ phải từ 1 đến 3.")]
    public byte? TermNo { get; set; }
}
