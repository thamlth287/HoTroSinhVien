using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng schedule_plans (D4).</summary>
public class SchedulePlanConfiguration : IEntityTypeConfiguration<SchedulePlan>
{
    public void Configure(EntityTypeBuilder<SchedulePlan> builder)
    {
        builder.ToTable("schedule_plans");

        builder.HasKey(p => p.PlanId);
        builder.Property(p => p.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(p => p.Name).HasMaxLength(PlanRules.NameMaxLength);
        builder.Property(p => p.Note).HasMaxLength(PlanRules.NoteMaxLength);
        // KHÔNG đặt HasDefaultValue cho is_primary (cột bool): EF coi false là "chưa gán".
        builder.Property(p => p.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(p => p.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá tài khoản -> xoá phương án (dữ liệu riêng của SV, một đường CASCADE từ users)
        builder.HasOne(p => p.Student).WithMany()
            .HasForeignKey(p => p.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Danh mục: xoá học kỳ đang có phương án sẽ bị chặn (547)
        builder.HasOne(p => p.Semester).WithMany()
            .HasForeignKey(p => p.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);

        // Tên phương án không trùng trong một học kỳ của một SV
        builder.HasIndex(p => new { p.StudentId, p.SemesterId, p.Name }).IsUnique();

        // Tối đa MỘT phương án chính / SV / học kỳ (filtered unique index).
        // Đặt tên riêng vì cùng cột với index phương án QLĐT bên dưới (không đặt tên thì EF gộp làm một).
        builder.HasIndex(p => new { p.StudentId, p.SemesterId }, "ux_schedule_plans_primary")
            .IsUnique()
            .HasFilter("is_primary = 1");

        builder.HasIndex(p => p.SemesterId);

        // D4.5 - Phương án đã có đều do SV tự lập -> mặc định MANUAL
        builder.Property(p => p.Source).HasMaxLength(10).IsUnicode(false).HasDefaultValue(PlanRules.Sources.Manual);
        builder.Property(p => p.SyncedAt).HasColumnType("datetime2(0)");

        // Tối đa MỘT phương án QLĐT / SV / học kỳ
        builder.HasIndex(p => new { p.StudentId, p.SemesterId }, "ux_schedule_plans_qldt")
            .IsUnique()
            .HasFilter("source = 'QLDT'");
    }
}
