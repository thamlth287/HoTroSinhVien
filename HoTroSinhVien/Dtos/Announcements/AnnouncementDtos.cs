using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Announcements;

/// <summary>Gửi thông báo chung mới.</summary>
public class CreateAnnouncementRequest
{
    [Required(ErrorMessage = "Chọn đối tượng nhận.")]
    [RegularExpression(AnnouncementRules.Audiences.Pattern, ErrorMessage = "Đối tượng chỉ là ALL, MAJOR hoặc COHORT.")]
    public string Audience { get; set; } = AnnouncementRules.Audiences.All;

    /// <summary>Mã ngành (CT) khi MAJOR, mã khóa (CT8) khi COHORT; bỏ trống khi ALL.</summary>
    [MaxLength(10, ErrorMessage = "Giá trị lọc tối đa 10 ký tự.")]
    public string? TargetValue { get; set; }

    [Required(ErrorMessage = "Nhập tiêu đề.")]
    [StringLength(AnnouncementRules.TitleMaxLength, MinimumLength = 5, ErrorMessage = "Tiêu đề dài từ 5 đến 200 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập nội dung.")]
    [StringLength(AnnouncementRules.ContentMaxLength, MinimumLength = 10, ErrorMessage = "Nội dung dài từ 10 đến 1000 ký tự.")]
    public string Content { get; set; } = string.Empty;
}

/// <summary>Sửa tiêu đề, nội dung. Không đổi được đối tượng nhận vì thông báo đã gửi.</summary>
public class UpdateAnnouncementRequest
{
    [Required(ErrorMessage = "Nhập tiêu đề.")]
    [StringLength(AnnouncementRules.TitleMaxLength, MinimumLength = 5, ErrorMessage = "Tiêu đề dài từ 5 đến 200 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập nội dung.")]
    [StringLength(AnnouncementRules.ContentMaxLength, MinimumLength = 10, ErrorMessage = "Nội dung dài từ 10 đến 1000 ký tự.")]
    public string Content { get; set; } = string.Empty;
}

public record AnnouncementResponse(
    int Id,
    string Title,
    string Content,
    string Audience,
    string? TargetValue,
    string AudienceText,
    int RecipientCount,
    int ReadCount,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>Một lựa chọn đối tượng nhận kèm số sinh viên hiện có.</summary>
public record AudienceOption(string Value, string Text, int StudentCount);

/// <summary>Các đối tượng có thể gửi, để giao diện hiện sẵn số sinh viên.</summary>
public record AudienceOptionsResponse(int AllCount, IReadOnlyList<AudienceOption> Majors, IReadOnlyList<AudienceOption> Cohorts);
