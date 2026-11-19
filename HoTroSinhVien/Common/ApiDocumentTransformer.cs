using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace HoTroSinhVien.Common;

/// <summary>Thông tin chung của tài liệu API (tiêu đề, mô tả, nhóm chức năng) hiện ở đầu trang Swagger.</summary>
public sealed class ApiDocumentTransformer : IOpenApiDocumentTransformer
{
    // Thứ tự nhóm trên Swagger, kèm mô tả từng nhóm
    private static readonly (string Name, string Description)[] Groups =
    [
        ("Hệ thống", "Kiểm tra máy chủ, đếm người đang mở trang."),
        ("Tài khoản", "Đăng ký bằng mã sinh viên, xác thực email, đăng nhập, làm mới token, đăng xuất, đổi và đặt lại mật khẩu."),
        ("Hồ sơ", "Xem và cập nhật thông tin cá nhân."),
        ("Danh mục", "Học kỳ, môn học, lớp học phần, khung giờ tiết học (chỉ đọc)."),
        ("Lịch học", "Lịch học theo tuần của học kỳ hiện tại và lịch cá nhân."),
        ("Lập lịch học ảo", "Phương án thời khoá biểu trước khi đăng ký tín chỉ, báo trùng lịch."),
        ("Lấy dữ liệu QLĐT", "Đăng nhập QLĐT bằng mã sinh viên và mật khẩu (không lưu) để lấy thời khoá biểu và lớp chuẩn bị đăng ký."),
        ("Điểm và GPA", "Bảng điểm cá nhân và GPA hệ 4."),
        ("Giả lập GPA", "Bản sao bảng điểm để thử sửa điểm, thêm môn dự kiến, tính điểm cần đạt cho GPA mục tiêu."),
        ("Nhắc lịch", "Cài đặt nhắc trước giờ học."),
        ("Thông báo", "Hộp thông báo của người đang đăng nhập."),
        ("Góp ý", "Sinh viên gửi báo lỗi, góp ý và xem câu trả lời."),
        ("Quản trị: người dùng", "Danh sách tài khoản, khoá, mở khoá, mật khẩu tạm, tạo quản trị viên."),
        ("Quản trị: danh mục", "Thêm, sửa, xoá học kỳ, môn học, lớp học phần; nhập từ Excel."),
        ("Quản trị: thông báo chung", "Gửi thông báo tới sinh viên theo tất cả, ngành hoặc khóa."),
        ("Quản trị: góp ý", "Xem, xử lý và trả lời góp ý."),
        ("Quản trị: nhập điểm", "Nhập điểm chính thức từ file PDF của Khảo thí: bảng điểm, thi lại, phúc khảo, đính chính."),
        ("Quản trị: thống kê", "Đăng nhập, lượt gọi API, người đang trực tuyến."),
    ];

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "HoTroSinhVien API",
            Version = "v1",
            Description =
                "API của Hệ thống hỗ trợ sinh viên Học viện Kỹ thuật Mật mã.\n\n" +
                "**Đăng nhập:** gọi `POST /api/auth/login`, chép `accessToken` vào nút **Authorize**. " +
                "Token hết hạn sau 30 phút; dùng `POST /api/auth/refresh` với `refreshToken` để lấy token mới.\n\n" +
                "**Phân quyền:** vai trò STUDENT hoặc ADMIN lấy từ token. Nhóm *Quản trị* chỉ ADMIN gọi được (403 với sinh viên); " +
                "dữ liệu cá nhân chỉ chủ tài khoản xem được (404 với người khác).\n\n" +
                "**Lỗi:** mọi lỗi trả về dạng ProblemDetails (`application/problem+json`): 400 dữ liệu sai (kèm `errors` theo từng ô), " +
                "401 chưa đăng nhập, 403 không có quyền, 404 không tìm thấy, 409 trùng, 422 vi phạm quy tắc nghiệp vụ, " +
                "429 gọi quá nhiều lần, 503 dịch vụ ngoài (email, QLĐT) không phản hồi.\n\n" +
                "**Thời gian:** ngày giờ trong dữ liệu là giờ Việt Nam (UTC+7).",
        };

        var used = document.Paths.Values
            .SelectMany(p => p.Operations?.Values.AsEnumerable() ?? [])
            .SelectMany(o => o.Tags?.AsEnumerable() ?? [])
            .Select(t => t.Name)
            .ToHashSet();
        document.Tags = Groups
            .Where(g => used.Contains(g.Name))
            .Select(g => new OpenApiTag { Name = g.Name, Description = g.Description })
            .ToHashSet();
        return Task.CompletedTask;
    }
}
