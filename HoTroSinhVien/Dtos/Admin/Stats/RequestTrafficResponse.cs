namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H7 - Lưu lượng request theo ngày và theo giờ trong ngày (tìm giờ cao điểm).</summary>
public record RequestTrafficResponse(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<RequestDailyItem> Days,
    IReadOnlyList<RequestHourItem> Hours);

public record RequestDailyItem(DateOnly Date, int Total, int ServerErrors, double AvgDurationMs, int DistinctUsers);

/// <param name="Hour">0..23 (giờ Việt Nam). Cộng dồn mọi ngày trong khoảng.</param>
public record RequestHourItem(int Hour, int Total);