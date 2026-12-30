# Giai đoạn 8 — Giải thích kế hoạch GPA (FR-13)

## Kết quả trên máy 1

Nhánh `ThemAI`, nền `d5fe30e` cùng các thay đổi chưa commit. Build thành công. 267 kiểm thử .NET đạt, 1 bài Ollama thật bỏ qua, 30/30 kiểm thử JavaScript đạt. Còn cảnh báo NU1903 của Microsoft.Bcl.Cryptography 10.0.2.

Đã chạy `node tests/fr13.mjs` với SQL Express thử và Chrome headless. API trả báo cáo cho vé và bản đã lưu, từ chối dữ liệu tự khai, truy cập chéo tài khoản và nguồn trọng số cũ. Bảng điểm và bảng giả lập khớp trước và sau. Trên Chrome, đoạn đầu hiển thị trước đoạn cuối, chuỗi HTML giả lập hiện nguyên văn. Sau khi xem báo cáo, lưu bản mới, tải lại và đăng nhập lại, 18 dòng vẫn khớp. Đã dừng web và dịch vụ giả lập, đổi mật khẩu thử. Không chạy migration.

Một số lượt trước hết thời gian chờ SQL hoặc tải danh sách kế hoạch. Lượt cuối đã đạt. Chưa xác định nguyên nhân độ trễ, chưa đo tốc độ hoặc đánh giá chất lượng của mô hình thật.

## Dùng trên giao diện

Trong **Giả lập GPA → GPA mục tiêu**, chọn một phương án đủ môn rồi nhấn **Giải thích kế hoạch**. Cũng có thể mở **Kế hoạch đã lưu** và bấm nút giải thích trên từng bản hoặc sau khi tính lại. Nút **Dừng** ngắt luồng tư vấn. Đọc báo cáo không ghi điểm, không đổi khóa và không tự lưu kế hoạch.

Phần đầu do backend tạo từ số liệu. Mỗi môn có mã M1, M2… để tra lời khuyên phía dưới. Báo cáo nêu GPA mục tiêu và dự kiến, tín chỉ, điểm cần đạt, vai trò, khóa, độ tương thích và chênh lệch nếu có dữ liệu. Các bản What-if mới dùng chung quy tắc phân loại với bộ tối ưu. Với bản cũ chỉ lưu nhãn thay đổi điểm, hãy tính lại để có nhãn chiến lược mới.

Hệ thống chỉ xét môn chưa học trong nhóm tự chọn còn thiếu tín chỉ và có dữ liệu đủ tin cậy. Xếp theo độ tương thích, sau đó theo điểm dự kiến, kỳ trong khung và ID môn. Cần kiểm tra lịch mở lớp và điều kiện đăng ký trước khi chọn. Chế độ dùng trọng số đề xuất có cảnh báo riêng.

## Dữ liệu và API

`POST /api/optimization-plans/report` yêu cầu JWT sinh viên. Gửi đúng một trường, ví dụ `{"planId":12}` cho bản đã lưu hoặc `{"ticket":"<GUID>"}` cho bản xem trước. Vé có hạn 15 phút. Server đối chiếu chủ sở hữu, từ chối dữ liệu cũ và không nhận GPA tự khai. Kết quả là luồng văn bản UTF-8, không lưu cache. Báo cáo dùng chung giới hạn tần suất với ruby-chat.

Ollama chạy trên máy đặt backend, tại `http://127.0.0.1:11434/api/generate`. Lời nhắc dùng mã môn tạm, số liệu, cờ và nhãn do hệ thống chọn. Không đưa tên sinh viên, mã sinh viên, JWT, tên môn, tên kỹ năng hay ghi chú vào lời nhắc. Dùng mô hình đã tải cục bộ. Khi chưa cấu hình, mất kết nối, phản hồi lỗi, bị cắt hoặc quá 90 giây, vẫn có số liệu để đối chiếu. Lời khuyên do mô hình tạo cần được kiểm tra trước khi sử dụng.

## Chuyển sang máy 2

Chuyển bản làm việc gồm cả tệp chưa commit trong `HoTroSinhVien`, `HoTroSinhVien.Tests`, `tests` và solution. Giữ tài nguyên CSV nhúng của dự án. Không chuyển user-secrets, mật khẩu, bảng điểm cá nhân, thư mục bin/obj hoặc database thật. Giai đoạn này không cần sửa hay chạy Rasa.

### Thử mô hình thật độc lập với SQL

Từ thư mục solution, dùng .NET 10 và Ollama đã có mô hình cục bộ. Chọn đúng tên hiện trong `ollama list`. Ví dụ dưới đây dùng qwen3:4b nếu máy đã tải bản này.

```powershell
ollama list
$env:FR13_TEST_MODEL = "qwen3:4b"
dotnet test HoTroSinhVien.Tests --filter "FullyQualifiedName~OllamaLiveTests" --logger "console;verbosity=detailed"
```

Bài thử dùng hai môn giả. Nếu chỉ nhận báo cáo số liệu hoặc luồng kết thúc bất thường, bài thử phải thất bại. Khi không đặt biến FR13_TEST_MODEL, xUnit bỏ qua bài thử này. Để chạy ứng dụng thường trên máy 2, cấu hình `$env:Ollama__Model = $env:FR13_TEST_MODEL` trong cửa sổ khởi động backend.

### Kiểm thử toàn hệ thống trên Windows

Cần SQL Express cục bộ, Node.js, Chrome và Playwright cho Node. Nếu Playwright cài bên ngoài dự án, đặt NODE_PATH tới thư mục node_modules chứa playwright. Dùng riêng database thử `HoTroSinhVien_SkillTest_1797332037387` trên `.\SQLEXPRESS`, đã áp dụng migration đến AddOptimizationPlans và có thang điểm, danh mục kỹ năng. Bộ thử không tự tạo database hoặc chạy migration.

```powershell
dotnet build tests/FR09Fixture
node tests/fr13.mjs
```

Giữ FR13_TEST_MODEL để chạy mô hình thật. Muốn dùng giả lập, bỏ biến bằng `Remove-Item Env:FR13_TEST_MODEL -ErrorAction SilentlyContinue` rồi chạy lại khi cổng 11434 trống. Cổng 5297 dành cho backend thử. Bộ thử tạo hai hồ sơ FR12 nếu thiếu, thêm học kỳ mẫu nếu chưa có học kỳ, ghi kế hoạch thử và nhật ký. Khi kết thúc, bộ thử dừng backend và thay mật khẩu thử ngẫu nhiên.

Kiểm tra thủ công trên máy 2 xem câu trả lời tiếng Việt có dùng đúng mã môn, vai trò và điểm đã cho hay không. Thử cả trường hợp thiếu bằng chứng và không có môn tự chọn phù hợp. Kiểm thử luồng dữ liệu không thể xác nhận chất lượng tư vấn của một mô hình cụ thể.
