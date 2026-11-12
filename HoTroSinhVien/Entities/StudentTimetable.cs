namespace HoTroSinhVien.Entities;

/// <summary>Thời khoá biểu thật của sinh viên trong một học kỳ (bảng student_timetables).</summary>
public class StudentTimetable
{
    public int TimetableId { get; set; }

    /// <summary>Mã sinh viên = users.user_id (từ token).</summary>
    public string StudentId { get; set; } = string.Empty;

    public int SemesterId { get; set; }

    /// <summary>Lần lấy từ QLĐT gần nhất.</summary>
    public DateTime SyncedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public User Student { get; set; } = null!;

    public Semester Semester { get; set; } = null!;

    public List<StudentTimetableSection> Sections { get; set; } = new();
}
