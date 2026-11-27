using HoTroSinhVien.Common;
using HoTroSinhVien.Dtos.Announcements;
using HoTroSinhVien.Dtos.Courses;
using HoTroSinhVien.Dtos.Feedbacks;
using HoTroSinhVien.Dtos.Gpa;
using HoTroSinhVien.Dtos.Notifications;
using HoTroSinhVien.Dtos.Plans;
using HoTroSinhVien.Dtos.Sections;
using HoTroSinhVien.Entities;
using HoTroSinhVien.Options;
using HoTroSinhVien.Services.Academic;
using HoTroSinhVien.Services.Feedbacks;
using HoTroSinhVien.Services.Grades;
using HoTroSinhVien.Services.Notifications;
using HoTroSinhVien.Services.Planning;
using HoTroSinhVien.Services.Schedule;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HoTroSinhVien.Data.Seed;

/// <summary>Dữ liệu mẫu để demo, CHỈ chạy ở môi trường Development khi gọi rõ:
///   dotnet run --launch-profile http -- --seed-demo     (tạo)
///   dotnet run --launch-profile http -- --remove-demo   (xoá)
/// Sinh viên mẫu dùng khóa 99 (CT99, AT99) - khóa không có thật, nên không trùng sinh viên nào;
/// môn học có mã bắt đầu "DEMO.", lớp học phần bắt đầu "DEMO-". Không gửi email nào.</summary>
public static class DemoDataSeeder
{
    public const string SeedArg = "--seed-demo";
    public const string RemoveArg = "--remove-demo";

    private const string CoursePrefix = "DEMO.";
    private const string SectionPrefix = "DEMO-";
    private const string DemoCohortLike = "__99%";   // mã SV dạng CT99xxxx, AT99xxxx

    private static readonly (string Code, string Name)[] Students =
    [
        ("CT990101", "Nguyễn Minh An"),
        ("CT990102", "Trần Thu Hà"),
        ("AT990101", "Lê Quốc Bảo"),
    ];

    private static readonly (string Code, string Name, int Credits)[] Courses =
    [
        ("DEMO.LTCB", "Lập trình căn bản", 3),
        ("DEMO.TA1", "Tiếng Anh 1", 2),
        ("DEMO.GDTC", "Giáo dục thể chất 1", 1),
        ("DEMO.KTMT", "Kiến trúc máy tính", 3),
        ("DEMO.XSTK", "Xác suất thống kê", 3),
        ("DEMO.CSDL", "Cơ sở dữ liệu", 3),
        ("DEMO.LTW", "Lập trình web", 3),
        ("DEMO.MMT", "Mạng máy tính", 3),
        ("DEMO.ATTT", "An toàn thông tin", 3),
        ("DEMO.CTDL", "Cấu trúc dữ liệu và giải thuật", 3),
        ("DEMO.TRR", "Toán rời rạc", 3),
        ("DEMO.TA2", "Tiếng Anh 2", 2),
    ];

    /// <summary>true nếu tham số dòng lệnh yêu cầu tạo hoặc xoá dữ liệu mẫu.</summary>
    public static bool IsRequested(string[] args) => args.Contains(SeedArg) || args.Contains(RemoveArg);

    public static async Task RunAsync(IServiceProvider services, string[] args, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoDataSeeder));
        var environment = provider.GetRequiredService<IWebHostEnvironment>();
        if (!environment.IsDevelopment())
        {
            logger.LogError("Dữ liệu mẫu chỉ dùng ở môi trường Development - bỏ qua");
            return;
        }

        var db = provider.GetRequiredService<AppDbContext>();
        if (args.Contains(RemoveArg))
        {
            await RemoveAsync(db, logger, cancellationToken);
            return;
        }

        if (await db.Users.AnyAsync(u => u.UserId == Students[0].Code, cancellationToken))
        {
            logger.LogWarning("Đã có dữ liệu mẫu. Muốn tạo lại thì chạy với {RemoveArg} trước", RemoveArg);
            return;
        }

        var configuration = provider.GetRequiredService<IConfiguration>();
        var password = configuration["DemoSeed:Password"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            logger.LogError("Chưa đặt DemoSeed:Password (8-100 ký tự, có chữ và số) bằng dotnet user-secrets - bỏ qua");
            return;
        }

        var adminId = provider.GetRequiredService<IOptions<AdminSeedOptions>>().Value.UserId.Trim().ToLowerInvariant();
        if (!await db.Users.AnyAsync(u => u.UserId == adminId && u.Role == UserRoles.Admin, cancellationToken))
        {
            logger.LogError("Chưa có tài khoản quản trị {AdminId} - chạy dự án một lần với AdminSeed trước", adminId);
            return;
        }

        var today = DateOnly.FromDateTime(provider.GetRequiredService<TimeProvider>().GetVietnamNow());
        var semesters = await db.Semesters.AsNoTracking().OrderBy(s => s.StartDate).ToListAsync(cancellationToken);
        var currentIndex = semesters.FindIndex(s => s.StartDate <= today && s.EndDate >= today);
        if (currentIndex < 2 || currentIndex == semesters.Count - 1)
        {
            logger.LogError("Cần có học kỳ hiện tại, 2 học kỳ trước và 1 học kỳ sau trong bảng semesters - bỏ qua");
            return;
        }
        var current = semesters[currentIndex];
        var next = semesters[currentIndex + 1];
        var past1 = semesters[currentIndex - 2];
        var past2 = semesters[currentIndex - 1];

        // Các service tự mở transaction riêng nên không bọc chung một transaction.
        // Lỗi giữa chừng: chạy --remove-demo rồi chạy lại --seed-demo.

        // 1. Sinh viên mẫu, đã kích hoạt (không gửi email xác thực)
        var hasher = provider.GetRequiredService<IPasswordHasher<User>>();
        foreach (var (code, name) in Students)
        {
            var info = StudentAccountRules.Parse(code);
            var user = new User
            {
                UserId = code,
                Email = StudentAccountRules.SchoolEmailOf(code),
                FullName = name,
                Role = UserRoles.Student,
                Status = UserStatuses.Active,
                StudentProfile = new StudentProfile { Major = info.MajorName, Cohort = info.Cohort, ClassName = info.ClassName },
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }
        await db.SaveChangesAsync(cancellationToken);

        // 2. Môn học
        var courseService = provider.GetRequiredService<ICourseService>();
        var courseIds = new Dictionary<string, int>();
        foreach (var (code, name, credits) in Courses)
        {
            var course = await courseService.CreateAsync(adminId, new CourseRequest
            {
                Code = code, Name = name, Credits = credits, CountsTowardGpa = !GradeRules.LooksNonGpa(name),
            }, cancellationToken);
            courseIds[code] = course.Id;
        }

        // 3. Lớp học phần: 4 lớp học kỳ hiện tại, 3 lớp học kỳ sau (CTDL và TRR cố ý trùng giờ)
        var sectionService = provider.GetRequiredService<ISectionService>();
        async Task<int> Section(Semester semester, string course, string lecturer, params (byte Day, byte From, byte To, byte W1, byte W2, string Room)[] sessions)
        {
            var weeks = (byte)SemesterRules.WeeksBetween(semester.StartDate, semester.EndDate);
            var created = await sectionService.CreateAsync(adminId, new SectionRequest
            {
                SemesterId = semester.SemesterId,
                CourseId = courseIds[course],
                SectionCode = $"{SectionPrefix}{course[CoursePrefix.Length..]}-01",
                LecturerName = lecturer,
                Sessions = sessions.Select(s => new SessionRequest
                {
                    DayOfWeek = s.Day, StartPeriod = s.From, EndPeriod = s.To, Room = s.Room,
                    SessionType = SectionRules.SessionTypes.Theory,
                    StartWeek = s.W1, EndWeek = Math.Min(s.W2, weeks),
                }).ToList(),
            }, cancellationToken);
            return created.Id;
        }

        var currentSections = new List<int>
        {
            await Section(current, "DEMO.CSDL", "Phạm Văn Hưng", (2, 1, 3, 1, 15, "TA1-301")),
            await Section(current, "DEMO.LTW", "Đỗ Thị Lan", (3, 4, 6, 1, 15, "TA1-402"), (5, 1, 3, 5, 15, "Phòng máy 2")),
            await Section(current, "DEMO.MMT", "Hoàng Văn Nam", (4, 7, 9, 1, 15, "TA2-201")),
            await Section(current, "DEMO.ATTT", "Vũ Thị Mai", (6, 1, 3, 1, 15, "TA1-305")),
        };
        var ctdl = await Section(next, "DEMO.CTDL", "Ngô Văn Long", (2, 1, 3, 1, 15, "TA1-301"));
        var trr = await Section(next, "DEMO.TRR", "Bùi Thị Hoa", (2, 2, 4, 1, 15, "TA2-105"));
        await Section(next, "DEMO.TA2", "Nguyễn Thị Thảo", (4, 10, 12, 1, 15, "TA1-201"));

        // 4. Thời khoá biểu học kỳ hiện tại (như đã lấy từ QLĐT) cho mọi sinh viên mẫu
        var now = provider.GetRequiredService<TimeProvider>().GetVietnamNow();
        foreach (var (code, _) in Students)
        {
            db.StudentTimetables.Add(new StudentTimetable
            {
                StudentId = code,
                SemesterId = current.SemesterId,
                SyncedAt = now,
                CreatedAt = now,
                Sections = currentSections.Select(id => new StudentTimetableSection { SectionId = id }).ToList(),
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        var an = Students[0].Code;
        var ha = Students[1].Code;

        // 5. Lịch cá nhân học kỳ hiện tại
        var weeksNow = (byte)SemesterRules.WeeksBetween(current.StartDate, current.EndDate);
        await provider.GetRequiredService<IScheduleService>().AddPersonalAsync(an, current.SemesterId, new CustomCourseRequest
        {
            Name = "CLB tiếng Anh",
            Note = "Hội trường A",
            Sessions = [new SessionRequest { DayOfWeek = 7, StartPeriod = 1, EndPeriod = 3, StartWeek = 1, EndWeek = weeksNow }],
        }, cancellationToken);

        // 6. Phương án lập lịch học kỳ sau: 2 lớp trùng giờ + 1 lịch học ngoài
        var planService = provider.GetRequiredService<IPlanService>();
        var plan = await planService.CreateAsync(an, new CreatePlanRequest { SemesterId = next.SemesterId, Name = "Phương án 1" }, cancellationToken);
        await planService.AddSectionAsync(an, plan.Id, new AddPlanSectionRequest { SectionId = ctdl }, cancellationToken);
        await planService.AddSectionAsync(an, plan.Id, new AddPlanSectionRequest { SectionId = trr }, cancellationToken);
        await planService.AddCustomCourseAsync(an, plan.Id, new CustomCourseRequest
        {
            Name = "Học tiếng Anh ở trung tâm",
            Sessions = [new SessionRequest { DayOfWeek = 3, StartPeriod = 13, EndPeriod = 15, StartWeek = 1, EndWeek = 15 }],
        }, cancellationToken);

        // 7. Bảng điểm: 2 học kỳ trước đủ điểm (có 1 môn trượt vì điểm thi < 2), học kỳ này mới có điểm quá trình
        var gradeService = provider.GetRequiredService<IStudentCourseService>();
        async Task Grade(string student, Semester semester, string course, decimal? tp1, decimal? tp2, decimal? exam) =>
            await gradeService.CreateAsync(student, new SaveStudentCourseRequest
            {
                CourseId = courseIds[course], SemesterId = semester.SemesterId, TP1 = tp1, TP2 = tp2, FinalExam = exam,
            }, cancellationToken);

        foreach (var (code, _) in Students)
        {
            await Grade(code, past1, "DEMO.LTCB", 8.5m, 8m, 8m);
            await Grade(code, past1, "DEMO.TA1", 7m, 6m, 5.5m);
            await Grade(code, past1, "DEMO.GDTC", 9m, 9m, 8m);
            await Grade(code, past2, "DEMO.XSTK", 8m, 9m, 9m);
            await Grade(code, past2, "DEMO.KTMT", code == ha ? 6m : 7m, 7m, code == ha ? 1.5m : 6.5m);
            await Grade(code, current, "DEMO.CSDL", 8m, 7.5m, null);
        }

        // 8. Nhắc lịch, thông báo chung, góp ý
        await provider.GetRequiredService<IReminderService>().UpdateSettingsAsync(an, new UpdateReminderSettingsRequest
        {
            IsEnabled = true, MinutesBefore = 30, Channel = ReminderRules.Channels.Web,
        }, cancellationToken);

        await provider.GetRequiredService<IAnnouncementService>().CreateAsync(adminId, new CreateAnnouncementRequest
        {
            Audience = AnnouncementRules.Audiences.Cohort,
            TargetValue = "CT99",
            Title = "Lịch thi giữa kỳ môn Cơ sở dữ liệu",
            Content = "Thi giữa kỳ vào tiết 1-3 thứ Hai tuần 8, phòng TA1-301.\nSinh viên mang thẻ sinh viên khi vào phòng thi.",
        }, cancellationToken);

        var feedbackService = provider.GetRequiredService<IFeedbackService>();
        var answered = await feedbackService.CreateAsync(ha, new CreateFeedbackRequest
        {
            Category = FeedbackRules.Categories.Bug,
            Title = "Không thấy lịch học buổi tối",
            Content = "Trang Lịch học không hiện lớp học tiết 13-15 trên điện thoại.",
        }, cancellationToken);
        await feedbackService.AdminUpdateAsync(adminId, answered.Id, new UpdateFeedbackRequest
        {
            Status = FeedbackRules.Statuses.Resolved,
            Reply = "Đã sửa lỗi hiển thị tiết buổi tối. Bạn tải lại trang để xem.",
        }, cancellationToken);
        await feedbackService.CreateAsync(an, new CreateFeedbackRequest
        {
            Category = FeedbackRules.Categories.Suggestion,
            Title = "Thêm xuất lịch học ra ảnh",
            Content = "Mong có nút lưu lịch tuần thành ảnh để đặt làm hình nền điện thoại.",
        }, cancellationToken);

        logger.LogInformation("Đã tạo dữ liệu mẫu: {Count} sinh viên ({Codes}), học kỳ hiện tại {Current}, học kỳ sau {Next}",
            Students.Length, string.Join(", ", Students.Select(s => s.Code)), current.Name, next.Name);
    }

    private static async Task RemoveAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Xoá sinh viên mẫu: phương án, thời khoá biểu, lịch cá nhân, điểm, góp ý, thông báo... xoá theo (cascade)
        var students = await db.Users
            .Where(u => u.Role == UserRoles.Student && EF.Functions.Like(u.UserId, DemoCohortLike))
            .ExecuteDeleteAsync(cancellationToken);
        var announcements = await db.Announcements
            .Where(a => a.Audience == AnnouncementRules.Audiences.Cohort && (a.TargetValue == "CT99" || a.TargetValue == "AT99"))
            .ExecuteDeleteAsync(cancellationToken);

        // Lớp học phần mẫu (cùng các buổi học), sau đó môn học mẫu
        var sectionIds = await db.CourseSections.Where(s => s.SectionCode.StartsWith(SectionPrefix)).Select(s => s.SectionId).ToListAsync(cancellationToken);
        await db.SectionSessions.Where(s => sectionIds.Contains(s.SectionId)).ExecuteDeleteAsync(cancellationToken);
        var sections = await db.CourseSections.Where(s => sectionIds.Contains(s.SectionId)).ExecuteDeleteAsync(cancellationToken);
        var courses = await db.Courses.Where(c => c.Code != null && c.Code.StartsWith(CoursePrefix)).ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Đã xoá dữ liệu mẫu: {Students} sinh viên, {Sections} lớp, {Courses} môn, {Announcements} thông báo chung",
            students, sections, courses, announcements);
    }
}
