namespace HoTroSinhVien.Entities;

/// <summary>Một buổi lặp lại hằng tuần của lịch cá nhân (bảng personal_event_sessions) - D5.1.</summary>
public class PersonalEventSession
{
    public int SessionId { get; set; }

    public int EventId { get; set; }

    /// <summary>2 = Thứ Hai ... 7 = Thứ Bảy, 8 = Chủ nhật.</summary>
    public byte DayOfWeek { get; set; }

    public byte StartPeriod { get; set; }

    public byte EndPeriod { get; set; }

    /// <summary>Địa điểm (trung tâm, CLB...).</summary>
    public string? Room { get; set; }

    public byte StartWeek { get; set; }

    public byte EndWeek { get; set; }

    public PersonalEvent Event { get; set; } = null!;
}
