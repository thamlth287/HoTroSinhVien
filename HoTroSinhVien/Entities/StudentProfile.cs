namespace HoTroSinhVien.Entities;

/// <summary>Thông tin riêng của sinh viên (bảng student_profiles), quan hệ 1-1 với User.</summary>
public class StudentProfile
{
    /// <summary>Mã sinh viên, VD CT080101.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Lớp hành chính, VD: CT8D.</summary>
    public string? ClassName { get; set; }

    public string? Major { get; set; }

    public string? Faculty { get; set; }

    /// <summary>Khóa, VD: CT8 (dùng để lọc lớp học phần và thông báo).</summary>
    public string? Cohort { get; set; }

    public short? EnrollmentYear { get; set; }

    /// <summary>Chương trình đào tạo SV đã chọn (trang Tiến độ chương trình); null = chưa chọn.</summary>
    public int? ProgramId { get; set; }

    public TrainingProgram? Program { get; set; }

    // Navigation property
    public User User { get; set; } = null!;
}
