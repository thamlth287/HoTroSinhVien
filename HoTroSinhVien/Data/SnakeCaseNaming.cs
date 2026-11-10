using System.Text;
using Microsoft.EntityFrameworkCore;

namespace HoTroSinhVien.Data;

/// <summary>
/// Đổi tên bảng, cột, khóa và index sang snake_case cho khớp quy ước CSDL v3.
/// VD: lớp StudentProfile -> bảng student_profiles; thuộc tính PasswordHash -> cột password_hash;
///     khóa chính -> pk_users; khóa ngoại -> fk_student_profiles_user_id; index duy nhất -> uq_users_email.
/// </summary>
public static class SnakeCaseNaming
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var tableName = entity.GetTableName();
            if (tableName is null)
            {
                continue; // bỏ qua kiểu không ánh xạ thành bảng
            }

            tableName = ToSnakeCase(tableName);
            entity.SetTableName(tableName);

            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));
            }

            foreach (var key in entity.GetKeys())
            {
                var columns = string.Join("_", key.Properties.Select(p => p.GetColumnName()));
                key.SetName(key.IsPrimaryKey() ? $"pk_{tableName}" : $"uq_{tableName}_{columns}");
            }

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                var columns = string.Join("_", foreignKey.Properties.Select(p => p.GetColumnName()));
                foreignKey.SetConstraintName($"fk_{tableName}_{columns}");
            }

            foreach (var index in entity.GetIndexes())
            {
                // Index được đặt tên riêng (HasIndex(..., "ten")) giữ nguyên tên đó:
                // cần khi có 2 index trên CÙNG cột nhưng khác điều kiện lọc (VD schedule_plans - D4.5).
                if (index.Name is not null)
                {
                    index.SetDatabaseName(index.Name);
                    continue;
                }

                var columns = string.Join("_", index.Properties.Select(p => p.GetColumnName()));
                index.SetDatabaseName(index.IsUnique ? $"uq_{tableName}_{columns}" : $"ix_{tableName}_{columns}");
            }
        }
    }

    /// <summary>
    /// "StudentProfiles" -> "student_profiles", "ComponentScore1" -> "component_score_1".
    /// </summary>
    public static string ToSnakeCase(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var current = name[i];
            if (i > 0 && name[i - 1] != '_')
            {
                var previous = name[i - 1];
                var startsNewWord =
                    (char.IsUpper(current) && (char.IsLower(previous) || char.IsDigit(previous)))
                    || (char.IsUpper(current) && char.IsUpper(previous)
                        && i + 1 < name.Length && char.IsLower(name[i + 1]))
                    || (char.IsDigit(current) && char.IsLetter(previous));
                if (startsNewWord)
                {
                    builder.Append('_');
                }
            }

            builder.Append(char.ToLowerInvariant(current));
        }

        return builder.ToString();
    }
}
