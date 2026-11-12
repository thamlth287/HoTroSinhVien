using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Services.Academic;

/// <summary>Admin nhập lớp học phần từ file "Lịch học toàn khóa" của phòng Đào tạo.</summary>
public interface ISectionImportService
{
    Task<SectionImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default);
}
