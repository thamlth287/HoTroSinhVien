using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoTroSinhVien.Controllers;

[ApiController, Route("api/admin/rasa"), Authorize(Roles = "ADMIN")]
public sealed class RasaAdminController : ControllerBase
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    { BaseAddress = new Uri("http://127.0.0.1:8765/api/") };

    [HttpGet("state")]
    public Task<IActionResult> State() => Forward(HttpMethod.Get, "state");
    [HttpGet("runtime")]
    public Task<IActionResult> Runtime() => Forward(HttpMethod.Get, "runtime");
    [HttpPost("runtime")]
    public Task<IActionResult> Restart() => Forward(HttpMethod.Post, "runtime");
    [HttpPost("jobs/train")]
    public Task<IActionResult> Train() => Forward(HttpMethod.Post, "jobs/train");
    [HttpPost("jobs/index")]
    public Task<IActionResult> Index() => Forward(HttpMethod.Post, "jobs/index");
    [HttpGet("jobs/{id}")]
    public Task<IActionResult> Job(string id) => Guid.TryParseExact(id,"N",out var key)
        ? Forward(HttpMethod.Get, $"jobs/{key:N}") : Task.FromResult<IActionResult>(BadRequest());
    [HttpPost("training-data"), RequestSizeLimit(65536)]
    public Task<IActionResult> Training([FromBody] JsonElement edit) =>
        Forward(HttpMethod.Post,"training-data",new StringContent(edit.GetRawText(),Encoding.UTF8,"application/json"));

    [HttpPut("documents"), RequestSizeLimit(27_000_000)]
    public async Task<IActionResult> Upload([FromForm] IFormFile file,[FromQuery] string? category)
    {
        if (file.Length is 0 or > 26214400) return BadRequest();
        var content = new StreamContent(file.OpenReadStream());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await Forward(HttpMethod.Put,"documents?name=" + Uri.EscapeDataString(file.FileName)
            + "&category=" + Uri.EscapeDataString(category ?? ""),content);
    }

    private async Task<IActionResult> Forward(HttpMethod method,string path,HttpContent? content=null)
    {
        using var request = new HttpRequestMessage(method,path) { Content = content };
        request.Headers.Add("X-KMA-Admin","1");
        try
        {
            using var response = await Client.SendAsync(request,HttpContext.RequestAborted);
            return new ContentResult { StatusCode=(int)response.StatusCode,ContentType="application/json",
                Content=await response.Content.ReadAsStringAsync(HttpContext.RequestAborted) };
        }
        catch (HttpRequestException) { return Problem(statusCode:503,detail:"Chưa kết nối được Rasa-KMA Admin tại cổng 8765."); }
    }
}
