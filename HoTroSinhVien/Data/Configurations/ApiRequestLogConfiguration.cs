using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>
/// Cấu hình bảng api_request_logs (nhật ký gọi API - H5, H7).
/// </summary>
public class ApiRequestLogConfiguration : IEntityTypeConfiguration<ApiRequestLog>
{
    public void Configure(EntityTypeBuilder<ApiRequestLog> builder)
    {
        builder.ToTable("api_request_logs", table =>
        {
            table.HasCheckConstraint("chk_api_request_logs_status", "status_code BETWEEN 100 AND 599");
            table.HasCheckConstraint("chk_api_request_logs_duration", "duration_ms >= 0");
        });

        builder.HasKey(l => l.ApiRequestLogId);
        
        builder.Property(l => l.UserId).HasMaxLength(50).IsUnicode(false);

        builder.Property(l => l.HttpMethod).HasMaxLength(10).IsUnicode(false);
        builder.Property(l => l.RouteTemplate).HasMaxLength(200).IsUnicode(false);
        builder.Property(l => l.OccurredAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasIndex(l => l.OccurredAt);                            // thống kê theo thời gian, xoá log cũ (BR-25)
        builder.HasIndex(l => new { l.RouteTemplate, l.OccurredAt });   // chức năng dùng nhiều nhất (H7)

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}