namespace HoTroSinhVien.Dtos.Courses;

/// <summary>Kết quả nhập môn học từ Excel.</summary>
public record CourseImportResponse(
    bool Saved,
    int TotalRows,
    int Created,
    int Updated,
    int Unchanged,
    IReadOnlyList<CourseImportRow> Rows,
    IReadOnlyList<CourseImportError> Errors);

/// <summary>Action: CREATE | UPDATE | FILL_CODE (điền mã cho môn cùng tên đang chưa có mã) | UNCHANGED | ERROR.</summary>
public record CourseImportRow(
    int RowNumber,
    string? Code,
    string Name,
    int? Credits,
    bool CountsTowardGpa,
    string Action);

public record CourseImportError(int RowNumber, string? Code, string Message);
