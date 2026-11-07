using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Module E - sinh viên thêm/sửa/xoá môn trong bảng điểm CỦA MÌNH.</summary>
public interface IStudentCourseService
{
    Task<List<CourseOptionItem>> GetCourseOptionsAsync(string? search, CancellationToken cancellationToken = default);

    Task<StudentCourseSavedResponse> CreateAsync(string studentId, SaveStudentCourseRequest request, CancellationToken cancellationToken = default);

    Task<StudentCourseSavedResponse> UpdateAsync(string studentId, long id, SaveStudentCourseRequest request, CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteAsync(string studentId, long id, CancellationToken cancellationToken = default);
}
