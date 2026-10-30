namespace HoTroSinhVien.Data;

/// <summary>
/// Các biểu thức SQL dùng làm giá trị mặc định cho cột (DEFAULT constraint).
/// </summary>
public static class SqlDefaults
{
    /// <summary>
    /// Thời điểm hiện tại theo giờ Việt Nam (UTC+7), làm tròn đến giây - giống thiết kế v3.
    /// 'SE Asia Standard Time' là tên múi giờ UTC+7 trong SQL Server.
    /// </summary>
    public const string VietnamNow =
        "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')";
}