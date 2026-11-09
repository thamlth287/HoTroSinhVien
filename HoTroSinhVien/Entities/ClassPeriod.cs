namespace HoTroSinhVien.Entities;

/// <summary>Khung giờ của một tiết học (bảng class_periods) - D3. Nạp sẵn 16 tiết trong migration.</summary>
public class ClassPeriod
{
    /// <summary>Tiết 1..16.</summary>
    public byte PeriodNo { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
