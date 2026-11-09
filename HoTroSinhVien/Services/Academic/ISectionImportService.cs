using HoTroSinhVien.Dtos.Sections;

namespace HoTroSinhVien.Services.Academic;

/// <summary>D3b - Admin nhập lớp học phần từ file "Lịch học toàn khóa" của phòng Đào tạo.</summary>
public interface ISectionImportService
{
    /// <param name="dryRun">true: chỉ kiểm tra, không lưu.</param>
    Task<SectionImportResponse> ImportAsync(string actorId, IFormFile? file, bool dryRun, CancellationToken cancellationToken = default);
}
