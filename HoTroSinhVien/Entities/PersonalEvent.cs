namespace HoTroSinhVien.Entities;

/// <summary>
/// Lịch cá nhân của sinh viên trong một học kỳ, hiện cùng Lịch học (bảng personal_events) - D5.1.
/// VD học tiếng Anh ở trung tâm, câu lạc bộ, làm thêm. TÁCH RIÊNG với "môn cá nhân" của phương án (D4b).
/// </summary>
public class PersonalEvent
{
    public int EventId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>Không trùng trong cùng học kỳ của một sinh viên.</summary>
    public string Name { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public User Student { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public List<PersonalEventSession> Sessions { get; set; } = new();
}
