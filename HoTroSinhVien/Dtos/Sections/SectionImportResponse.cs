namespace HoTroSinhVien.Dtos.Sections;

/// <summary>Kết quả nhập lịch học toàn khóa.</summary>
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

public record SheetSummary(string Name, int Sections, int Sessions);

/// <summary>Môn chưa có trong danh mục, sẽ được thêm (tên lấy từ tên lớp học phần).</summary>
public record ImportedCourse(string Code, string Name, int? Credits);

public record SectionImportError(string Sheet, int RowNumber, string Message);
