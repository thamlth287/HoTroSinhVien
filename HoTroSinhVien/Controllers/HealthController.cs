using HoTroSinhVien.Dtos;
using HoTroSinhVien.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>Kiểm tra API có đang hoạt động hay không.</summary>
[ApiController]
[Route("api/health")]
[Tags("Hệ thống")]
public class HealthController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;

    public HealthController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    /// <summary>Trạng thái máy chủ: dùng để kiểm tra API còn chạy.</summary>
    [HttpGet]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    public ActionResult<HealthResponse> Get()
    {
        var response = new HealthResponse(
            Status: "OK",
            Environment: _environment.EnvironmentName,
            ServerTime: DateTimeOffset.Now);

        return Ok(response);
    }

    /// <summary>Cố ý gây lỗi 404, 409, 422 hoặc 500 để kiểm tra cách trả lỗi (chỉ môi trường Development).</summary>
    [HttpGet("test-error/{kind}")]
    public IActionResult TestError(string kind)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        return kind switch
        {
            "notfound" => throw new NotFoundException("Không tìm thấy sinh viên có mã CT080999."),
            "conflict" => throw new ConflictException("Mã sinh viên CT080101 đã được đăng ký."),
            "rule" => throw new BusinessRuleException("Lớp học phần bị trùng lịch với lớp đã chọn.", "BR-09"),
            "crash" => throw new InvalidOperationException("Lỗi giả lập để kiểm tra lỗi 500."),
            _ => Ok(new { message = "kind phải là: notfound, conflict, rule, crash" })
        };
    }
}