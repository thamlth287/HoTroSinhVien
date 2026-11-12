namespace HoTroSinhVien.Entities;

/// <summary>Góp ý, báo lỗi do sinh viên gửi và câu trả lời của quản trị viên (bảng feedbacks).</summary>
public class Feedback
{
    public int FeedbackId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    /// <summary>BUG | SUGGESTION | OTHER.</summary>
    public string Category { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    /// <summary>NEW | IN_PROGRESS | RESOLVED | REJECTED.</summary>
    public string Status { get; set; } = string.Empty;

    public string? AdminReply { get; set; }

    /// <summary>Quản trị viên xử lý gần nhất.</summary>
    public string? HandledBy { get; set; }

    public DateTime? HandledAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public User Student { get; set; } = null!;

    public User? Handler { get; set; }
}
