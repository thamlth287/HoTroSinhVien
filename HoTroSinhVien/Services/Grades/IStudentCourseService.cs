using HoTroSinhVien.Dtos;
using HoTroSinhVien.Dtos.Gpa;

namespace HoTroSinhVien.Services.Grades;

/// <summary>
/// Module E - thêm/sửa/xoá môn trong bảng điểm của một sinh viên.
/// Chỉ quản trị viên gọi (AdminStudentGradesController) và bộ tạo dữ liệu demo; sinh viên không tự sửa bảng điểm.
/// </summary>
public interface IStudentCourseService
{
    Task<List<CourseOptionItem>> GetCourseOptionsAsync(string? search, CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra mã SV là tài khoản sinh viên; trả về mã đã chuẩn hoá (chữ in hoa). Không có -> 404.</summary>
    Task<string> EnsureStudentAsync(string studentId, CancellationToken cancellationToken = default);

    Task<StudentCourseSavedResponse> CreateAsync(string studentId, SaveStudentCourseRequest request, CancellationToken cancellationToken = default, string? adminId = null);

    Task<StudentCourseSavedResponse> UpdateAsync(string studentId, long id, SaveStudentCourseRequest request, CancellationToken cancellationToken = default, string? adminId = null);

    Task<MessageResponse> DeleteAsync(string studentId, long id, CancellationToken cancellationToken = default, string? adminId = null);
}
