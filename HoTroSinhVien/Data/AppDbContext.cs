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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Nạp MỌI lớp IEntityTypeConfiguration<T> trong thư mục Data/Configurations
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Đặt SAU cùng: đổi toàn bộ tên sang snake_case theo quy ước CSDL v3
        SnakeCaseNaming.Apply(modelBuilder);
    }
}