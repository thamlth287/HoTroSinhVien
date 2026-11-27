namespace HoTroSinhVien.Entities;

/// <summary>Môn học / học phần (bảng courses).</summary>
public class Course
{
    public int CourseId { get; set; }

    /// <summary>Mã học phần của trường, CHỮ IN HOA, duy nhất.
    /// null = chưa biết mã (VD môn tự chọn trong kế hoạch giảng dạy chưa ghi mã);
    /// mã được điền sau khi nhập file môn học / lịch toàn khóa có môn cùng tên.</summary>
    public string? Code { get; set; }

    /// <summary>Tên học phần.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Số tín chỉ.</summary>
    public byte? Credits { get; set; }

    /// <summary>Có tính vào GPA không (Giáo dục thể chất, Quốc phòng thường là không).</summary>
    public bool CountsTowardGpa { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
