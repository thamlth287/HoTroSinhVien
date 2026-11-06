namespace HoTroSinhVien.Dtos.Courses;

/// <summary>Kết quả nhập môn học từ Excel.</summary>
/// <param name="Saved">true = đã ghi vào CSDL. false = mới kiểm tra (dryRun) hoặc file còn lỗi.</param>
/// <param name="TotalRows">Số dòng dữ liệu đọc được (không tính dòng tiêu đề, dòng trống).</param>
/// <param name="Rows">Từng dòng sau khi chuẩn hoá và hành động sẽ làm.</param>
/// <param name="Errors">Lỗi theo dòng. Còn lỗi thì KHÔNG lưu dòng nào.</param>
public record CourseImportResponse(
    bool Saved,
    int TotalRows,
    int Created,
    int Updated,
    int Unchanged,
    IReadOnlyList<CourseImportRow> Rows,
    IReadOnlyList<CourseImportError> Errors);

/// <param name="RowNumber">Số dòng trong Excel (như số bên trái màn hình Excel).</param>
/// <param name="Action">CREATE (thêm mới), UPDATE (cập nhật), UNCHANGED (giống hệt), ERROR (lỗi).</param>
public record CourseImportRow(
    int RowNumber,
    string Code,
    string Name,
    int? Credits,
    bool CountsTowardGpa,
    string Action);

public record CourseImportError(int RowNumber, string? Code, string Message);