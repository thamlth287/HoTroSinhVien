namespace HoTroSinhVien.Entities;

/// <summary>Một lớp học phần trong thời khoá biểu của sinh viên (bảng student_timetable_sections) - D5.</summary>
public class StudentTimetableSection
{
    public int TimetableId { get; set; }

    public int SectionId { get; set; }

    public StudentTimetable Timetable { get; set; } = null!;

    public CourseSection Section { get; set; } = null!;
}
