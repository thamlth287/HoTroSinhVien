using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

public class OptimizationPlanConfiguration : IEntityTypeConfiguration<OptimizationPlan>,
    IEntityTypeConfiguration<OptimizationPlanDetail>
{
    public void Configure(EntityTypeBuilder<OptimizationPlan> b)
    {
        b.ToTable("optimization_plans");
        b.Property(x=>x.StudentId).HasMaxLength(50).IsUnicode(false);
        b.Property(x=>x.Name).HasMaxLength(120);
        b.Property(x=>x.Description).HasMaxLength(2000);
        b.Property(x=>x.RowVersion).IsRowVersion();
        b.HasOne<User>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x=>x.StudentId).IsUnique().HasFilter("[is_active] = 1");
        b.HasIndex(x=>new {x.StudentId,x.RequestId}).IsUnique();
        b.HasMany(x=>x.Details).WithOne().HasForeignKey(x=>x.OptimizationPlanId);
        Precision(b);
    }

    public void Configure(EntityTypeBuilder<OptimizationPlanDetail> b)
    {
        b.ToTable("optimization_plan_details");
        b.HasIndex(x=>new {x.OptimizationPlanId,x.Position}).IsUnique();
        // Catalog and draft IDs are historical references. Deleting a draft must never delete plan rows.
        Precision(b);
    }

    private static void Precision<T>(EntityTypeBuilder<T> b) where T:class
    {
        foreach(var p in b.Metadata.GetProperties().Where(p=>p.ClrType==typeof(decimal)||p.ClrType==typeof(decimal?)))
            b.Property(p.Name).HasPrecision(38,26);
    }
}
