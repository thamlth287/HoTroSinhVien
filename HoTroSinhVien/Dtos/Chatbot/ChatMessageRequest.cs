using System.ComponentModel.DataAnnotations;

namespace HoTroSinhVien.Dtos.Chatbot;

public sealed class ChatMessageRequest
{
    public Guid ConversationId { get; set; }

    [Required(ErrorMessage = "Nhập câu hỏi trước khi gửi.")]
    [StringLength(2000, ErrorMessage = "Câu hỏi tối đa 2.000 ký tự.")]
    public string Message { get; set; } = string.Empty;
}

public sealed record ChatReply(string Text);

public sealed record ChatMessageResponse(
    Guid ConversationId,
    IReadOnlyList<ChatReply> Messages);