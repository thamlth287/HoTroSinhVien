namespace HoTroSinhVien.Dtos.Courses;

/// <param name="Credits">Số tín chỉ, null = chưa rõ.</param>
/// <param name="CountsTowardGpa">Có tính vào GPA không.</param>
public record CourseResponse(
    int Id,
    string Code,
    string Name,
    int? Credits,
    bool CountsTowardGpa);