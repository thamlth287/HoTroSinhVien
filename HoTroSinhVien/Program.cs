using HoTroSinhVien.Data;
using HoTroSinhVien.Middleware;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. ĐĂNG KÝ SERVICE (Dependency Injection) =====
builder.Services.AddControllers();

// Bộ sinh tài liệu OpenAPI -> /openapi/v1.json
builder.Services.AddOpenApi();

// Chuẩn hoá mọi lỗi thành JSON ProblemDetails
builder.Services.AddProblemDetails();

// Bộ xử lý lỗi toàn cục (AppException -> 4xx, lỗi khác -> 500)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Kết nối SQL Server qua EF Core. Chuỗi kết nối đọc từ cấu hình
// (Development: user-secrets; Production: biến môi trường) - KHÔNG viết trong code.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chưa cấu hình ConnectionStrings:DefaultConnection. " +
        "Chạy: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<chuỗi kết nối>\"");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

// ===== 2. PIPELINE MIDDLEWARE (thứ tự quan trọng) =====
// (1) Đặt ĐẦU TIÊN để bắt được lỗi ở mọi middleware/controller phía sau
app.UseExceptionHandler();

// (2) Lỗi không có nội dung (VD: sai URL -> 404) cũng trả ProblemDetails
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "HoTroSinhVien API v1");
        options.DocumentTitle = "HoTroSinhVien API";
    });
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();