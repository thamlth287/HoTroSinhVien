using HoTroSinhVien.Data;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Middleware;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Auth;
using HoTroSinhVien.Services.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. ĐĂNG KÝ SERVICE (Dependency Injection) =====
builder.Services.AddControllers();

// Bộ sinh tài liệu OpenAPI -> /openapi/v1.json
builder.Services.AddOpenApi();

// Chuẩn hoá mọi lỗi thành JSON ProblemDetails
builder.Services.AddProblemDetails();

// Bộ xử lý lỗi toàn cục (AppException -> 4xx/503, lỗi khác -> 500)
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

// Băm mật khẩu: PasswordHasher có sẵn của ASP.NET Core (PBKDF2-HMAC-SHA512, 100.000 vòng, salt ngẫu nhiên)
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// Cấu hình gửi email: đọc mục "Email", kiểm tra hợp lệ NGAY KHI KHỞI ĐỘNG (thiếu App Password -> dừng app)
builder.Services.AddOptions<EmailOptions>()
    .Bind(builder.Configuration.GetSection(EmailOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Cấu hình mã xác thực 6 số (BR-26, BR-27); HmacSecret nằm trong user-secrets
builder.Services.AddOptions<VerificationCodeOptions>()
    .Bind(builder.Configuration.GetSection(VerificationCodeOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Đồng hồ hệ thống - inject để unit test có thể thay bằng đồng hồ giả
builder.Services.AddSingleton(TimeProvider.System);

// ===== Services nghiệp vụ (mỗi request một đối tượng mới - Scoped) =====
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddScoped<IAuthService, AuthService>();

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