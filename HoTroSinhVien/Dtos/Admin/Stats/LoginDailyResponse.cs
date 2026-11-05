namespace HoTroSinhVien.Dtos.Admin.Stats;

/// <summary>H4 - Đăng nhập theo ngày + lý do thất bại.</summary>
public record LoginDailyResponse(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<LoginDailyItem> Days,
    IReadOnlyList<FailureReasonItem> FailureReasons);

/// <summary>Ngày không có đăng nhập nào vẫn có mặt với số 0 (để vẽ biểu đồ liền mạch).</summary>
public record LoginDailyItem(DateOnly Date, int Success, int Failed, int DistinctUsers);

public record FailureReasonItem(string Reason, int Count);