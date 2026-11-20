# Hệ thống hỗ trợ sinh viên (HoTroSinhVien)

Đề tài Thực tập cơ sở: website hỗ trợ sinh viên Học viện Kỹ thuật Mật mã (KMA) xem lịch học, lập lịch trước khi đăng ký tín chỉ, theo dõi điểm và GPA, nhận nhắc lịch và thông báo.

Kiến trúc Client – Server: ASP.NET Core Web API xử lý nghiệp vụ và truy cập SQL Server; giao diện HTML/CSS/JavaScript nằm trong `wwwroot` của chính project API và gọi API bằng `fetch`. Trình duyệt không bao giờ kết nối thẳng tới SQL Server.

## Chức năng

| Nhóm | Chức năng |
|---|---|
| Tài khoản | Đăng ký bằng mã sinh viên + email trường, xác thực email bằng mã 6 số, đăng nhập (JWT + refresh token), quên / đổi mật khẩu, hồ sơ cá nhân |
| Lịch học | Lấy thời khoá biểu học kỳ hiện tại từ QLĐT, thêm lịch cá nhân, xem theo tuần |
| Lập lịch học ảo | Lấy các lớp chuẩn bị đăng ký từ QLĐT, xếp lớp và lịch cá nhân vào bản nháp (báo trùng lịch), xếp xong mới đặt tên và lưu thành phương án; lưu nhiều phương án để so sánh |
| Điểm và GPA | Bảng điểm, tính GPA hệ 4 theo quy chế KMA (môn học lại chỉ tính lần mới nhất), điểm chính thức do quản trị viên nhập từ file PDF của Khảo thí, bảng giả lập GPA để thử điểm và tính điểm cần đạt cho GPA mục tiêu |
| Nhắc lịch, thông báo | Nhắc trước giờ học qua web / email (dịch vụ chạy nền), thông báo chung của quản trị viên |
| Góp ý | Sinh viên gửi báo lỗi / góp ý, quản trị viên xử lý và trả lời |
| Quản trị | Người dùng (khoá, mở khoá, mật khẩu tạm, tạo quản trị viên), học kỳ, môn học, lớp học phần, nhập điểm từ PDF, thống kê truy cập |

## Công nghệ

- .NET 10, ASP.NET Core Web API, Entity Framework Core 10 (code-first, migration)
- Microsoft SQL Server
- Xác thực JWT Bearer, mật khẩu băm bằng `PasswordHasher` của ASP.NET Core Identity
- HTML, CSS, JavaScript (ES module), không dùng framework giao diện
- Gửi email qua Gmail SMTP
- Đọc file PDF điểm của Khảo thí: thư viện PdfPig (`PdfPig` 0.1.16, giấy phép Apache 2.0), lấy từng chữ kèm toạ độ để dựng lại bảng
- Kiểm thử: xUnit (unit test), Postman / Newman (kiểm thử API)

## Cấu trúc thư mục

```
ThucTapCoSo/
├── HoTroSinhVien.slnx
├── HoTroSinhVien/                 Project Web API
│   ├── Controllers/               Nhận request, gọi Service (Controllers/Admin: API quản trị)
│   ├── Services/                  Nghiệp vụ, chia theo module
│   ├── Dtos/                      Dữ liệu vào / ra của API, kèm kiểm tra đầu vào
│   ├── Entities/                  Lớp ánh xạ bảng
│   ├── Data/                      AppDbContext, cấu hình bảng (Configurations), seed
│   ├── Migrations/                Lịch sử thay đổi CSDL
│   ├── Middleware/, Exceptions/   Xử lý lỗi dùng chung (ProblemDetails)
│   ├── Common/, Options/          Quy tắc nghiệp vụ, lớp cấu hình
│   └── wwwroot/                   Giao diện web
├── HoTroSinhVien.Tests/           Unit test xUnit
└── tests/postman/                 Bộ kiểm thử API (collection + environment)
```

## Yêu cầu

- .NET SDK 10
- SQL Server 2019 trở lên (Express / Developer đều được) và SQL Server Management Studio
- Công cụ EF Core: `dotnet tool install --global dotnet-ef`
- Một tài khoản Gmail có bật xác minh 2 bước để tạo App Password (dùng gửi mã xác thực, nhắc lịch)
- JetBrains Rider hoặc Visual Studio (không bắt buộc)

## Cài đặt

Các lệnh chạy trong PowerShell hoặc Terminal của Rider.

### 1. Lấy mã nguồn

```powershell
git clone https://github.com/thamlth287/HoTroSinhVien giThucTapCoSo
cd ThucTapCoSo
```

### 2. Cấu hình bí mật bằng user-secrets

Mật khẩu SQL Server, khoá ký JWT và mật khẩu Gmail **không** nằm trong mã nguồn hay `appsettings.json`. Khi phát triển, chúng được lưu bằng `dotnet user-secrets` (nằm ngoài thư mục dự án, không bị đưa lên Git).

Đứng ở thư mục `ThucTapCoSo\HoTroSinhVien`:

```powershell
# Chuỗi kết nối SQL Server (ví dụ dùng Windows Authentication, máy có SQL Server mặc định)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=HoTroSinhVienDb;Trusted_Connection=True;TrustServerCertificate=True"

# Khoá ký JWT: chuỗi Base64 ngẫu nhiên 32 byte
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Fill($b)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($b))

# Khoá băm mã xác thực 6 số (HMAC): một chuỗi Base64 ngẫu nhiên 32 byte khác
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Fill($b)
dotnet user-secrets set "VerificationCode:HmacSecret" ([Convert]::ToBase64String($b))

# Gmail gửi thư (App Password 16 ký tự, không phải mật khẩu đăng nhập Gmail)
dotnet user-secrets set "Email:Username" "<địa chỉ gmail của hệ thống>"
dotnet user-secrets set "Email:Password" "<app password>"

# Tài khoản quản trị viên đầu tiên (tạo tự động khi chạy lần đầu)
dotnet user-secrets set "AdminSeed:Email" "<email quản trị viên>"
dotnet user-secrets set "AdminSeed:Password" "<mật khẩu: 8-100 ký tự, có cả chữ và số>"
```

(Tuỳ chọn) `DemoSeed:Password` cho dữ liệu mẫu, xem mục 6.

Bản SQL Server Express thường có tên `localhost\SQLEXPRESS`: thay `Server=localhost` bằng `Server=localhost\SQLEXPRESS`.

Kiểm tra đã đặt đủ (lệnh in ra cả giá trị bí mật, đừng chụp màn hình hay gửi cho người khác):

```powershell
dotnet user-secrets list
```

### 3. Tạo cơ sở dữ liệu

Vẫn ở thư mục `HoTroSinhVien`:

```powershell
dotnet ef database update
```

Lệnh chạy toàn bộ migration: tạo các bảng, ràng buộc, khung giờ 16 tiết học, bảng quy đổi điểm và các học kỳ mẫu.

### 4. Chạy

```powershell
dotnet run --launch-profile http
```

- Giao diện web: http://localhost:5115
- Swagger (chỉ ở môi trường Development): http://localhost:5115/swagger
- Kiểm tra máy chủ: http://localhost:5115/api/health

Lần chạy đầu, hệ thống tạo tài khoản quản trị viên `admin` với mật khẩu đã đặt ở `AdminSeed:Password`.

### 5. Tài khoản sinh viên để thử

Đăng ký trên trang web bằng mã sinh viên dạng `CT080101` (email trường `<mã SV>@actvn.edu.vn` tự điền), rồi ở trang xác thực nhập mã 6 số gửi về email **và đặt mật khẩu**. Mật khẩu chỉ đặt ở bước này, không đặt lúc đăng ký.

Khi phát triển mà không nhận được email (máy chủ thư của trường gặp sự cố...), có thể kích hoạt tài khoản vừa đăng ký trực tiếp trong SSMS. Chỉ làm trên CSDL của máy mình:

```sql
UPDATE users SET status = 'ACTIVE' WHERE user_id = 'CT080101' AND status = 'PENDING';
```

Tài khoản đang chờ chưa có mật khẩu dùng được, nên sau lệnh trên, đăng nhập bằng quản trị viên, vào **Người dùng**, bấm **Mật khẩu tạm** ở dòng tài khoản đó; sinh viên đăng nhập bằng mật khẩu tạm rồi đổi mật khẩu.

### 6. Dữ liệu mẫu để demo (tuỳ chọn)

Tạo nhanh một bộ dữ liệu giả để trình bày mà không dùng dữ liệu thật. Chỉ chạy được ở môi trường Development, không gửi email nào.

```powershell
# Mật khẩu chung của các tài khoản mẫu (8-100 ký tự, có chữ và số)
dotnet user-secrets set "DemoSeed:Password" "<mật khẩu demo>"

dotnet run --launch-profile http -- --seed-demo     # tạo, xong thì thoát
dotnet run --launch-profile http -- --remove-demo   # xoá toàn bộ dữ liệu mẫu
```

| Dữ liệu | Nội dung |
|---|---|
| Sinh viên | `CT990101` Nguyễn Minh An, `CT990102` Trần Thu Hà, `AT990101` Lê Quốc Bảo. Khóa 99 không có thật nên không trùng sinh viên nào |
| Danh mục | 12 môn mã `DEMO.…`; 4 lớp học kỳ hiện tại, 3 lớp học kỳ sau (mã lớp `DEMO-…`) |
| Lịch học | Thời khoá biểu học kỳ hiện tại của cả 3 sinh viên; `CT990101` có thêm lịch cá nhân "CLB tiếng Anh" thứ Bảy |
| Lập lịch học ảo | `CT990101` có "Phương án 1" ở học kỳ sau, 2 lớp cố ý trùng giờ và 1 lịch học ngoài |
| Điểm | 2 học kỳ trước đủ điểm, học kỳ hiện tại mới có điểm quá trình; `CT990102` có 1 môn trượt vì điểm thi dưới 2 |
| Khác | Nhắc lịch bật cho `CT990101`; 1 thông báo chung gửi khóa CT99; 2 góp ý (1 đã được trả lời) |

Lệnh cần học kỳ hiện tại, 2 học kỳ trước và 1 học kỳ sau trong bảng `semesters` (migration đã tạo sẵn các học kỳ 2023-2027) và tài khoản quản trị viên đã được tạo.

### 7. Nhập điểm chính thức từ Khảo thí (quản trị viên)

1. Đăng nhập bằng tài khoản quản trị viên, mở **Quản trị → Nhập điểm**.
2. Chọn file PDF điểm do Khảo thí phát hành (bảng điểm học kỳ, thi lại, phúc khảo hoặc đính chính). Học kỳ ghi trong file phải có sẵn ở trang **Học kỳ**.
3. Xem các dòng đọc được: dòng lỗi lên đầu, có thẻ đếm số dòng của sinh viên chưa có tài khoản. Sửa danh mục môn nếu cần rồi bấm **Kiểm tra lại**.
4. Bấm **Ghi điểm**. Sinh viên đã có tài khoản thấy điểm ngay; sinh viên chưa có tài khoản sẽ nhận điểm khi đăng ký và xác thực email.

Đợt đã ghi điểm không xoá được. Đừng đưa file PDF điểm vào Git (`.gitignore` đã chặn `*.pdf`).

## Kiểm thử

### Unit test (xUnit)

Đứng ở thư mục `ThucTapCoSo`:

```powershell
dotnet test
```

98 test cho các quy tắc không cần CSDL: chấm điểm và tính GPA (`GpaCalculator`, gồm điểm Khảo thí, mã kết quả, học lại), đọc bảng điểm PDF (`GradePdfParser`), phát hiện trùng lịch (`PlanConflictFinder`), kiểm tra buổi học cá nhân, mã sinh viên, tên học kỳ, tên phương án dành cho hệ thống, kiểm tra dữ liệu đầu vào của DTO.

### Kiểm thử API (Postman)

1. Chạy dự án.
2. Trong Postman, Import 2 file trong `tests/postman`.
3. Ở môi trường **HoTroSinhVien - Local**, điền cột giá trị hiện tại (Current value): `studentId`, `studentPassword` (một tài khoản sinh viên **đã xác thực email**, không dùng mật khẩu tạm), `adminId`, `adminPassword`.
4. Chọn môi trường ở góc trên bên phải, Run collection, bỏ tick "Stop run if an error occurs".

Kết quả mong đợi: 152 request, 547 điều kiện kiểm tra đều đạt. Bộ kiểm thử tự tạo dữ liệu thử trong học kỳ giả `2040_2041_1` rồi xoá ở cuối; không gửi email thật, không đổi mật khẩu thật. Lưu ý: bộ kiểm thử khoá rồi mở khoá tài khoản sinh viên thử và đăng xuất tài khoản đó khỏi mọi thiết bị ở cuối.

Thư mục **V. Giả lập GPA** thêm một môn thử vào bảng giả lập của sinh viên thử rồi xoá (lần chạy trước dừng giữa chừng còn sót môn thử thì V-02 tự xoá), GPA mục tiêu được lưu lại đúng giá trị cũ. Thư mục **I. Nhập điểm từ PDF** chỉ thử phân quyền và các ca bị từ chối; I-03, I-04 tự dựng nội dung file ngay trong Body nên không cần chọn file trên máy. Ca tải PDF điểm thật kiểm thử bằng tay trên trang **Nhập điểm**, vì file đó có điểm của sinh viên khác.

Chạy bằng Newman (nếu đã cài Node.js), đứng ở thư mục `tests/postman`:

```powershell
newman run HoTroSinhVien.postman_collection.json -e HoTroSinhVien.local.postman_environment.json --working-dir . --env-var studentId=<mã SV> --env-var studentPassword=<mật khẩu> --env-var adminId=admin --env-var adminPassword=<mật khẩu>
```

## Đóng gói bản chạy chính thức (Release)

```powershell
dotnet publish HoTroSinhVien -c Release -o publish
```

Thư mục `publish` (không đưa lên Git) chứa bản đã biên dịch, gồm `HoTroSinhVien.dll`, các thư viện, `wwwroot` và các file `appsettings`. Bản này chạy ở môi trường **Production**:

| | Development (máy lập trình) | Production (máy chủ) |
|---|---|---|
| Bí mật | user-secrets | Biến môi trường, viết `:` thành `__` (VD `Jwt__SigningKey`) |
| Swagger, `/openapi/v1.json` | Có | Tắt (404). Tài liệu API xem `docs/api` |
| `/api/health/test-error`, `/api/dev/...` | Có | Trả 404 |
| Lỗi 500 | Hiện chi tiết lỗi | Chỉ hiện thông báo chung |
| HTTPS | Tuỳ profile | Bật HSTS |
| Dữ liệu mẫu `--seed-demo` | Có | Không chạy |

Chạy thử bản Production trên máy mình (script tự lấy bí mật từ user-secrets, không ghi ra file):

```powershell
powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1
```

rồi mở http://localhost:5200.

## Chia sẻ cho người khác dùng thử

Web vẫn chạy trên máy mình, người khác dùng chung CSDL của mình. Chạy script ở trên kèm một tham số:

| Tham số | Ai vào được | Ghi chú |
|---|---|---|
| (không có) | Chỉ máy mình | |
| `-Lan` | Máy khác cùng Wi-Fi, qua `http://<IP máy mình>:5200` | Cần mở cổng 5200 trên Windows Firewall cho mạng Private. Chỉ HTTP, chỉ dùng trong mạng tin cậy |
| `-Tunnel` | Mọi người, qua link `https://….trycloudflare.com` | Dùng Cloudflare Tunnel, không cần mở cổng router |

Cloudflare Tunnel (cài một lần: `winget install --id Cloudflare.cloudflared`):

```powershell
# Cửa sổ 1: chạy web
powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1 -Tunnel
# Cửa sổ 2: mở đường hầm, copy link https://….trycloudflare.com nó in ra
cloudflared tunnel --url http://localhost:5200
```

- Hai cửa sổ phải cùng mở; tắt máy hoặc đóng cửa sổ là link ngừng hoạt động. Mỗi lần chạy lại `cloudflared`, link đổi.
- `-Tunnel` bật `ASPNETCORE_FORWARDEDHEADERS_ENABLED` để nhật ký đăng nhập ghi đúng IP người dùng (không phải `::1`) và app biết trang chạy HTTPS. An toàn vì app chỉ nghe ở localhost, chỉ `cloudflared` trên máy này gửi được các header đó.
- Mạng chặn UDP (lỗi `QUIC`): thêm `--protocol http2` vào lệnh `cloudflared`.

## Sao lưu cơ sở dữ liệu

Nên sao lưu trước khi chạy migration mới, chạy bộ kiểm thử hoặc lệnh SQL có xoá dữ liệu. Trong SSMS, chuột phải CSDL → **Tasks → Back Up…**, hoặc:

```sql
BACKUP DATABASE [HoTroSinhVienDb]
TO DISK = N'HoTroSinhVienDb_truoc_thay_doi.bak'
WITH INIT, NAME = N'HoTroSinhVienDb - sao luu thu cong';
```

Khi chỉ ghi tên file, SQL Server lưu vào thư mục Backup mặc định của nó (xem trong SSMS: chuột phải máy chủ → Properties → Database Settings). Khôi phục: chuột phải **Databases → Restore Database…**, chọn file `.bak`.

## Cấu hình khác (`appsettings.json`)

| Mục | Ý nghĩa |
|---|---|
| `Jwt` | Thời hạn access token (phút), refresh token (ngày) |
| `Login` | Số lần sai mật khẩu trước khi khoá, thời gian khoá |
| `VerificationCode` | Thời hạn mã 6 số, số lần nhập sai, số lần xin mã trong một khoảng |
| `Reminder` | Bật dịch vụ nhắc lịch, chu kỳ quét (giây), số email tối đa mỗi lần quét |
| `RequestLog` | Ghi nhật ký request cho trang thống kê, số ngày lưu |
| `Qldt` | Địa chỉ QLĐT, thời gian chờ, giới hạn số lần lấy dữ liệu |

## Bảo mật

- Mật khẩu người dùng chỉ lưu dạng băm; API không bao giờ trả mật khẩu hay mã băm.
- Mật khẩu chỉ được đặt ở bước xác thực email, sau khi nhập đúng mã gửi về email trường: người khác đăng ký mã SV của bạn không đặt được mật khẩu nên không chiếm được tài khoản. Tài khoản đang chờ xác thực không đăng nhập được.
- Vai trò (sinh viên / quản trị viên) lấy từ token do máy chủ cấp, không tin giá trị client gửi lên; API quản trị đều có `[Authorize(Roles = "ADMIN")]`.
- Mọi truy vấn dữ liệu cá nhân lọc theo mã người dùng trong token: sinh viên không xem hay sửa được dữ liệu của người khác (trả 404).
- Mật khẩu QLĐT chỉ dùng trong lúc lấy dữ liệu, không lưu và không ghi vào log.
- Chỉ quản trị viên tải được file PDF điểm. File chỉ được đọc rồi bỏ, không lưu lại trên máy chủ (chỉ lưu mã băm SHA-256 để chặn tải trùng). Điểm của sinh viên chưa có tài khoản được giữ ở trạng thái chờ và chỉ ghi vào bảng điểm khi chính sinh viên đó xác thực email trường.
- Môn có điểm Khảo thí: sinh viên không sửa, không xoá được; mọi lần ghi điểm chính thức đều lưu nhật ký (`grade_change_logs`).
- `.gitignore` chặn đưa lên Git: file sao lưu `.bak`, thư mục dữ liệu cá nhân lấy từ QLĐT (`qldt_all/`, `qldt_profile/`), kết quả chạy test, mọi file `.pdf` (file điểm có điểm của sinh viên khác). Bí mật nằm trong user-secrets nên không có trong repo.
