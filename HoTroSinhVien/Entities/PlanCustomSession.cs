namespace HoTroSinhVien.Entities;

/// <summary>Một buổi lặp lại hằng tuần của môn cá nhân (bảng plan_custom_sessions) - D4b.</summary>
public class PlanCustomSession
{
    public int CustomSessionId { get; set; }

    public int CustomCourseId { get; set; }

    /// <summary>2 = Thứ Hai ... 7 = Thứ Bảy, 8 = Chủ nhật.</summary>
    public byte DayOfWeek { get; set; }

    public byte StartPeriod { get; set; }

    public byte EndPeriod { get; set; }

    /// <summary>Địa điểm (phòng, trung tâm...).</summary>
    public string? Room { get; set; }

    public byte StartWeek { get; set; }

    public byte EndWeek { get; set; }

    public PlanCustomCourse CustomCourse { get; set; } = null!;
}
