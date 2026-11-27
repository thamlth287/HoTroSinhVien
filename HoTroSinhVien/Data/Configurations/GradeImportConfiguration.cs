using HoTroSinhVien.Common;
using HoTroSinhVien.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoTroSinhVien.Data.Configurations;

/// <summary>Cấu hình bảng grade_import_batches.</summary>
public class GradeImportBatchConfiguration : IEntityTypeConfiguration<GradeImportBatch>
{
    public void Configure(EntityTypeBuilder<GradeImportBatch> builder)
    {
        builder.ToTable("grade_import_batches", table =>
        {
            table.HasCheckConstraint("chk_grade_import_batches_type", "import_type IN ('ORIGINAL','RETAKE','CORRECTION')");
            table.HasCheckConstraint("chk_grade_import_batches_status", "status IN ('DRAFT','VALIDATED','IMPORTED')");
        });

        builder.HasKey(b => b.GradeImportBatchId);
        builder.Property(b => b.FileName).HasMaxLength(GradeImportRules.FileNameMaxLength);
        builder.Property(b => b.FileSha256).HasMaxLength(64).IsUnicode(false).IsFixedLength();
        builder.Property(b => b.ImportType).HasMaxLength(10).IsUnicode(false);
        builder.Property(b => b.Status).HasMaxLength(10).IsUnicode(false);
        builder.Property(b => b.CreatedBy).HasMaxLength(50).IsUnicode(false);
        builder.Property(b => b.ErrorMessage).HasMaxLength(GradeImportRules.ErrorMaxLength);
        builder.Property(b => b.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);
        builder.Property(b => b.ImportedAt).HasColumnType("datetime2(0)");
        builder.Property(b => b.RowVersion).IsRowVersion();

        // Cùng một file PDF không tải lên 2 lần
        builder.HasIndex(b => b.FileSha256).IsUnique();
        builder.HasIndex(b => b.SemesterId);

        builder.HasOne(b => b.Semester).WithMany()
            .HasForeignKey(b => b.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);
        // Giữ lịch sử ai đã nhập: không cho xoá tài khoản QTV còn đợt nhập
        builder.HasOne(b => b.Creator).WithMany()
            .HasForeignKey(b => b.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Cấu hình bảng grade_import_rows.</summary>
public class GradeImportRowConfiguration : IEntityTypeConfiguration<GradeImportRow>
{
    public void Configure(EntityTypeBuilder<GradeImportRow> builder)
    {
        builder.ToTable("grade_import_rows", table =>
        {
            table.HasCheckConstraint("chk_grade_import_rows_status",
                "status IN ('PENDING','VALID','INVALID','SKIPPED','IMPORTED','WAITING')");
        });

        builder.HasKey(r => r.GradeImportRowId);
        builder.Property(r => r.StudentCode).HasMaxLength(50).IsUnicode(false);
        builder.Property(r => r.StudentName).HasMaxLength(150);
        builder.Property(r => r.ClassName).HasMaxLength(50);
        builder.Property(r => r.CourseCode).HasMaxLength(CourseRules.CodeMaxLength);
        builder.Property(r => r.CourseName).HasMaxLength(CourseRules.NameMaxLength);
        builder.Property(r => r.ComponentScore1).HasColumnType("decimal(4,2)");
        builder.Property(r => r.ComponentScore2).HasColumnType("decimal(4,2)");
        builder.Property(r => r.FinalExamScore).HasColumnType("decimal(4,2)");
        builder.Property(r => r.CourseScore).HasColumnType("decimal(4,2)");
        builder.Property(r => r.LetterGrade).HasMaxLength(2).IsUnicode(false);
        builder.Property(r => r.ResultCode).HasMaxLength(20);
        builder.Property(r => r.MatchedStudentId).HasMaxLength(50).IsUnicode(false);
        builder.Property(r => r.Status).HasMaxLength(10).IsUnicode(false);
        builder.Property(r => r.ValidationErrors).HasMaxLength(GradeImportRules.ErrorMaxLength);

        // Xoá đợt nhập -> xoá các dòng của nó
        builder.HasOne(r => r.Batch).WithMany(b => b.Rows)
            .HasForeignKey(r => r.GradeImportBatchId)
            .OnDelete(DeleteBehavior.Cascade);
        // Xoá tài khoản SV: dòng PDF vẫn giữ, chỉ bỏ liên kết
        builder.HasOne(r => r.MatchedStudent).WithMany()
            .HasForeignKey(r => r.MatchedStudentId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(r => r.MatchedCourse).WithMany()
            .HasForeignKey(r => r.MatchedCourseId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(r => new { r.GradeImportBatchId, r.PageNumber, r.RowNumber }).IsUnique();
        // INCLUDE matched_student_id: đếm "SV chưa có tài khoản" của từng đợt không phải đọc cả bảng (cột raw_data_json lớn)
        builder.HasIndex(r => new { r.GradeImportBatchId, r.Status }).IncludeProperties(r => r.MatchedStudentId);
        builder.HasIndex(r => r.MatchedStudentId);
        // Tìm dòng chờ của một SV khi SV xác thực email / đăng nhập (trước đây không có chỉ mục -> đọc cả bảng)
        builder.HasIndex(r => new { r.StudentCode, r.Status });
        // Tìm theo mã SV trong một đợt (ô tìm kiếm trang Nhập điểm)
        builder.HasIndex(r => new { r.GradeImportBatchId, r.StudentCode });
        builder.HasIndex(r => r.MatchedCourseId);
    }
}

/// <summary>Cấu hình bảng grade_change_logs.</summary>
public class GradeChangeLogConfiguration : IEntityTypeConfiguration<GradeChangeLog>
{
    public void Configure(EntityTypeBuilder<GradeChangeLog> builder)
    {
        builder.ToTable("grade_change_logs", table =>
        {
            table.HasCheckConstraint("chk_grade_change_logs_type", "change_type IN ('IMPORT','CORRECTION','RETAKE')");
        });

        builder.HasKey(l => l.GradeChangeLogId);
        builder.Property(l => l.ChangeType).HasMaxLength(10).IsUnicode(false);
        builder.Property(l => l.ChangedAt).HasColumnType("datetime2(0)").HasDefaultValueSql(SqlDefaults.VietnamNow);

        // Xoá môn khỏi bảng điểm (hoặc xoá tài khoản SV) -> xoá nhật ký của môn đó
        builder.HasOne(l => l.StudentCourse).WithMany()
            .HasForeignKey(l => l.StudentCourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Batch).WithMany()
            .HasForeignKey(l => l.GradeImportBatchId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(l => new { l.StudentCourseId, l.ChangedAt });
        builder.HasIndex(l => l.GradeImportBatchId);
    }
}
