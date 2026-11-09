namespace HoTroSinhVien.Dtos.Sections;

/// <summary>Kết quả nhập lịch học toàn khóa.</summary>
/// <param name="Saved">true = đã ghi CSDL. false = mới kiểm tra (dryRun) hoặc file còn lỗi.</param>
/// <param name="SemesterName">Học kỳ đọc từ tiêu đề file, VD 2026_2027_1.</param>
/// <param name="Errors">Còn lỗi thì KHÔNG lưu gì.</param>
public record SectionImportResponse(
    bool Saved,
    string? SemesterName,
    int SectionsCreated,
    int SectionsUpdated,
    int SessionsTotal,
    int SectionsNotInFile,
    IReadOnlyList<SheetSummary> Sheets,
    IReadOnlyList<ImportedCourse> CoursesCreated,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SectionImportError> Errors);

/// <param name="Name">Tên sheet = nhóm khóa, VD "CT8-DT7".</param>
public record SheetSummary(string Name, int Sections, int Sessions);

/// <summary>Môn chưa có trong danh mục, sẽ được thêm (tên lấy từ tên lớp học phần).</summary>
public record ImportedCourse(string Code, string Name, int? Credits);

/// <param name="RowNumber">Số dòng trong Excel (như số bên trái màn hình Excel).</param>
public record SectionImportError(string Sheet, int RowNumber, string Message);
