namespace HoTroSinhVien.Dtos;

/// <summary>
/// Dữ liệu trả về của endpoint kiểm tra trạng thái API.
/// </summary>
/// <param name="Status">Trạng thái API, "OK" nghĩa là đang hoạt động.</param>
/// <param name="Environment">Môi trường đang chạy: Development hoặc Production.</param>
/// <param name="ServerTime">Thời gian hiện tại trên server (kèm múi giờ).</param>
public record HealthResponse(string Status, string Environment, DateTimeOffset ServerTime);