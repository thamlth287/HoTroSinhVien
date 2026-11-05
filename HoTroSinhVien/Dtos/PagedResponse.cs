namespace HoTroSinhVien.Dtos;

/// <summary>Kết quả có phân trang, dùng chung cho mọi danh sách.</summary>
public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}