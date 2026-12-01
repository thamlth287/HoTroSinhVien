using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

public sealed class ReviewSetConfiguration : IEntityTypeConfiguration<ReviewSet>
{
    public void Configure(EntityTypeBuilder<ReviewSet> builder)
    {
        builder.ToTable("review_sets");
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.OwnerId).HasMaxLength(50).IsUnicode(false);
        builder.HasIndex(x => new { x.OwnerId, x.CourseId });
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReviewAttemptConfiguration : IEntityTypeConfiguration<ReviewAttempt>
{
    public void Configure(EntityTypeBuilder<ReviewAttempt> builder)
    {
        builder.ToTable("review_attempts");
        builder.Property(x => x.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
    }
}
