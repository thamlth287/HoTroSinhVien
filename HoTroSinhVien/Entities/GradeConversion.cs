namespace HoTroSinhVien.Entities;

/// <summary>Bảng quy đổi điểm số (hệ 10) sang điểm chữ và hệ 4 (bảng grade_conversions).</summary>
public class GradeConversion
{
    /// <summary>A+, A, B+, …, F.</summary>
    public string LetterGrade { get; set; } = string.Empty;

    public decimal MinScore { get; set; }

    public decimal MaxScore { get; set; }

    /// <summary>Điểm hệ 4.</summary>
    public decimal GradePoint { get; set; }

    public bool IsPassed { get; set; }
}
