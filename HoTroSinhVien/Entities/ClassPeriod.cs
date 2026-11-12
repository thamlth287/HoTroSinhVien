namespace HoTroSinhVien.Entities;

/// <summary>Khung giờ của một tiết học (bảng class_periods).</summary>
public class ClassPeriod
{
    /// <summary>Tiết 1..16.</summary>
    public byte PeriodNo { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
