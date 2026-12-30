using HoTroSinhVien.Services.GradeOptimization;
using HoTroSinhVien.Services.AcademicIntelligence;
using HoTroSinhVien.Services.Feedbacks;
using HoTroSinhVien.Services.Qldt;
using HoTroSinhVien.Services.Planning;
using HoTroSinhVien.Services.Schedule;
using HoTroSinhVien.Services.Notifications;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Common;
using HoTroSinhVien.Data;
using HoTroSinhVien.Data.Seed;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Middleware;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Admin;
using HoTroSinhVien.Services.Academic;
using HoTroSinhVien.Services.Auth;
using HoTroSinhVien.Services.Email;
using HoTroSinhVien.Services.Monitoring;
using HoTroSinhVien.Services.Profile;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using HoTroSinhVien.Services.Chatbot;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// 1.
builder.Services.AddControllers();

// Bộ sinh tài liệu OpenAPI -> /openapi/v1.json (kèm kiểu xác thực Bearer cho nút "Authorize")
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<ApiDocumentTransformer>();
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// Chuẩn hoá mọi lỗi thành JSON ProblemDetails
builder.Services.AddProblemDetails();

// Bộ xử lý lỗi toàn cục (AppException -> 4xx/503, lỗi khác -> 500)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Kết nối SQL Server qua EF Core.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chưa cấu hình ConnectionStrings:DefaultConnection. " +
        "Chạy: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<chuỗi kết nối>\"");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
    {
        // Chỉ khi chạy "dotnet ef database update": dựng lại chỉ mục trên bảng lớn (grade_import_rows) có thể quá 30 giây mặc định.
        // Khi web chạy bình thường vẫn giữ 30 giây; các thao tác nhập điểm lớn tự đặt thời gian riêng.
        if (EF.IsDesignTime)
        {
            sql.CommandTimeout(600);
        }
    }));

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

// Cấu hình JWT (SigningKey trong user-secrets) và khoá đăng nhập khi sai nhiều lần (BR-04)
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<LoginOptions>()
    .Bind(builder.Configuration.GetSection(LoginOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Tài khoản Admin đầu tiên (Email, Password trong user-secrets).
builder.Services.AddOptions<AdminSeedOptions>()
    .Bind(builder.Configuration.GetSection(AdminSeedOptions.SectionName));

// Nhật ký gọi API (H5): hàng đợi trong bộ nhớ + dịch vụ nền ghi CSDL theo lô
builder.Services.AddOptions<RequestLogOptions>()
    .Bind(builder.Configuration.GetSection(RequestLogOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<RequestLogQueue>();
builder.Services.AddHostedService<RequestLogWriter>();

// Đếm người đang mở trang (H6, BR-24)
builder.Services.AddOptions<PresenceOptions>()
    .Bind(builder.Configuration.GetSection(PresenceOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(o => o.OnlineWindowSeconds > o.HeartbeatIntervalSeconds,
        "Presence:OnlineWindowSeconds phải lớn hơn HeartbeatIntervalSeconds.")
    .ValidateOnStart();

// XÁC THỰC (Authentication) bằng JWT Bearer
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        options.MapInboundClaims = false; // giữ nguyên tên claim "sub", "role" như lúc tạo token
        options.EventsType = typeof(AppJwtBearerEvents); // kiểm tra phiên + lỗi 401/403 tiếng Việt
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),   // cho phép lệch đồng hồ tối đa 30 giây
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });

// PHÂN QUYỀN (Authorization): [Authorize], [Authorize(Roles = "ADMIN")]
builder.Services.AddAuthorization();

// Ruby-bot: backend HoTroSinhVien gọi Rasa REST.
builder.Services.AddOptions<RubyBotOptions>()
    .Bind(builder.Configuration.GetSection(RubyBotOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        o => o.HasValidBaseUrl(),
        "RubyBot:BaseUrl phải là URL HTTP/HTTPS, " +
        "không có query, fragment hoặc thông tin đăng nhập.")
    .ValidateOnStart();

builder.Services.AddScoped<AcademicChatService>();
builder.Services.AddHttpClient<IRubyBotService, RubyBotService>(
    (services, http) =>
    {
        var options = services
            .GetRequiredService<IOptions<RubyBotOptions>>()
            .Value;

        http.BaseAddress = new Uri(
            options.BaseUrl.TrimEnd('/') + "/");

        http.Timeout = TimeSpan.FromSeconds(
            options.TimeoutSeconds);

        http.MaxResponseContentBufferSize = 1_048_576;
    })
    .ConfigurePrimaryHttpMessageHandler(
        () => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });

builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode =
            StatusCodes.Status429TooManyRequests;

        await context.HttpContext.Response.WriteAsJsonAsync(
            new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Status = 429,
                Title = "Gửi câu hỏi quá nhanh",
                Detail =
                    "Bạn đã gửi nhiều câu hỏi trong một phút. " +
                    "Vui lòng chờ rồi thử lại."
            },
            cancellationToken: ct);
    };

    options.AddPolicy(
        "ruby-chat",
        context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.GetUserId(),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 12,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Đồng hồ hệ thống - inject để unit test có thể thay bằng đồng hồ giả
builder.Services.AddSingleton(TimeProvider.System);

// Services nghiệp vụ (mỗi request một đối tượng mới - Scoped)
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddScoped<AppJwtBearerEvents>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IPresenceService, PresenceService>();
builder.Services.AddScoped<IStatsService, StatsService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<ISemesterService, SemesterService>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<ISectionService, SectionService>();
builder.Services.AddScoped<ISectionImportService, SectionImportService>();
builder.Services.AddScoped<IPlanService, PlanService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();

// Nhắc lịch (UC09) + hộp thông báo + dịch vụ nền gửi nhắc (UC17)
builder.Services.AddOptions<ReminderOptions>()
    .Bind(builder.Configuration.GetSection(ReminderOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IReminderService, ReminderService>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddHostedService<ReminderScheduler>();

// Kết nối QLĐT (mật khẩu QLĐT không lưu; mục "Qldt" trong appsettings là tuỳ chọn)
builder.Services.Configure<QldtOptions>(builder.Configuration.GetSection(QldtOptions.SectionName));
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IQldtClientFactory, QldtClientFactory>();
builder.Services.AddScoped<IQldtService, QldtService>();
builder.Services.AddScoped<IGpaService, GpaService>();
builder.Services.AddScoped<CourseSkillMappingService>();
builder.Services.AddScoped<CourseAffinityService>();
builder.Services.AddScoped<OptimizationInputBuilder>();
builder.Services.AddScoped<PlanSnapshotFilter>();
builder.Services.AddScoped<OptimizationPlanService>();
builder.Services.AddHttpClient<StrategyReportService>(client =>
    client.BaseAddress = new Uri("http://127.0.0.1:11434/"))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false
    });
builder.Services.AddSingleton<IGradeOptimizationSolver, GradeOptimizationSolver>();
builder.Services.AddScoped<GradeOptimizationService>();
builder.Services.AddScoped<GradeScenarioService>();
builder.Services.AddScoped<GradeWhatIfService>();
builder.Services.AddScoped<GradeImprovementService>();
builder.Services.AddScoped<ISkillAnalysisService, SkillAnalysisService>();
builder.Services.AddScoped<IStudentCourseService, StudentCourseService>();
builder.Services.AddScoped<ISimulationService, SimulationService>();
builder.Services.AddScoped<HoTroSinhVien.Services.Grades.Import.IGradeImportService, HoTroSinhVien.Services.Grades.Import.GradeImportService>();

builder.Services.AddScoped<ICourseImportService, CourseImportService>();
builder.Services.AddScoped<HoTroSinhVien.Services.Programs.IProgramService, HoTroSinhVien.Services.Programs.ProgramService>();
builder.Services.AddScoped<HoTroSinhVien.Services.Programs.IProgramProgressService, HoTroSinhVien.Services.Programs.ProgramProgressService>();
builder.Services.AddScoped<HoTroSinhVien.Services.Programs.IProgramImportService, HoTroSinhVien.Services.Programs.ProgramImportService>();

// File Excel cũ (.xls) dùng bảng mã Windows-1252/1258 -> phải bật bộ bảng mã này cho ExcelDataReader
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

var app = builder.Build();

// Tạo tài khoản Admin nếu chưa có (BR-03)
await AdminSeeder.SeedAsync(app.Services);

// Dữ liệu mẫu để demo (chỉ Development): dotnet run -- --seed-demo | --remove-demo, chạy xong thì thoát
if (DemoDataSeeder.IsRequested(args))
{
    await DemoDataSeeder.RunAsync(app.Services, args);
    return;
}

// Áp dụng cả cho file tĩnh và phản hồi lỗi.
app.UseMiddleware<SecurityHeadersMiddleware>();

// 2.
app.UseExceptionHandler();

// (2) Lỗi không có nội dung (VD: sai URL -> 404) cũng trả ProblemDetails
app.UseStatusCodePages();

// (2b) H5: đo thời gian + ghi nhật ký mọi request /api.
app.UseMiddleware<RequestLoggingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "HoTroSinhVien API v1");
        options.DocumentTitle = "HoTroSinhVien API";
        options.EnablePersistAuthorization(); // giữ token đã dán khi tải lại trang Swagger
    });
}
else
{
    // Production: trình duyệt nhớ chỉ dùng HTTPS cho trang này
    app.UseHsts();
}

app.UseHttpsRedirection();

// Giao diện web (HTML/CSS/JS trong wwwroot), cùng địa chỉ với API.
app.UseDefaultFiles();
app.UseStaticFiles();

// (3) Đọc và kiểm tra token -> biết "ai đang gọi" (HttpContext.User)
app.UseAuthentication();

// (4) Kiểm tra quyền theo [Authorize] trên Controller/Action -> 401 nếu chưa đăng nhập, 403 nếu sai vai trò
app.UseAuthorization();

app.UseRateLimiter();

// (5) BR-05: đang dùng mật khẩu tạm -> chỉ cho gọi endpoint có [AllowWithTemporaryPassword]
app.UseMiddleware<MustChangePasswordMiddleware>();

app.MapControllers();

app.Run();
