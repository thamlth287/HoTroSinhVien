using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Common;

namespace HoTroSinhVien.Dtos.Feedbacks;

/// <summary>Sinh viên gửi góp ý.</summary>
public class CreateFeedbackRequest
{
    [Required(ErrorMessage = "Chọn loại góp ý.")]
    [RegularExpression(FeedbackRules.Categories.Pattern, ErrorMessage = "Loại chỉ là BUG, SUGGESTION hoặc OTHER.")]
    public string Category { get; set; } = FeedbackRules.Categories.Suggestion;

    [Required(ErrorMessage = "Nhập tiêu đề.")]
    [StringLength(FeedbackRules.TitleMaxLength, MinimumLength = FeedbackRules.TitleMinLength, ErrorMessage = "Tiêu đề dài từ 5 đến 150 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nhập nội dung.")]
    [StringLength(FeedbackRules.ContentMaxLength, MinimumLength = FeedbackRules.ContentMinLength, ErrorMessage = "Nội dung dài từ 10 đến 2000 ký tự.")]
    public string Content { get; set; } = string.Empty;
}

/// <summary>Quản trị viên đổi trạng thái và trả lời.</summary>
public class UpdateFeedbackRequest
{
    /// <summary>IN_PROGRESS | RESOLVED | REJECTED (không đưa về NEW).</summary>
    [Required(ErrorMessage = "Chọn trạng thái.")]
    [RegularExpression("^(IN_PROGRESS|RESOLVED|REJECTED)$", ErrorMessage = "Trạng thái chỉ là IN_PROGRESS, RESOLVED hoặc REJECTED.")]
    public string Status { get; set; } = FeedbackRules.Statuses.InProgress;

    /// <summary>Bắt buộc khi RESOLVED hoặc REJECTED.</summary>
    [MaxLength(FeedbackRules.ReplyMaxLength, ErrorMessage = "Câu trả lời tối đa 1000 ký tự.")]
    public string? Reply { get; set; }
}

/// <summary>Bộ lọc danh sách góp ý của Admin.</summary>
public class FeedbackListQuery
{
    [RegularExpression(FeedbackRules.Statuses.Pattern, ErrorMessage = "Trạng thái không hợp lệ.")]
    public string? Status { get; set; }

    [RegularExpression(FeedbackRules.Categories.Pattern, ErrorMessage = "Loại không hợp lệ.")]
    public string? Category { get; set; }

    /// <summary>Tìm trong tiêu đề, nội dung, mã sinh viên.</summary>
    [MaxLength(100)]
    public string? Q { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

/// <summary>Góp ý hiển thị cho chính sinh viên gửi.</summary>
public record FeedbackResponse(
    int Id,
    string Category,
    string CategoryText,
    string Title,
    string Content,
    string Status,
    string StatusText,
    string? AdminReply,
    DateTime? HandledAt,
    DateTime CreatedAt);

/// <summary>Góp ý hiển thị cho Admin, kèm người gửi và người xử lý.</summary>
public record AdminFeedbackResponse(
    int Id,
    string StudentId,
    string StudentName,
    string Category,
    string CategoryText,
    string Title,
    string Content,
    string Status,
    string StatusText,
    string? AdminReply,
    string? HandledByName,
    DateTime? HandledAt,
    DateTime CreatedAt);

/// <summary>Danh sách cho Admin + số góp ý theo từng trạng thái (không phụ thuộc bộ lọc trạng thái).</summary>
public record AdminFeedbackListResponse(
    IReadOnlyList<AdminFeedbackResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyDictionary<string, int> StatusCounts);
