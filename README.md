# Hệ thống hỗ trợ sinh viên (HoTroSinhVien)

Đề tài Thực tập cơ sở: website hỗ trợ sinh viên Học viện Kỹ thuật Mật mã (KMA) xem lịch học, lập lịch trước khi đăng ký tín chỉ, theo dõi điểm và GPA, nhận nhắc lịch và thông báo.

Kiến trúc Client – Server: ASP.NET Core Web API xử lý nghiệp vụ và truy cập SQL Server; giao diện HTML/CSS/JavaScript nằm trong `wwwroot` của chính project API và gọi API bằng `fetch`. Trình duyệt không bao giờ kết nối thẳng tới SQL Server.

## Chức năng

| Nhóm | Chức năng |
|---|---|
| Tài khoản | Đăng ký bằng mã sinh viên + email trường, xác thực email bằng mã 6 số, đăng nhập (JWT + refresh token), quên / đổi mật khẩu, hồ sơ cá nhân |
| Lịch học | Lấy thời khoá biểu học kỳ hiện tại từ QLĐT, thêm lịch cá nhân, xem theo tuần |
| Lập lịch học ảo | Lấy các lớp chuẩn bị đăng ký từ QLĐT, tạo nhiều phương án, thêm môn cá nhân, báo trùng lịch |
| Điểm và GPA | Bảng điểm, tính GPA hệ 4 theo quy chế KMA, nhập từ Khảo thí, lộ trình GPA mục tiêu |
| Nhắc lịch, thông báo | Nhắc trước giờ học qua web / email (dịch vụ chạy nền), thông báo chung của quản trị viên |
| Góp ý | Sinh viên gửi báo lỗi / góp ý, quản trị viên xử lý và trả lời |
| Quản trị | Người dùng (khoá, mở khoá, mật khẩu tạm, tạo quản trị viên), học kỳ, môn học, lớp học phần, thống kê truy cập |

## Công nghệ

- .NET 10, ASP.NET Core Web API, Entity Framework Core 10 (code-first, migration)
- Microsoft SQL Server
- Xác thực JWT Bearer, mật khẩu băm bằng `PasswordHasher` của ASP.NET Core Identity
- HTML, CSS, JavaScript (ES module), không dùng framework giao diện
- Gửi email qua Gmail SMTP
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
git clone https://github.com/thamlth287/HoTroSinhVien ThucTapCoSo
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

# Gmail gửi thư (App Password 16 ký tự, không phải mật khẩu đăng nhập Gmail)
dotnet user-secrets set "Email:Username" "<địa chỉ gmail của hệ thống>"
dotnet user-secrets set "Email:Password" "<app password>"

# Tài khoản quản trị viên đầu tiên (tạo tự động khi chạy lần đầu)
dotnet user-secrets set "AdminSeed:Email" "<email quản trị viên>"
dotnet user-secrets set "AdminSeed:Password" "<mật khẩu: 8-100 ký tự, có cả chữ và số>"
```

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

Đăng ký trên trang web bằng mã sinh viên dạng `CT080101` và email trường `<mã SV>@actvn.edu.vn`, rồi nhập mã 6 số gửi về email.

Khi phát triển mà không nhận được email (máy chủ thư của trường gặp sự cố...), có thể kích hoạt tài khoản vừa đăng ký trực tiếp trong SSMS. Chỉ làm trên CSDL của máy mình:

```sql
UPDATE users SET status = 'ACTIVE' WHERE user_id = 'CT080101' AND status = 'PENDING';
```

## Kiểm thử

### Unit test (xUnit)

Đứng ở thư mục `ThucTapCoSo`:

```powershell
dotnet test
```

68 test cho các quy tắc không cần CSDL: chấm điểm và tính GPA (`GpaCalculator`), phát hiện trùng lịch (`PlanConflictFinder`), kiểm tra buổi học cá nhân, mã sinh viên, tên học kỳ, kiểm tra dữ liệu đầu vào của DTO.

### Kiểm thử API (Postman)

1. Chạy dự án.
2. Trong Postman, Import 2 file trong `tests/postman`.
3. Ở môi trường **HoTroSinhVien - Local**, điền cột giá trị hiện tại (Current value): `studentId`, `studentPassword` (một tài khoản sinh viên **đã xác thực email**, không dùng mật khẩu tạm), `adminId`, `adminPassword`.
4. Chọn môi trường ở góc trên bên phải, Run collection, bỏ tick "Stop run if an error occurs".

Kết quả mong đợi: 118 request, 478 điều kiện kiểm tra đều đạt. Bộ kiểm thử tự tạo dữ liệu thử trong học kỳ giả `2040_2041_1` rồi xoá ở cuối; không gửi email thật, không đổi mật khẩu thật. Lưu ý: bộ kiểm thử khoá rồi mở khoá tài khoản sinh viên thử và đăng xuất tài khoản đó khỏi mọi thiết bị ở cuối.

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
- Vai trò (sinh viên / quản trị viên) lấy từ token do máy chủ cấp, không tin giá trị client gửi lên; API quản trị đều có `[Authorize(Roles = "ADMIN")]`.
- Mọi truy vấn dữ liệu cá nhân lọc theo mã người dùng trong token: sinh viên không xem hay sửa được dữ liệu của người khác (trả 404).
- Mật khẩu QLĐT chỉ dùng trong lúc lấy dữ liệu, không lưu và không ghi vào log.
- `.gitignore` chặn đưa lên Git: file sao lưu `.bak`, thư mục dữ liệu cá nhân lấy từ QLĐT (`qldt_all/`, `qldt_profile/`), kết quả chạy test. Bí mật nằm trong user-secrets nên không có trong repo.
