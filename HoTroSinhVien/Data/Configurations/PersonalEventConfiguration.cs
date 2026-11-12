using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng personal_events và personal_event_sessions (D5.1).</summary>
public class PersonalEventConfiguration : IEntityTypeConfiguration<PersonalEvent>
{
    public void Configure(EntityTypeBuilder<PersonalEvent> builder)
    {
        builder.ToTable("personal_events");

        builder.HasKey(e => e.EventId);
        builder.Property(e => e.StudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(e => e.Name).HasMaxLength(PlanRules.CustomNameMaxLength);
        builder.Property(e => e.Note).HasMaxLength(PlanRules.NoteMaxLength);
        builder.Property(e => e.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(e => e.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        builder.HasOne(e => e.Student).WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Semester).WithMany()
            .HasForeignKey(e => e.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);

        // Tên không trùng trong một học kỳ của một SV
        builder.HasIndex(e => new { e.StudentId, e.SemesterId, e.Name }).IsUnique();
        builder.HasIndex(e => e.SemesterId);
    }
}

public class PersonalEventSessionConfiguration : IEntityTypeConfiguration<PersonalEventSession>
{
    public void Configure(EntityTypeBuilder<PersonalEventSession> builder)
    {
        builder.ToTable("personal_event_sessions", table =>
        {
            table.HasCheckConstraint("chk_personal_event_sessions_day",
                $"day_of_week BETWEEN {SectionRules.MinDay} AND {SectionRules.MaxDay}");
            table.HasCheckConstraint("chk_personal_event_sessions_period", "end_period >= start_period");
            table.HasCheckConstraint("chk_personal_event_sessions_week",
                $"start_week >= 1 AND end_week >= start_week AND end_week <= {SemesterRules.MaxWeeks}");
        });

        builder.HasKey(s => s.SessionId);
        builder.Property(s => s.Room).HasMaxLength(SectionRules.RoomMaxLength);

        builder.HasOne(s => s.Event).WithMany(e => e.Sessions)
            .HasForeignKey(s => s.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.StartPeriod).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ClassPeriod>().WithMany().HasForeignKey(s => s.EndPeriod).OnDelete(DeleteBehavior.NoAction);
    }
}
