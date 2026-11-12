namespace HoTroSinhVien.Dtos;

/// <summary>Dữ liệu trả về của endpoint kiểm tra trạng thái API.</summary>
public record HealthResponse(string Status, string Environment, DateTimeOffset ServerTime);