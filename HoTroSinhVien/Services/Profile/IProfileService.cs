using HoTroSinhVien.Dtos.Profile;

namespace HoTroSinhVien.Services.Profile;

/// <summary>Module B - hồ sơ cá nhân. userId luôn lấy từ token (BR-06), không nhận từ client.</summary>
public interface IProfileService
{
    /// <summary>B1 - Xem hồ sơ của mình.</summary>
    Task<ProfileResponse> GetAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>B2 - Cập nhật hồ sơ của mình.</summary>
    Task<ProfileResponse> UpdateAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
}