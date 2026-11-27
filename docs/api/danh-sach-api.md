# Danh sách API - HoTroSinhVien

Sinh tự động từ tài liệu OpenAPI (`/openapi/v1.json`). Tổng cộng 112 endpoint, 19 nhóm.

Quyền: *Không cần* = gọi được khi chưa đăng nhập; *Đã đăng nhập* = sinh viên hoặc quản trị viên; *Sinh viên* / *Quản trị viên* = chỉ vai trò đó (vai trò khác nhận 403).

## Hệ thống

Kiểm tra máy chủ, đếm người đang mở trang.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/dev/test-email` | Gửi một email thử để kiểm tra cấu hình SMTP (chỉ môi trường Development) | Không cần | 200 |
| GET | `/api/health` | Trạng thái máy chủ: dùng để kiểm tra API còn chạy | Không cần | 200 |
| GET | `/api/health/test-error/{kind}` | Cố ý gây lỗi 404, 409, 422 hoặc 500 để kiểm tra cách trả lỗi (chỉ môi trường Development) | Không cần | 200 |
| POST | `/api/presence/heartbeat` | Trình duyệt báo vẫn đang mở trang (gọi định kỳ), dùng để đếm người đang trực tuyến | Không cần | 200, 400 |

## Tài khoản

Đăng ký bằng mã sinh viên, xác thực email, đăng nhập, làm mới token, đăng xuất, đổi và đặt lại mật khẩu.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/auth/register` | Đăng ký: tạo tài khoản PENDING (chưa có mật khẩu) và gửi mã xác thực tới email trường | Không cần | 201, 400, 409, 429, 503 |
| POST | `/api/auth/verify-email` | Xác thực email bằng mã 6 số và đặt mật khẩu: tài khoản PENDING → ACTIVE | Không cần | 200, 400, 404, 409, 422 |
| POST | `/api/auth/resend-verification` | Gửi lại mã xác thực email (tối đa 3 lần / 15 phút) | Không cần | 200, 404, 409, 429, 503 |
| POST | `/api/auth/login` | Đăng nhập bằng mã SV (hoặc tên Admin) + mật khẩu. Lỗi đăng nhập dùng phản hồi chung | Không cần | 200, 400, 401 |
| POST | `/api/auth/refresh` | Đổi refresh token lấy access token mới (refresh token cũ bị thu hồi, nhận refresh token mới) | Không cần | 200, 400, 401, 403 |
| POST | `/api/auth/logout` | Đăng xuất phiên hiện tại | Không cần | 200, 400 |
| POST | `/api/auth/logout-all` | Đăng xuất khỏi TẤT CẢ thiết bị | Đã đăng nhập | 200, 401 |
| GET | `/api/auth/me` | Thông tin tài khoản đang đăng nhập | Đã đăng nhập | 200, 401 |
| POST | `/api/auth/change-password` | Đổi mật khẩu | Đã đăng nhập | 200, 400, 401, 403, 422 |
| POST | `/api/auth/forgot-password` | Quên mật khẩu: nhận yêu cầu gửi mã 6 số tới email trường đủ điều kiện | Không cần | 200, 400 |
| POST | `/api/auth/reset-password` | Đặt lại mật khẩu bằng mã 6 số | Không cần | 200, 400, 422 |

## Hồ sơ

Xem và cập nhật thông tin cá nhân.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/profile` | Xem hồ sơ của mình | Đã đăng nhập | 200, 401 |
| PUT | `/api/profile` | Cập nhật hồ sơ: ngày sinh, giới tính, SĐT, lớp hành chính (ngành, khóa suy ra từ mã SV) | Đã đăng nhập | 200, 400, 401, 422 |

## Danh mục

Học kỳ, môn học, lớp học phần, khung giờ tiết học (chỉ đọc).

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/courses` | Danh sách môn học, sắp theo mã, có tìm kiếm và phân trang | Đã đăng nhập | 200, 400, 401 |
| GET | `/api/courses/{id}` | Xem một môn học | Đã đăng nhập | 200, 401, 404 |
| GET | `/api/class-periods` | Khung giờ 16 tiết | Đã đăng nhập | 200, 401 |
| GET | `/api/sections` | Danh sách lớp học phần (lọc theo học kỳ, môn, khóa, từ khoá), kèm các buổi học | Đã đăng nhập | 200, 400, 401 |
| GET | `/api/sections/cohorts` | Các khóa có lớp trong học kỳ (VD AT20, CT8, DT7), để xem TKB của khóa khác khi học lại | Đã đăng nhập | 200, 401 |
| GET | `/api/sections/{id}` | Xem một lớp học phần kèm các buổi học | Đã đăng nhập | 200, 401, 404 |
| GET | `/api/semesters` | Tất cả học kỳ, mới nhất trước | Đã đăng nhập | 200, 401 |
| GET | `/api/semesters/current` | Học kỳ đang diễn ra và tuần hiện tại | Đã đăng nhập | 200, 401, 404 |
| GET | `/api/semesters/{id}` | Xem một học kỳ | Đã đăng nhập | 200, 401, 404 |

## Lịch học

Lịch học theo tuần của học kỳ hiện tại và lịch cá nhân.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/schedule/week` | Lịch tuần (thứ Hai → Chủ nhật) chứa ngày date (yyyy-MM-dd; bỏ trống = hôm nay) | Sinh viên | 200, 400, 401, 403, 422 |
| GET | `/api/schedule/personal` | Lịch cá nhân của một học kỳ (bỏ trống semesterId = học kỳ hiện tại) và chỗ trùng giờ | Sinh viên | 200, 401, 403, 404, 422 |
| POST | `/api/schedule/personal` | Thêm lịch cá nhân (VD học tiếng Anh ngoài) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| PUT | `/api/schedule/personal/{id}` | Sửa một lịch cá nhân | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/schedule/personal/{id}` | Xoá một lịch cá nhân | Sinh viên | 200, 401, 403, 404 |

## Lập lịch học ảo

Phương án thời khoá biểu trước khi đăng ký tín chỉ, báo trùng lịch.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/plans` | Các phương án của tôi trong một học kỳ (phương án chính đứng đầu) | Sinh viên | 200, 401, 403 |
| POST | `/api/plans` | Tạo phương án trống, đặt tên trước (giao diện dùng bản nháp: xếp trước, đặt tên khi lưu) | Sinh viên | 200, 400, 401, 403, 409, 422 |
| GET | `/api/plans/{id}` | Chi tiết phương án: lớp đã chọn, buổi học, tổng tín chỉ, chỗ trùng lịch | Sinh viên | 200, 401, 403, 404 |
| PUT | `/api/plans/{id}` | Đổi tên, ghi chú (bản nháp: dùng /save; lịch QLĐT: chỉ sửa ghi chú) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/plans/{id}` | Xoá phương án, hoặc xoá bản nháp (lần sau mở trang có bản nháp trống mới) | Sinh viên | 200, 401, 403, 404 |
| POST | `/api/plans/{id}/copy` | Sao chép thành phương án mới (để thử đổi vài lớp mà không mất phương án cũ) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| POST | `/api/plans/{id}/primary` | Đặt làm phương án chính của học kỳ (phương án chính cũ thôi là chính) | Sinh viên | 200, 401, 403, 404, 422 |
| POST | `/api/plans/draft` | Bản nháp của học kỳ (chưa có thì tạo trống). Thêm/bỏ lớp, lịch cá nhân dùng các API như phương án thường | Sinh viên | 200, 400, 401, 403, 409, 422 |
| POST | `/api/plans/{id}/save` | Lưu bản nháp thành phương án (đặt tên ở bước này) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| POST | `/api/plans/{id}/copy-to-draft` | Chép một phương án vào bản nháp (thay nội dung bản nháp) để sửa rồi lưu thành phương án mới | Sinh viên | 200, 401, 403, 404, 422 |
| POST | `/api/plans/{id}/sections` | Thêm lớp học phần | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/plans/{id}/sections/{sectionId}` | Bỏ một lớp học phần khỏi phương án | Sinh viên | 200, 401, 403, 404 |
| POST | `/api/plans/{id}/custom-courses` | Thêm môn cá nhân (học thêm, câu lạc bộ, việc làm thêm…) để xem cùng các lớp của trường | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| PUT | `/api/plans/{id}/custom-courses/{customId}` | Sửa môn cá nhân (gửi lại toàn bộ danh sách buổi) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/plans/{id}/custom-courses/{customId}` | Xoá một môn cá nhân khỏi phương án | Sinh viên | 200, 401, 403, 404 |

## Lấy dữ liệu QLĐT

Đăng nhập QLĐT bằng mã sinh viên và mật khẩu (không lưu) để lấy thời khoá biểu và lớp chuẩn bị đăng ký.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/qldt/check` | Đăng nhập thử QLĐT bằng mã SV + mật khẩu QLĐT của bạn, đọc mã SV và họ tên để xác nhận | Sinh viên | 200, 400, 401, 403, 422, 429, 503 |
| POST | `/api/qldt/registration-courses/sync` | Đăng nhập QLĐT, lấy các môn bạn được đăng ký ở học kỳ QLĐT đang mở (và lớp đã đăng ký nếu có) | Sinh viên | 200, 400, 401, 403, 422, 429, 503 |
| GET | `/api/qldt/registration-courses` | Môn được đăng ký đã lấy từ QLĐT của một học kỳ (không gọi QLĐT) | Sinh viên | 200, 401, 403, 404 |
| POST | `/api/qldt/timetable/sync` | Đăng nhập QLĐT, lấy thời khoá biểu HỌC KỲ HIỆN TẠI (trang Thời khoá biểu sinh viên) để tra cứu lịch học | Sinh viên | 200, 400, 401, 403, 409, 422, 429, 503 |

## Điểm và GPA

Bảng điểm cá nhân và GPA hệ 4. Sinh viên chỉ xem; điểm do quản trị viên nhập (file PDF Khảo thí hoặc nhập tay ở mục Quản trị: điểm sinh viên).

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/gpa/dashboard` | Bảng điểm + GPA. Điểm Khảo thí được ưu tiên; môn học nhiều lần chỉ tính lần mới nhất | Sinh viên | 200, 400, 401, 403 |
| GET | `/api/gpa/semesters` | Các học kỳ (năm học + kỳ) cho bộ lọc và ô chọn học kỳ | Sinh viên | 200, 401, 403 |

## Giả lập GPA

Bản sao bảng điểm để thử sửa điểm, thêm môn dự kiến, tính điểm cần đạt cho GPA mục tiêu.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/simulation/initialize` | Tạo bảng giả lập bằng cách chép bảng điểm hiện tại (đã có thì trả bảng đang có) | Sinh viên | 200, 401, 403 |
| GET | `/api/simulation/dashboard` | Bảng giả lập + GPA + điểm cần đạt cho GPA mục tiêu. Chưa tạo bảng thì trả 404 | Sinh viên | 200, 400, 401, 403, 404 |
| POST | `/api/simulation/courses` | Thêm môn dự kiến | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| PUT | `/api/simulation/courses/{id}` | Sửa điểm thử của một môn (gửi kèm rowVersion của môn) | Sinh viên | 200, 400, 401, 403, 404, 409 |
| DELETE | `/api/simulation/courses/{id}` | Xoá một môn khỏi bảng giả lập (bảng điểm thật không đổi) | Sinh viên | 200, 400, 401, 403, 404, 409 |
| PUT | `/api/simulation/target` | Lưu GPA mục tiêu (0-4) | Sinh viên | 200, 400, 401, 403, 404, 409 |
| POST | `/api/simulation/preview` | Xem trước kết quả của nhiều thay đổi, KHÔNG lưu | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| POST | `/api/simulation/save` | Lưu nhiều thay đổi một lần (tất cả hoặc không gì) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |
| POST | `/api/simulation/reset-original` | Bỏ mọi chỉnh sửa, chép lại bảng điểm thật hiện tại (cần confirmReset = true) | Sinh viên | 200, 400, 401, 403, 404, 409, 422 |

## Nhắc lịch

Cài đặt nhắc trước giờ học.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/reminders/settings` | Cấu hình nhắc lịch hiện tại (chưa cấu hình: tắt, 30 phút, chỉ web) | Sinh viên | 200, 401, 403 |
| PUT | `/api/reminders/settings` | Bật/tắt, số phút nhắc trước (5..1440), kênh WEB \| EMAIL \| BOTH | Sinh viên | 200, 400, 401, 403 |
| POST | `/api/reminders/test` | Gửi ngay một thông báo thử theo kênh đã lưu | Sinh viên | 200, 401, 403, 429 |

## Thông báo

Hộp thông báo của người đang đăng nhập.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/notifications` | Danh sách thông báo, mới nhất trước (pageSize tối đa 50) | Đã đăng nhập | 200, 401 |
| GET | `/api/notifications/unread-count` | Số thông báo chưa đọc (cho nút Thông báo trên đầu trang) | Đã đăng nhập | 200, 401 |
| POST | `/api/notifications/{id}/read` | Đánh dấu một thông báo là đã đọc | Đã đăng nhập | 200, 401, 404 |
| POST | `/api/notifications/read-all` | Đánh dấu mọi thông báo là đã đọc | Đã đăng nhập | 200, 401 |

## Góp ý

Sinh viên gửi báo lỗi, góp ý và xem câu trả lời.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/feedbacks` | Góp ý của tôi, mới nhất trước | Sinh viên | 200, 401, 403 |
| POST | `/api/feedbacks` | Gửi góp ý (tối đa 5 góp ý trong 24 giờ) | Sinh viên | 201, 400, 401, 403, 422, 429 |
| DELETE | `/api/feedbacks/{id}` | Rút lại góp ý khi quản trị viên chưa xem (trạng thái NEW) | Sinh viên | 200, 401, 403, 404, 422 |

## Quản trị: người dùng

Danh sách tài khoản, khoá, mở khoá, mật khẩu tạm, tạo quản trị viên.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/admin/users` | Danh sách tài khoản (lọc theo vai trò, trạng thái, từ khoá; phân trang) | Quản trị viên | 200, 400, 401, 403 |
| POST | `/api/admin/admins` | Tạo Admin mới | Quản trị viên | 201, 400, 401, 403, 409 |
| POST | `/api/admin/users/{userId}/lock` | Khoá tài khoản: đăng xuất ngay khỏi mọi thiết bị | Quản trị viên | 200, 404, 409, 422 |
| POST | `/api/admin/users/{userId}/unlock` | Mở khoá tài khoản (kể cả khoá tạm 15 phút do nhập sai mật khẩu) | Quản trị viên | 200, 404, 409 |
| POST | `/api/admin/users/{userId}/temporary-password` | BR-05 - Cấp mật khẩu tạm (bắt buộc đổi ở lần đăng nhập kế tiếp) | Quản trị viên | 200, 400, 404, 409 |

## Quản trị: danh mục

Thêm, sửa, xoá học kỳ, môn học, lớp học phần; nhập từ Excel.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/admin/courses` | Thêm môn học | Quản trị viên | 201, 400, 401, 403, 409 |
| PUT | `/api/admin/courses/{id}` | Sửa môn học | Quản trị viên | 200, 400, 401, 403, 404, 409 |
| DELETE | `/api/admin/courses/{id}` | Xoá môn học (không xoá được khi đã có lớp học phần hoặc điểm) | Quản trị viên | 200, 401, 403, 404, 409 |
| POST | `/api/admin/courses/import` | Nhập môn học từ Excel (.xlsx/.xls, sheet đầu tiên) | Quản trị viên | 200, 400, 401, 403, 409, 422 |
| POST | `/api/admin/sections` | Thêm lớp học phần kèm các buổi học | Quản trị viên | 201, 400, 401, 403, 409, 422 |
| PUT | `/api/admin/sections/{id}` | Sửa lớp: gửi lại toàn bộ thông tin và danh sách buổi học | Quản trị viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/admin/sections/{id}` | Xoá lớp học phần (không xoá được khi đang có trong thời khoá biểu của sinh viên; khi đó đổi trạng thái sang Huỷ) | Quản trị viên | 200, 401, 403, 404, 409 |
| POST | `/api/admin/sections/import` | Nhập lớp học phần từ file "Lịch học toàn khóa" (.xls/.xlsx, mọi sheet) | Quản trị viên | 200, 400, 401, 403, 409, 422 |
| POST | `/api/admin/semesters` | Thêm học kỳ (bắt đầu thứ Hai, kết thúc Chủ nhật, không chồng ngày học kỳ khác) | Quản trị viên | 201, 400, 401, 403, 409 |
| PUT | `/api/admin/semesters/{id}` | Sửa học kỳ | Quản trị viên | 200, 400, 401, 403, 404, 409 |
| DELETE | `/api/admin/semesters/{id}` | Xoá học kỳ (không xoá được khi đã có lớp học phần hoặc điểm) | Quản trị viên | 200, 401, 403, 404, 409 |

## Quản trị: thông báo chung

Gửi thông báo tới sinh viên theo tất cả, ngành hoặc khóa.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/admin/announcements/audiences` | Các đối tượng có thể gửi (tất cả, theo ngành, theo khóa) kèm số sinh viên | Quản trị viên | 200, 401, 403 |
| GET | `/api/admin/announcements` | Thông báo đã gửi, mới nhất trước, kèm số người đã đọc | Quản trị viên | 200, 401, 403 |
| POST | `/api/admin/announcements` | Gửi thông báo mới tới hộp thông báo của các sinh viên thuộc đối tượng đã chọn | Quản trị viên | 201, 400, 401, 403, 422 |
| PUT | `/api/admin/announcements/{id}` | Sửa tiêu đề, nội dung; sinh viên thấy bản mới | Quản trị viên | 200, 400, 401, 403, 404 |
| DELETE | `/api/admin/announcements/{id}` | Xoá thông báo, gỡ khỏi hộp thông báo của sinh viên | Quản trị viên | 200, 401, 403, 404 |

## Quản trị: góp ý

Xem, xử lý và trả lời góp ý.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/admin/feedbacks` | Danh sách góp ý, lọc theo trạng thái, loại, từ khoá | Quản trị viên | 200, 400, 401, 403 |
| PUT | `/api/admin/feedbacks/{id}` | Đổi trạng thái, trả lời; sinh viên nhận thông báo | Quản trị viên | 200, 400, 401, 403, 404, 422 |

## Quản trị: nhập điểm

Nhập điểm chính thức từ file PDF của Khảo thí: bảng điểm, thi lại, phúc khảo, đính chính.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| POST | `/api/admin/grade-imports` | Tải file PDF lên: đọc điểm, lưu vào bảng tạm, CHƯA ghi vào bảng điểm | Quản trị viên | 200, 400, 401, 403, 409, 422 |
| GET | `/api/admin/grade-imports` | 100 đợt nhập gần nhất | Quản trị viên | 200, 401, 403 |
| GET | `/api/admin/grade-imports/{id}` | Chi tiết một đợt và các dòng (dòng lỗi lên đầu, tối đa 500 dòng) | Quản trị viên | 200, 401, 403, 404 |
| DELETE | `/api/admin/grade-imports/{id}` | Xoá đợt chưa ghi điểm | Quản trị viên | 200, 401, 403, 404, 409 |
| POST | `/api/admin/grade-imports/{id}/revalidate` | Đối chiếu lại (sau khi sửa danh mục môn, tín chỉ...) | Quản trị viên | 200, 401, 403, 404, 409 |
| POST | `/api/admin/grade-imports/{id}/commit` | Ghi điểm vào bảng điểm SV. SV chưa có tài khoản: lưu chờ, ghi khi SV xác thực email | Quản trị viên | 200, 400, 401, 403, 404, 409, 422 |

## Quản trị: điểm sinh viên

Quản trị viên nhập tay / sửa / xoá từng môn trong bảng điểm của một sinh viên, kể cả môn lấy từ file PDF Khảo thí (sửa xong thành điểm nhập tay).

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/admin/student-grades/semesters` | Các học kỳ để chọn khi nhập điểm | Quản trị viên | 200, 401, 403 |
| GET | `/api/admin/student-grades/courses` | Danh mục môn để chọn (tối đa 100 môn, tìm theo tên hoặc mã) | Quản trị viên | 200, 401, 403 |
| GET | `/api/admin/student-grades/{studentId}` | Bảng điểm + GPA của một sinh viên (lọc academicYear, termNo) | Quản trị viên | 200, 400, 401, 403, 404 |
| POST | `/api/admin/student-grades/{studentId}/courses` | Thêm môn và điểm vào bảng điểm của sinh viên | Quản trị viên | 200, 400, 401, 403, 404, 409, 422 |
| PUT | `/api/admin/student-grades/{studentId}/courses/{id}` | Sửa môn (tên, tín chỉ, học kỳ, điểm). Môn lấy từ PDF: thành điểm nhập tay, tính lại từ TP1 / TP2 / Thi | Quản trị viên | 200, 400, 401, 403, 404, 409, 422 |
| DELETE | `/api/admin/student-grades/{studentId}/courses/{id}` | Xoá môn khỏi bảng điểm (kể cả môn lấy từ PDF) | Quản trị viên | 200, 401, 403, 404, 422 |

## Quản trị: thống kê

Đăng nhập, lượt gọi API, người đang trực tuyến.

| Method | Đường dẫn | Chức năng | Quyền | Mã trả về |
|---|---|---|---|---|
| GET | `/api/admin/presence/online` | Số người đang mở trang và số tài khoản đang đăng nhập | Quản trị viên | 200, 401, 403 |
| GET | `/api/admin/stats/overview` | Tổng quan: tài khoản, đăng ký mới, đăng nhập, request, đang online | Quản trị viên | 200, 400, 401, 403 |
| GET | `/api/admin/stats/logins/daily` | Số lần đăng nhập thành công/thất bại theo ngày và lý do thất bại | Quản trị viên | 200, 400, 401, 403 |
| GET | `/api/admin/stats/logins` | Nhật ký đăng nhập chi tiết (lọc, phân trang) | Quản trị viên | 200, 400, 401, 403 |
| GET | `/api/admin/stats/endpoints` | Chức năng dùng nhiều nhất / chậm nhất / nhiều lỗi nhất | Quản trị viên | 200, 400, 401, 403 |
| GET | `/api/admin/stats/requests` | Lưu lượng request theo ngày và theo giờ (giờ cao điểm) | Quản trị viên | 200, 400, 401, 403 |
