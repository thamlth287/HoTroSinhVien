using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng class_periods.</summary>
public class ClassPeriodConfiguration : IEntityTypeConfiguration<ClassPeriod>
{
    public void Configure(EntityTypeBuilder<ClassPeriod> builder)
    {
        builder.ToTable("class_periods", table =>
        {
            table.HasCheckConstraint("chk_class_periods_no", $"period_no BETWEEN {SectionRules.MinPeriod} AND {SectionRules.MaxPeriod}");
            table.HasCheckConstraint("chk_class_periods_time", "end_time > start_time");
        });

        builder.HasKey(p => p.PeriodNo);
        builder.Property(p => p.PeriodNo).ValueGeneratedNever();
        builder.Property(p => p.StartTime).HasColumnType("time(0)");
        builder.Property(p => p.EndTime).HasColumnType("time(0)");

        builder.HasData(
            // Buổi sáng (Bảng 2.34)
            Period(1, 7, 0, 7, 50), Period(2, 7, 50, 8, 40), Period(3, 8, 40, 9, 30),
            Period(4, 9, 30, 10, 20), Period(5, 10, 20, 11, 10), Period(6, 11, 10, 12, 0),
            // Buổi chiều (Bảng 2.34)
            Period(7, 12, 30, 13, 20), Period(8, 13, 20, 14, 10), Period(9, 14, 10, 15, 0),
            Period(10, 15, 0, 15, 50), Period(11, 15, 50, 16, 40), Period(12, 16, 40, 17, 30),
            // Buổi tối (ngoài Bảng 2.34 - giả định)
            Period(13, 18, 0, 18, 50), Period(14, 18, 50, 19, 40), Period(15, 19, 40, 20, 30), Period(16, 20, 30, 21, 20));
    }

    private static ClassPeriod Period(byte no, int h1, int m1, int h2, int m2) =>
        new() { PeriodNo = no, StartTime = new TimeOnly(h1, m1), EndTime = new TimeOnly(h2, m2) };
}
