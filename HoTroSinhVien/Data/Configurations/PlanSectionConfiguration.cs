using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng plan_sections (D4).</summary>
public class PlanSectionConfiguration : IEntityTypeConfiguration<PlanSection>
{
    public void Configure(EntityTypeBuilder<PlanSection> builder)
    {
        builder.ToTable("plan_sections");

        // Một lớp chỉ xuất hiện 1 lần trong 1 phương án
        builder.HasKey(ps => new { ps.PlanId, ps.SectionId });
        builder.Property(ps => ps.AddedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá phương án -> xoá các lớp đã chọn
        builder.HasOne(ps => ps.Plan).WithMany(p => p.Sections)
            .HasForeignKey(ps => ps.PlanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Lớp học phần là danh mục: Admin xoá lớp đang nằm trong phương án sẽ bị chặn (547 -> 409, đã xử lý ở SectionService)
        builder.HasOne(ps => ps.Section).WithMany()
            .HasForeignKey(ps => ps.SectionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(ps => ps.SectionId);
    }
}
