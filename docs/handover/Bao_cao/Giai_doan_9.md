# Giai đoạn 9 — Hỏi Ruby-bot về kế hoạch GPA (FR-14)

## Mã cần chuyển

Chuyển cả hai bản làm việc, gồm các tệp chưa commit. Không sao chép secrets, database thật, dữ liệu cá nhân hoặc môi trường ảo.

- Rasa-KMA, nhánh `main`, nền `7e7688e`. Chuyển `ruby_channel.py`, `academic_questions.py` và `tests/test_academic_questions.py` vào đúng vị trí trong dự án Rasa trên máy 2.
- HoTroSinhVien, nhánh `ThemAI`, nền `d5fe30e`. Giữ cả phần giai đoạn 1–8. Phần mới gồm `AcademicChatService.cs`, thay đổi ở RubyBotService, ChatbotController, Program, StrategyReportService, trang chatbot và bộ thử.

## Cách dùng

Đăng nhập bằng tài khoản sinh viên. Vào **GPA mục tiêu → Kế hoạch đã lưu** và chọn **Đặt làm kế hoạch đang thực hiện**. Mở Ruby-bot và thử các câu sau.

| Câu hỏi | Dữ liệu dùng để trả lời |
|---|---|
| GPA hiện tại của em là bao nhiêu? | Điểm chính thức và số tín chỉ tính GPA |
| Thế mạnh và điểm yếu của mình là gì? | Hồ sơ kỹ năng đã xác minh, tối đa ba thế mạnh và hai điểm cần cải thiện |
| Kế hoạch GPA của mình có môn nào gánh điểm? | Mục tiêu, GPA dự kiến, môn gánh điểm và phòng thủ của bản đang thực hiện |
| Mình nên học môn tự chọn nào? | Xếp hạng môn tự chọn theo quy tắc FR-13 |
| Nếu môn Mạng máy tính chỉ được C+ thì em còn đạt GPA 3,4 không? | Tính lại với môn đã nêu, giữ các khóa khác và các môn cải thiện, cân đối tự do |

Thay tên môn bằng tên đầy đủ hoặc mã môn trong kế hoạch. GPA trong câu hỏi phải trùng với mục tiêu đang áp dụng. Không tự đổi mục tiêu, không ghi kết quả What-if. Khi nguồn dữ liệu đã đổi, cần tính lại và kích hoạt phiên bản mới. Câu hỏi về GPA hiện tại và kỹ năng không cần kích hoạt kế hoạch.

### Hỏi tiếp về cùng một môn

1. Hỏi “Nếu môn Mạng máy tính được C thì sao?” để chọn môn trong kế hoạch đang thực hiện.
2. Hỏi “Còn nếu môn đó được B+ thì sao?” để tính một phương án khác cho cùng môn. Mỗi lần tính đều dựa trên bản đã lưu.
3. Hỏi “Môn đó cần đạt điểm gì?” để xem tín chỉ, mục tiêu gốc và trạng thái khóa.
4. Gửi “Quên môn vừa hỏi” để bỏ tham chiếu. Lệnh này giữ nguyên lịch sử trên trình duyệt.

Backend giữ vị trí môn, ID và phiên bản kế hoạch trong bộ nhớ tối đa 15 phút kể từ lượt nhận diện môn gần nhất. Mỗi tài khoản, phiên đăng nhập và cuộc trò chuyện có vùng nhớ riêng. Đổi kế hoạch, đổi chủ đề, hết thời gian hoặc khởi động lại backend có thể khiến Ruby yêu cầu nhập lại tên môn.

## Luồng xử lý

Ứng dụng gửi nội dung người dùng nhập và mã hội thoại đã tách theo tài khoản đến `/webhooks/rest/webhook`. Kênh RubyRestInput nhận diện các mẫu câu cá nhân trước FAQ/RAG, trả trường `custom.academic`. Backend lấy chủ tài khoản từ JWT và truy vấn lại dữ liệu ở mỗi lượt. Không đưa JWT, bảng điểm hay bản kế hoạch vào yêu cầu đến Rasa. Văn bản người dùng tự nhập vẫn được gửi tới Rasa, cần tránh gõ thông tin riêng tư. Giao diện giữ lịch sử trò chuyện trên trình duyệt theo cơ chế sẵn có.

Nhánh cá nhân dùng quy tắc tiếng Việt và số liệu do backend tính. Không cần huấn luyện lại NLU riêng cho các mẫu này. Câu ngoài phạm vi nhận diện vẫn đi theo luồng Ruby-bot cũ. Tham chiếu chỉ áp dụng cho môn vừa hỏi, chưa hỗ trợ chuỗi giả định thay đổi nhiều môn. Lời khuyên bằng Ollama vẫn có ở nút **Giải thích kế hoạch** của FR-13.

## Chạy trên máy 2

Trong Rasa-KMA, chuẩn bị môi trường và mô hình theo README của dự án. Khởi động lại dịch vụ để nạp mã Python mới.

```powershell
.\.venv\Scripts\python.exe -m unittest discover -s tests -p test_academic_questions.py
.\.venv\Scripts\python.exe start_kma.py --web
```

Ở cửa sổ khác, từ thư mục chứa HoTroSinhVien.slnx, dùng database thử và các điều kiện đã nêu trong báo cáo giai đoạn 8. Kiểm tra cổng 5297 trống. Không cần khởi động thêm backend vì bộ thử tự chạy web.

```powershell
$env:RubyBot__BaseUrl = "http://127.0.0.1:5005/"
dotnet build tests/FR09Fixture
node tests/fr13.mjs --fr14
node tests/fr13.mjs --fr14-browser
```

Chế độ `--fr14` dùng lại hai hồ sơ FR12, tạo và kích hoạt kế hoạch mẫu trên database thử, đối chiếu kết quả và đặt lại mật khẩu thử khi kết thúc. Chạy `--fr14-browser` sau khi `--fr14` thành công, với Chrome và Playwright cho Node đã cài. Không chạy migration. Khi thử giao diện thủ công, mở lại ứng dụng với cấu hình thử và tài khoản thử riêng.

## Kết quả trên máy 1

270 kiểm thử .NET đạt, 1 bài Ollama thật bỏ qua. 30 kiểm thử JavaScript và 3 kiểm thử Python đạt. Đã chạy backend, JWT, SQL Express trên `HoTroSinhVien_SkillTest_1797332037387`, bộ giải, mã RubyRestInput và bộ nhận diện Python qua lớp REST giả lập. Hai tài khoản dùng cùng mã hội thoại nhận dữ liệu riêng. Đã đối chiếu điểm, giả lập và chi tiết kế hoạch trước và sau What-if. Lượt đầu gặp lỗi đọc HTTP theo đoạn ở máy chủ giả lập và có lần SQL hết thời gian chờ. Lượt cuối đạt sau khi sửa bộ thử.

Sau khi thêm hội thoại nhiều lượt, 4/4 bài Python, 30/30 bài JavaScript và 270 bài .NET đạt, 1 bài Ollama thật bỏ qua. API xác nhận Ruby yêu cầu nhập lại tên môn khi đổi phiên, đổi cuộc trò chuyện hoặc chuyển kế hoạch. Chrome headless đã hỏi môn R15M018 ở mức C rồi đổi giả định sang B, đọc lại mục tiêu vẫn là C đã khóa, thử lệnh quên môn và tạo cuộc trò chuyện mới. Lượt đầu hết thời gian chờ khi đọc lịch sử migration. Lượt chạy lại đạt cả API và Chrome với kênh Python thật trên lớp REST giả lập. Cả hai dịch vụ thử đã dừng.

Chưa chạy máy chủ Rasa 3.6.21, action server, RAG hoặc Ollama thật trên máy 1. Build còn cảnh báo NU1903 với Microsoft.Bcl.Cryptography 10.0.2.
