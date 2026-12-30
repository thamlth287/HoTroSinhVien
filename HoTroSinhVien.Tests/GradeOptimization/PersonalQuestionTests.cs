using HoTroSinhVien.Services.Chatbot;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class PersonalQuestionTests
{
    [Theory]
    [InlineData("GPA hiện tại của tôi là bao nhiêu?", "gpa")]
    [InlineData("Em có thế mạnh ở đâu?", "skills")]
    [InlineData("Nếu môn Mạng máy tính được C thì GPA thế nào?", "what_if")]
    [InlineData("Kế hoạch GPA của mình", "plan")]
    [InlineData("Tôi cần GPA bao nhiêu để nhận học bổng?", null)]
    [InlineData("Cách tính GPA hiện tại?", null)]
    public void RoutesOnlySupportedQuestions(string input, string? expected)
    {
        Assert.Equal(expected, PersonalQuestion.Parse(input)?.GetProperty("topic").GetString());
    }
}
