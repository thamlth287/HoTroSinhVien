using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

public class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> builder)
    {
        builder.ToTable("skills");
        builder.HasKey(s => s.SkillId);
        builder.Property(s => s.SkillCode).HasMaxLength(64).IsUnicode(false);
        builder.HasIndex(s => s.SkillCode).IsUnique();
        builder.Property(s => s.SkillName).HasMaxLength(160);
        builder.Property(s => s.Description).HasMaxLength(1000);
        builder.HasData(InitialSkills());
    }

    public static Skill[] InitialSkills() =>
    [
            new Skill { SkillId = 1, SkillCode = "PROGRAMMING", SkillName = "Lập trình", DisplayOrder = 1 },
            new Skill { SkillId = 2, SkillCode = "ALGORITHM", SkillName = "Thuật toán và cấu trúc dữ liệu", DisplayOrder = 2 },
            new Skill { SkillId = 3, SkillCode = "MATHEMATICS", SkillName = "Toán học và tư duy logic", DisplayOrder = 3 },
            new Skill { SkillId = 4, SkillCode = "DATABASE", SkillName = "Cơ sở dữ liệu", DisplayOrder = 4 },
            new Skill { SkillId = 5, SkillCode = "NETWORK", SkillName = "Mạng máy tính", DisplayOrder = 5 },
            new Skill { SkillId = 6, SkillCode = "SYSTEM", SkillName = "Hệ điều hành và hệ thống", DisplayOrder = 6 },
            new Skill { SkillId = 7, SkillCode = "SECURITY", SkillName = "An toàn thông tin", DisplayOrder = 7 },
            new Skill { SkillId = 8, SkillCode = "CRYPTOGRAPHY", SkillName = "Mật mã học", DisplayOrder = 8 },
            new Skill { SkillId = 9, SkillCode = "EMBEDDED", SkillName = "Hệ thống nhúng", DisplayOrder = 9 },
            new Skill { SkillId = 10, SkillCode = "SOFTWARE_ENGINEERING", SkillName = "Công nghệ phần mềm", DisplayOrder = 10 },
            new Skill { SkillId = 11, SkillCode = "ELECTRONICS", SkillName = "Điện tử và phần cứng", DisplayOrder = 11 },
            new Skill { SkillId = 12, SkillCode = "LANGUAGE", SkillName = "Ngoại ngữ", DisplayOrder = 12 }
    ];
}

public class CourseSkillWeightConfiguration : IEntityTypeConfiguration<CourseSkillWeight>
{
    public void Configure(EntityTypeBuilder<CourseSkillWeight> builder)
    {
        builder.ToTable("course_skill_weights", t => t.HasCheckConstraint(
            "chk_course_skill_weights_weight", "weight > 0 AND weight <= 1"));
        builder.HasKey(w => new { w.CourseId, w.SkillId });
        builder.HasOne<Course>().WithMany().HasForeignKey(w => w.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Skill>().WithMany().HasForeignKey(w => w.SkillId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(w => w.Weight).HasPrecision(7, 6);
        builder.Property(w => w.Source).HasMaxLength(250);
        builder.Property(w => w.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
    }
}
