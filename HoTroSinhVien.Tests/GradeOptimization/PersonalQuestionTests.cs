using HoTroSinhVien.Services.Chatbot;
using Xunit;

namespace HoTroSinhVien.Tests.GradeOptimization;

public class PersonalQuestionTests
{
    [Theory]
    [InlineData("Tôi là ai?", "Profile")]
    [InlineData("Em thuộc khoa nào?", "Profile")]
    [InlineData("Mã sinh viên của tôi là gì?", "Profile")]
    [InlineData("GPA hiện tại của tôi là bao nhiêu?", "Gpa")]
    [InlineData("diem trung binh tich luy cua em", "Gpa")]
    [InlineData("Mai có phải đi học không?", "Schedule")]
    [InlineData("Sáng mai học phòng nào?", "Schedule")]
    [InlineData("Lịch học 15/01/2027", "Schedule")]
    [InlineData("Hom nay hoc gi", "Schedule")]
    [InlineData("Tôi còn những môn nào chưa học?", "Remaining")]
    [InlineData("Tôi còn bao nhiêu môn bắt buộc?", "Remaining")]
    [InlineData("Tôi còn môn nào trượt?", "Failed")]
    [InlineData("Tôi đang nợ môn nào?", "Failed")]
    [InlineData("Tôi nợ bao nhiêu tín chỉ?", "Failed")]
    [InlineData("GPA của CT080102", "Denied")]
    [InlineData("Thứ 2 tuần sau học gì?", "Schedule")]
    [InlineData("Tuần này học môn nào?", "Schedule")]
    [InlineData("Môn chưa học", "Remaining")]
    [InlineData("Hôm nay tôi có lịch thi không?", null)]
    [InlineData("Tôi trượt môn có được thi lại không?", null)]
    [InlineData("Tôi chưa học môn tiên quyết thì sao?", null)]
    [InlineData("GPA là gì?", null)]
    [InlineData("Xem lịch học ở đâu?", null)]
    [InlineData("Trượt môn thì phải làm gì?", null)]
    [InlineData("Em có thế mạnh ở đâu?", null)]
    [InlineData("Nếu môn Mạng máy tính được C thì GPA thế nào?", null)]
    [InlineData("Kế hoạch GPA của mình", null)]
    [InlineData("Tôi cần GPA bao nhiêu để nhận học bổng?", null)]
    [InlineData("Cách tính GPA hiện tại?", null)]
    public void RoutesOnlySupportedQuestions(string input,string? expected) =>
        Assert.Equal(expected,PersonalQuestion.Parse(input)?.Topic.ToString());
}
