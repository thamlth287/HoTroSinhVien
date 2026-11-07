using HoTroSinhVien.Dtos.Gpa;

namespace HoTroSinhVien.Services.Grades;

/// <summary>Module E - tính GPA hệ 4 từ bảng điểm của sinh viên đang đăng nhập.</summary>
public interface IGpaService
{
    Task<GpaDashboardResponse> GetDashboardAsync(string studentId, GpaDashboardQuery query, CancellationToken cancellationToken = default);

    Task<List<GpaSemesterItem>> GetSemestersAsync(CancellationToken cancellationToken = default);
}
