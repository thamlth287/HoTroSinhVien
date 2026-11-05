namespace HoTroSinhVien.Dtos.Presence;

/// <summary>Server báo cho trình duyệt bao lâu nữa gửi heartbeat tiếp.</summary>
public record HeartbeatResponse(int NextHeartbeatSeconds);