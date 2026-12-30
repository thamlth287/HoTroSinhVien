using System.Text.Json;
using HoTroSinhVien.Dtos.Chatbot;
using HoTroSinhVien.Services.Chatbot;
using Microsoft.Extensions.Logging.Abstractions;


namespace HoTroSinhVien.Tests.GradeOptimization;

public class AcademicChatTests
{
    private sealed class Channel(string response) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Assert.Null(request.Headers.Authorization);
            var body=await request.Content!.ReadAsStringAsync(ct);
            Assert.DoesNotContain("student-private",body);
            using var json=JsonDocument.Parse(body);
            Assert.Equal(2,json.RootElement.EnumerateObject().Count());
            Assert.StartsWith("htsv_",json.RootElement.GetProperty("sender").GetString());
            Assert.Equal("Xin chào",json.RootElement.GetProperty("message").GetString());
            return new HttpResponseMessage {Content=new StringContent(response)};
        }
    }

    [Theory]
    [InlineData(true,"[{\"text\":\"Chào bạn\"}]","Chào bạn")]
    [InlineData(false,"[{\"custom\":{\"academic\":{\"topic\":\"gpa\"}}}]","Chỉ sinh viên")]
    [InlineData(true,"[{\"custom\":{\"academic\":{\"topic\":\"unknown\"}}}]","Hãy nhập")]
    public async Task ChannelContract(bool student,string response,string expected)
    {
        using var http=new HttpClient(new Channel(response)){BaseAddress=new Uri("http://127.0.0.1:5005/")};
        var academic=new AcademicChatService(null!,null!,null!,null!,null!,TimeProvider.System);
        var bot=new RubyBotService(http,academic,NullLogger<RubyBotService>.Instance);
        var request=new ChatMessageRequest {ConversationId=Guid.NewGuid(),Message="Xin chào"};
        var reply=await bot.SendAsync("student-private",student ? 1 : null,request);
        Assert.Equal(request.ConversationId,reply.ConversationId);
        Assert.StartsWith(expected,Assert.Single(reply.Messages).Text);
    }

    [Theory]
    [InlineData("GPA của CT080102",true,"Ruby chỉ")]
    [InlineData("Lịch học ngày mai",false,"Chỉ sinh viên")]
    public async Task UnauthorizedLookupsDoNotReachRasa(string message,bool student,string expected)
    {
        using var http=new HttpClient();
        var academic=new AcademicChatService(null!,null!,null!,null!,null!,TimeProvider.System);
        var bot=new RubyBotService(http,academic,NullLogger<RubyBotService>.Instance);
        var request=new ChatMessageRequest {ConversationId=Guid.NewGuid(),Message=message};
        var result=await bot.SendAsync("student-private",student ? 1 : null,request);
        Assert.StartsWith(expected,Assert.Single(result.Messages).Text);
    }
}
