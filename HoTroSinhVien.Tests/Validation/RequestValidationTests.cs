using System.ComponentModel.DataAnnotations;
using HoTroSinhVien.Dtos.Auth;
using HoTroSinhVien.Dtos.Feedbacks;
using HoTroSinhVien.Dtos.Profile;

namespace HoTroSinhVien.Tests.Validation;

/// <summary>Kiểm tra dữ liệu đầu vào bằng chính các thuộc tính [Required], [Range]... trên DTO,
/// giống cách ASP.NET Core kiểm tra trước khi gọi Controller.</summary>
public class RequestValidationTests
{
    // Trả về tên các ô bị lỗi
    private static List<string> Errors(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.SelectMany(r => r.MemberNames).Distinct().ToList();
    }

    private static RegisterRequest ValidRegister() => new()
    {
        StudentCode = "CT080101",
        FullName = "Nguyễn Văn A",
        Email = "ct080101@actvn.edu.vn",
    };

    [Fact]
    public void Register_HopLe_KhongCoLoi()
    {
        Assert.Empty(Errors(ValidRegister()));
    }

    [Fact]
    public void Register_EmailKhongKhopMaSinhVien_LoiEmail()
    {
        var request = ValidRegister();
        request.Email = "CT080102@actvn.edu.vn";

        Assert.Equal(["Email"], Errors(request));
    }

    [Theory]
    [InlineData("chiCoChuThoi")]   // không có số
    [InlineData("12345678")]       // không có chữ
    [InlineData("ab1")]            // quá ngắn
    public void XacThucEmail_MatKhauYeu_LoiPassword(string password)
    {
        var request = new VerifyEmailRequest
        {
            Email = "ct080101@actvn.edu.vn",
            Code = "123456",
            Password = password,
            ConfirmPassword = password
        };

        Assert.Contains("Password", Errors(request));
    }

    [Fact]
    public void XacThucEmail_MatKhauNhapLaiKhongKhop_LoiConfirmPassword()
    {
        var request = new VerifyEmailRequest
        {
            Email = "ct080101@actvn.edu.vn",
            Code = "123456",
            Password = "matkhau123",
            ConfirmPassword = "matkhau124"
        };

        Assert.Equal(["ConfirmPassword"], Errors(request));
    }

    [Fact]
    public void ChangePassword_MatKhauMoiTrungCu_LoiNewPassword()
    {
        var request = new ChangePasswordRequest
        {
            CurrentPassword = "matkhau123",
            NewPassword = "matkhau123",
            ConfirmNewPassword = "matkhau123",
        };

        Assert.Equal(["NewPassword"], Errors(request));
    }

    [Theory]
    [InlineData("0912345678", true)]
    [InlineData("912345678", false)]     // thiếu số 0 đầu
    [InlineData("09123456789", false)]   // 11 số
    public void Profile_SoDienThoai(string phone, bool valid)
    {
        Assert.Equal(valid, !Errors(new UpdateProfileRequest { Phone = phone }).Contains("Phone"));
    }

    [Fact]
    public void Profile_NgaySinhOTuongLai_LoiDateOfBirth()
    {
        var request = new UpdateProfileRequest { DateOfBirth = DateOnly.FromDateTime(DateTime.Today.AddDays(1)) };

        Assert.Equal(["DateOfBirth"], Errors(request));
    }

    [Fact]
    public void Feedback_LoaiSai_TieuDeNgan_LoiDungO()
    {
        var request = new CreateFeedbackRequest { Category = "XYZ", Title = "ab", Content = "Nội dung đủ dài" };

        Assert.Equal(["Category", "Title"], Errors(request).Order().ToList());
    }
}
