# Kiểm thử tích hợp FR-09

Chạy từ thư mục chứa HoTroSinhVien.slnx trên Windows x64 với .NET 10 và SQL Server Express. Công cụ chỉ dùng database HoTroSinhVien_SkillTest_1797332037387 đã tạo ở giai đoạn 1. Database này cần có schema AddAcademicSkills, danh mục kỹ năng, thang điểm và ít nhất một học kỳ. Công cụ không chạy migration.

## Dữ liệu và phạm vi ghi

Công cụ tạo hai tài khoản thử cùng hai chương trình riêng nếu chưa có. Chạy lại sẽ đặt lại mật khẩu hai tài khoản FR09. Tất cả trọng số mới đều ở trạng thái đề xuất. Cả hai hồ sơ dùng 46 TC và 141,5 điểm có trọng số.

- CT089992 có 16 môn còn lại với tổng 48 TC. Chọn GPA 3,40 trên phạm vi mô phỏng 94 TC để kiểm tra năm phương án.
- CT089993 có 80 môn còn lại, mỗi môn 3 TC. Phép đo dùng lần lượt 10, 20, 40, 60 và 80 môn.

Trong PowerShell thứ nhất, đặt mật khẩu thử ngẫu nhiên cho cả hai tài khoản. Giữ cửa sổ này để chạy kiểm thử.

```powershell
$env:FR09_TEST_PASS = [Guid]::NewGuid().ToString("N") + "a8"
dotnet run --project tests/FR09Fixture
```

Trong PowerShell thứ hai, chạy riêng backend kiểm thử.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=HoTroSinhVien_SkillTest_1797332037387;Integrated Security=true;TrustServerCertificate=true'
dotnet run --no-launch-profile --project HoTroSinhVien -- --urls http://127.0.0.1:5297
```

Quay lại PowerShell thứ nhất. Script sẽ đăng nhập, kiểm tra tên chương trình thử, khởi tạo bảng giả lập nếu cần và thay thế hai báo cáo CSV ở thư mục hiện hành.

```powershell
node tests/grade-optimization.integration.mjs
```

Sau khi thử, dừng backend bằng Ctrl+C. Xóa biến mật khẩu khỏi phiên PowerShell bằng `Remove-Item Env:FR09_TEST_PASS`.

## Đọc số liệu

Mỗi quy mô có một lượt đầu (run 0) và 20 lượt đo sau đó. Chỉ lượt đầu của 10 môn là lần gọi tối ưu đầu tiên của tiến trình mới. Đăng nhập, tải tiến độ, khởi tạo bảng và tính kế hoạch cơ bản nằm ngoài đồng hồ HTTP. Thời gian HTTP bao gồm gửi, chờ máy chủ, đọc và giải mã JSON trên loopback. Median dùng trung bình hai giá trị giữa, p95 dùng phần tử thứ 19 của 20 giá trị tăng dần.

- fr09-performance.csv lưu thời gian theo ms. Cột prep gồm truy vấn, lập chi phí và kiểm tra phương án cơ bản. Cột model đo dựng mô hình đầu tiên. Cột solve gồm giải và xử lý đồng chi phí. Cột validate gồm kiểm tra nghiệm và tạo các dòng trả về.
- fr09-plans.csv lưu từng môn của năm phương án. Các số liệu chỉ áp dụng cho dữ liệu thử. Nỗ lực là chỉ số tương đối.

Cấu hình tùy chọn trong phần GradeOptimization của ASP.NET Core gồm MinimumSamples (3), LimitedWeight (0,5), ColdWeight (0,25), TimeLimitMs (950). Điểm sàn lấy từ AcademicIntelligence:Affinity:GradeFloor, mặc định 2,0. Môn có điểm sàn riêng chỉ được nâng ngưỡng này.


### Chạy thử FR-10

Dùng SQL Server kiểm thử riêng của FR-09. Đặt biến môi trường FR09_TEST_PASS bằng mật khẩu thử nghiệm từ 12 ký tự. Chạy `dotnet run --project tests/FR09Fixture -- --fr10` ở thư mục gốc để tạo hoặc đổi mật khẩu cho CT089994 (16 môn) và CT089995 (80 môn). Khởi động backend tại http://127.0.0.1:5297 với kết nối trỏ đúng database của fixture. Chạy `node tests/grade-scenarios.integration.mjs` để đo 21 lượt mỗi kích thước, ghi ba tệp CSV và kiểm tra kịch bản 94 TC. Lượt 0 của từng kích thước được tách khỏi 20 lượt tính median và p95. Chỉ lượt đầu của toàn bộ chuỗi là lần gọi API kịch bản đầu tiên sau khi khởi động lại backend.

Trong trang Giả lập GPA, đăng nhập CT089994, mở GPA mục tiêu, nhập 3.40 và 94 TC, chọn AI đề xuất kế hoạch, chọn Gồm cả đề xuất rồi bấm Tạo 3 kế hoạch. Trọng số của fixture chưa xác minh nên chế độ mặc định sẽ báo thiếu dữ liệu.

### FR-11 và UC-03

Dùng hai tài khoản thử FR-10 và kết nối kiểm thử ở trên. Nếu chưa có bảng giả lập, trước tiên mở trang Giả lập GPA cho từng tài khoản thử và khởi tạo bảng trong database thử. Bộ đo FR-11 chỉ đọc bảng giả lập đã có.

1. Trong PowerShell thứ nhất, đặt FR09_TEST_PASS rồi chạy `dotnet run --project tests/FR09Fixture -- --fr10`.
2. Chạy backend trên cổng 5297 trong PowerShell thứ hai với chuỗi kết nối thử ở trên. Kiểm tra đúng database trước khi đăng nhập.
3. Trong cửa sổ thứ nhất, chạy `node tests/grade-what-if.integration.mjs`. Script ghi lại các tệp fr11-what-if.csv, fr11-course-comparison.csv, fr11-performance.csv và fr11-performance-summary.csv ở thư mục hiện tại. Mỗi nhóm đo 5 lần, p95 tính theo hạng gần nhất. Với 10 môn, khóa 25% làm tròn thành 3 môn.
4. Dùng CT089994 để thử giao diện với 3,40 và 94 TC. Chọn nguồn gồm cả đề xuất và tạo kế hoạch. Bật What-if, hạ S16M019 xuống B+ và S16M020 xuống B. Kiểm tra 6 TC đã khóa, 42 TC chưa khóa và trung bình cần đạt 3,7762. Dùng Khôi phục kế hoạch gốc để bỏ thay đổi.
5. Muốn thử xung đột, chọn phương án 34 TC A và 14 TC B+, khóa một môn ở C. Chuyển sang cân đối tự do để cho phép tìm phân bổ mới.

Số mili giây trên giao diện tính từ lúc thay đổi đến khung hình tiếp sau khi cập nhật. Số liệu CSV HTTP chỉ đo yêu cầu và phản hồi. GradeWhatIf__EndpointLimitMs cấu hình thời gian còn lại dành cho bộ giải sau bước chuẩn bị, mặc định 1350 ms. Truy vấn dữ liệu chậm vẫn có thể làm tổng thời gian vượt mức này.
