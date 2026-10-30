var builder = WebApplication.CreateBuilder(args);

// ===== 1. ĐĂNG KÝ SERVICE (Dependency Injection) =====
// Bộ sinh tài liệu OpenAPI có sẵn của ASP.NET Core -> /openapi/v1.json
builder.Services.AddOpenApi();

var app = builder.Build();

// ===== 2. PIPELINE MIDDLEWARE (thứ tự quan trọng) =====
if (app.Environment.IsDevelopment())
{
    // Mở file mô tả API: /openapi/v1.json
    app.MapOpenApi();

    // Giao diện Swagger UI: /swagger, đọc file mô tả ở trên
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "HoTroSinhVien API v1");
        options.DocumentTitle = "HoTroSinhVien API";
    });
}

app.UseHttpsRedirection();

// Endpoint mẫu (Minimal API) - sẽ chuyển sang Controller ở bước sau
var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
    {
        var forecast = Enumerable.Range(1, 5).Select(index =>
                new WeatherForecast
                (
                    DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    Random.Shared.Next(-20, 55),
                    summaries[Random.Shared.Next(summaries.Length)]
                ))
            .ToArray();
        return forecast;
    })
    .WithName("GetWeatherForecast");

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}