using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng class_periods (D3). Giờ tiết là GIẢ ĐỊNH theo thiết kế v3 - cần đối chiếu giờ thật của KMA.</summary>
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
            Period(1, 7, 0, 7, 50), Period(2, 7, 55, 8, 45), Period(3, 8, 50, 9, 40), Period(4, 9, 50, 10, 40),
            Period(5, 10, 45, 11, 35), Period(6, 11, 40, 12, 30), Period(7, 12, 45, 13, 35), Period(8, 13, 40, 14, 30),
            Period(9, 14, 35, 15, 25), Period(10, 15, 35, 16, 25), Period(11, 16, 30, 17, 20), Period(12, 17, 25, 18, 15),
            Period(13, 18, 30, 19, 20), Period(14, 19, 25, 20, 15), Period(15, 20, 20, 21, 10), Period(16, 21, 15, 22, 5));
    }

    private static ClassPeriod Period(byte no, int h1, int m1, int h2, int m2) =>
        new() { PeriodNo = no, StartTime = new TimeOnly(h1, m1), EndTime = new TimeOnly(h2, m2) };
}
