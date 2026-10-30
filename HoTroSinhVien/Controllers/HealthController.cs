using HoTroSinhVien.Dtos;
using HoTroSinhVien.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

/// <summary>
/// Kiểm tra API có đang hoạt động hay không.
/// </summary>
[ApiController]
[Route("api/[controller]")]   // => /api/health
public class HealthController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;

    public HealthController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    /// <summary>
    /// GET /api/health - trả về trạng thái API.
    /// </summary>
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

    /// <summary>
    /// GET /api/health/test-error/{kind} - CHỈ DÙNG KHI PHÁT TRIỂN để kiểm tra xử lý lỗi.
    /// kind: notfound | conflict | rule | crash. Sẽ xoá ở Giai đoạn 10.
    /// </summary>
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