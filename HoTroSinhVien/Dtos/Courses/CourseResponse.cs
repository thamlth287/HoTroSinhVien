namespace HoTroSinhVien.Dtos.Courses;

public record CourseResponse(
    int Id,
    string? Code,
    string Name,
    int? Credits,
    bool CountsTowardGpa);
