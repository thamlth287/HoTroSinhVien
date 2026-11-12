using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Data;

/// <summary>
/// Cầu nối giữa C# và SQL Server. Mỗi DbSet tương ứng một bảng.
/// Đăng ký vào DI (Scoped) trong Program.cs - mỗi request HTTP dùng một AppDbContext riêng.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    // ===== Nhóm A: tài khoản =====
    public DbSet<User> Users => Set<User>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();
    // ===== Nhóm D: thời khoá biểu =====
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<GradeConversion> GradeConversions => Set<GradeConversion>();
    public DbSet<StudentCourse> StudentCourses => Set<StudentCourse>();
    public DbSet<ClassPeriod> ClassPeriods => Set<ClassPeriod>();
    public DbSet<CourseSection> CourseSections => Set<CourseSection>();
    public DbSet<SectionSession> SectionSessions => Set<SectionSession>();
    public DbSet<SchedulePlan> SchedulePlans => Set<SchedulePlan>();
    public DbSet<PlanSection> PlanSections => Set<PlanSection>();
    public DbSet<PlanCustomCourse> PlanCustomCourses => Set<PlanCustomCourse>();
    public DbSet<PlanCustomSession> PlanCustomSessions => Set<PlanCustomSession>();
    public DbSet<StudentRegistrationCourse> StudentRegistrationCourses => Set<StudentRegistrationCourse>();
    public DbSet<StudentTimetable> StudentTimetables => Set<StudentTimetable>();
    public DbSet<StudentTimetableSection> StudentTimetableSections => Set<StudentTimetableSection>();
    public DbSet<PersonalEvent> PersonalEvents => Set<PersonalEvent>();
    public DbSet<PersonalEventSession> PersonalEventSessions => Set<PersonalEventSession>();
    public DbSet<ReminderSetting> ReminderSettings => Set<ReminderSetting>();
    public DbSet<Notification> Notifications => Set<Notification>();
    // ===== Nhật ký & thống kê =====
    public DbSet<LoginHistory> LoginHistories => Set<LoginHistory>();
    public DbSet<ApiRequestLog> ApiRequestLogs => Set<ApiRequestLog>();
    public DbSet<VisitorPresence> VisitorPresences => Set<VisitorPresence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Collation của database: so sánh không phân biệt hoa thường, sắp xếp đúng tiếng Việt (giống v3)
        modelBuilder.UseCollation("Vietnamese_100_CI_AS");

        // Nạp MỌI lớp IEntityTypeConfiguration<T> trong thư mục Data/Configurations
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Đặt SAU cùng: đổi toàn bộ tên sang snake_case theo quy ước CSDL v3
        SnakeCaseNaming.Apply(modelBuilder);
    }
}