using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HoTroSinhVien.Dtos.Chatbot;
using HoTroSinhVien.Exceptions;

namespace HoTroSinhVien.Services.Chatbot;

public interface IRubyBotService
{
    Task<ChatMessageResponse> SendAsync(
        string userId,
        long? studentSession,
        ChatMessageRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class RubyBotService(
    HttpClient http,
    AcademicChatService academic,
    ILogger<RubyBotService> logger) : IRubyBotService
{
    public async Task<ChatMessageResponse> SendAsync(
        string userId,
        long? studentSession,
        ChatMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        var message = request.Message?.Trim() ?? string.Empty;

        if (message.Length is < 1 or > 2000)
        {
            throw new BusinessRuleException(
                "Câu hỏi phải có từ 1 đến 2.000 ký tự.");
        }

        if (request.ConversationId == Guid.Empty)
        {
            throw new BusinessRuleException(
                "Mã cuộc trò chuyện không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedException(
                "Bạn cần đăng nhập để hỏi Ruby-bot.");
        }

        // Rasa v4 handles public questions. Resolve personal requests inside the signed-in session.
        if (PersonalQuestion.Parse(message) is { } localQuery)
        {
            var reply = studentSession is long sidLocal
                ? await academic.Answer(new(userId, sidLocal, request.ConversationId), localQuery, cancellationToken)
                : "Chỉ sinh viên mới có thể xem thông tin học tập cá nhân.";
            return new ChatMessageResponse(request.ConversationId, [new ChatReply(reply)]);
        }

        // Tách ngữ cảnh theo tài khoản và cuộc trò chuyện.
        // Không gửi mã sinh viên nguyên văn hoặc JWT sang Rasa.
        var userKey = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(userId)));

        var sender = $"htsv_{userKey}_{request.ConversationId:N}";

        try
        {
            using var response = await http.PostAsJsonAsync(
                "webhooks/rest/webhook",
                new
                {
                    sender,
                    message
                },
                cancellationToken);

            response.EnsureSuccessStatusCode();

            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);

            if (json.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new ExternalServiceException(
                    "Rasa trả về dữ liệu không đúng định dạng.");
            }

            var replies = new List<ChatReply>();

            foreach (var item in json.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("custom",out var custom)
                    && custom.ValueKind == JsonValueKind.Object && custom.TryGetProperty("academic",out var query))
                {
                    var answer = studentSession is long session
                        ? await academic.Answer(new(userId,session,request.ConversationId),query,cancellationToken)
                        : "Chỉ sinh viên mới có thể xem thông tin học tập cá nhân.";
                    return new ChatMessageResponse(request.ConversationId,[new ChatReply(answer)]);
                }
                if (item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty("text", out var text)
                    && text.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(text.GetString()))
                {
                    replies.Add(new ChatReply(text.GetString()!.Trim()));
                }
            }

            if (replies.Count == 0)
            {
                throw new ExternalServiceException(
                    "Ruby-bot chưa có câu trả lời dạng văn bản. " +
                    "Hãy thử diễn đạt câu hỏi cụ thể hơn.");
            }

            if (studentSession is long sid) academic.Forget(new(userId,sid,request.ConversationId));
            return new ChatMessageResponse(
                request.ConversationId,
                replies);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceException(
                "Ruby-bot trả lời lâu hơn thời gian chờ. " +
                "Bạn có thể thử gửi lại sau.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(
                "Kết nối Rasa thất bại ({StatusCode}).",
                ex.StatusCode);

            throw new ExternalServiceException(
                "Ruby-bot tạm thời chưa kết nối được Rasa. " +
                "Vui lòng thử lại sau.");
        }
        catch (JsonException)
        {
            throw new ExternalServiceException(
                "Rasa trả về dữ liệu không đúng định dạng.");
        }
    }
}
