namespace HoTroSinhVien.Entities;

/// <summary>Một buổi học lặp lại hằng tuần của lớp học phần (bảng section_sessions) - D3.</summary>
public class SectionSession
{
    public int SessionId { get; set; }

    public int SectionId { get; set; }

    /// <summary>THEORY | PRACTICE.</summary>
    public string SessionType { get; set; } = "THEORY";

    /// <summary>2 = Thứ Hai ... 7 = Thứ Bảy, 8 = Chủ nhật.</summary>
    public byte DayOfWeek { get; set; }

    public byte StartPeriod { get; set; }

    public byte EndPeriod { get; set; }

    public string? Room { get; set; }

    /// <summary>Tuần bắt đầu/kết thúc tính từ đầu học kỳ (tuần 1 = tuần bắt đầu học kỳ).</summary>
    public byte StartWeek { get; set; }

    public byte EndWeek { get; set; }

    public CourseSection Section { get; set; } = null!;
}
