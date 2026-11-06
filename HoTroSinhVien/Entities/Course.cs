namespace HoTroSinhVien.Entities;

/// <summary>
/// Môn học / học phần (bảng courses) - D2. Danh mục dùng chung do Admin quản lý.
/// Lớp học phần (D3) và điểm (Module E) tham chiếu bảng này.
/// </summary>
public class Course
{
    public int CourseId { get; set; }

    /// <summary>Mã học phần của trường, CHỮ IN HOA, duy nhất.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Tên học phần.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Số tín chỉ. NULL = chưa rõ (VD môn lấy từ TKB cá nhân, file không ghi số tín chỉ).</summary>
    public byte? Credits { get; set; }

    /// <summary>Có tính vào GPA không (Giáo dục thể chất, Quốc phòng thường là không). Module E dùng cột này.</summary>
    public bool CountsTowardGpa { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}