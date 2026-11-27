using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace HoTroSinhVien.Data;

/// <summary>Chèn hàng loạt bằng SqlBulkCopy, tên bảng/cột lấy từ mô hình EF.
/// Dùng cho dữ liệu lớn (VD 10.000 dòng điểm của một file PDF): EF chèn từng gói 42 dòng (~240 lượt gửi),
/// SqlBulkCopy gửi một luồng. Chạy trong giao dịch hiện tại của DbContext nếu có. Khoá chính tự tăng do SQL Server cấp
/// (không đọc lại vào đối tượng); vẫn kiểm tra CHECK và khoá ngoại.</summary>
public static class BulkInsertExtensions
{
    public static async Task BulkInsertAsync<T>(this AppDbContext db, IReadOnlyCollection<T> rows, CancellationToken cancellationToken)
        where T : class
    {
        if (rows.Count == 0)
        {
            return;
        }

        var entity = db.Model.FindEntityType(typeof(T))
                     ?? throw new InvalidOperationException($"{typeof(T).Name} không có trong mô hình EF.");
        var tableName = entity.GetTableName()!;
        var store = StoreObjectIdentifier.Table(tableName, entity.GetSchema());

        // Bỏ khoá chính tự tăng và cột do máy chủ tính (rowversion); cột có giá trị mặc định vẫn ghi giá trị của đối tượng
        var columns = entity.GetProperties()
            .Where(p => p.PropertyInfo is not null)
            .Where(p => !(p.IsPrimaryKey() && p.ValueGenerated == ValueGenerated.OnAdd))
            .Where(p => p.ValueGenerated != ValueGenerated.OnAddOrUpdate)
            .Select(p => (Property: p, Column: p.GetColumnName(store)!))
            .ToList();

        using var table = new DataTable();
        foreach (var (property, column) in columns)
        {
            table.Columns.Add(column, Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType);
        }
        foreach (var row in rows)
        {
            table.Rows.Add(columns.Select(c => c.Property.PropertyInfo!.GetValue(row) ?? DBNull.Value).ToArray());
        }

        var connection = (SqlConnection)db.Database.GetDbConnection();
        var transaction = (SqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction();
        var opened = false;
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
            opened = true;
        }

        try
        {
            using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction)
            {
                DestinationTableName = entity.GetSchema() is { } schema ? $"[{schema}].[{tableName}]" : $"[{tableName}]",
                BatchSize = 5000,
                BulkCopyTimeout = 300
            };
            foreach (var (_, column) in columns)
            {
                bulk.ColumnMappings.Add(column, column);
            }
            await bulk.WriteToServerAsync(table, cancellationToken);
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }
}
