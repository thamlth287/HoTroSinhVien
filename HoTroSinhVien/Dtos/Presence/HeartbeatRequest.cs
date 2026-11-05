using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Presence;

/// <summary>
/// Tín hiệu "tôi vẫn đang mở trang" (POST /api/presence/heartbeat).
/// VisitorId: mã ngẫu nhiên do trình duyệt tự sinh một lần (crypto.randomUUID()) và lưu trong localStorage.
/// Không chứa thông tin cá nhân nào.
/// </summary>
public class HeartbeatRequest : IValidatableObject
{
    [Required(ErrorMessage = "Thiếu visitorId.")]
    public Guid? VisitorId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (VisitorId == Guid.Empty)
        {
            yield return new ValidationResult("visitorId không hợp lệ.", new[] { nameof(VisitorId) });
        }
    }
}