# Chạy bản đã publish ở chế độ Production trên máy mình, để thử trước khi đưa lên Azure.
# Ở Production, ASP.NET Core KHÔNG đọc user-secrets, nên script lấy các bí mật từ user-secrets
# và đặt thành biến môi trường cho riêng tiến trình này (không ghi ra file nào).
#
# Cách chạy (đứng ở thư mục ThucTapCoSo):
#   powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1
# Mỗi lần chạy, script TỰ PUBLISH lại từ mã nguồn hiện tại (dotnet publish -c Release -o publish),
# nên sửa code xong chỉ cần tắt bản đang chạy (Ctrl+C) rồi chạy lại lệnh trên.
# Không sửa gì, muốn mở nhanh bản publish lần trước: thêm -SkipPublish
#   powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1 -SkipPublish
#
# Có migration mới (thư mục HoTroSinhVien/Migrations) thì cập nhật CSDL trước khi chạy:
#   dotnet ef database update --project HoTroSinhVien
#
# Cho máy khác cùng Wi-Fi vào được (demo trên lớp), thêm -Lan:
#   powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1 -Lan
#
# Chia sẻ qua Internet bằng Cloudflare Tunnel, thêm -Tunnel rồi mở cửa sổ khác chạy:
#   cloudflared tunnel --url http://localhost:5200

param([switch]$Lan, [switch]$Tunnel, [switch]$SkipPublish)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "HoTroSinhVien"
$publish = Join-Path $root "publish"

if ($SkipPublish) {
    if (-not (Test-Path (Join-Path $publish "HoTroSinhVien.dll"))) {
        Write-Error "Chưa có bản publish. Chạy lại script không có -SkipPublish."
    }
    $built = (Get-Item (Join-Path $publish "HoTroSinhVien.dll")).LastWriteTime
    Write-Host "Dùng bản publish cũ (build lúc $built). Code sửa sau thời điểm này CHƯA có trong bản chạy."
} else {
    Write-Host "Đang publish bản mới từ mã nguồn..."
    # Xoá bản cũ để không sót file đã bị xoá khỏi mã nguồn (VD trang / controller cũ).
    # Bản publish cũ đang chạy thì file bị khoá -> báo tắt nó trước.
    if (Test-Path $publish) {
        try {
            Remove-Item $publish -Recurse -Force -ErrorAction Stop
        } catch {
            Write-Error "Không xoá được thư mục publish: bản cũ đang chạy. Bấm Ctrl+C ở cửa sổ đang chạy nó rồi chạy lại script."
        }
    }
    dotnet publish $project -c Release -o $publish --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Publish lỗi (xem thông báo ở trên). Sửa lỗi build rồi chạy lại."
    }
    Write-Host "Publish xong."
}

# "Jwt:SigningKey = abc" -> biến môi trường Jwt__SigningKey=abc
$count = 0
foreach ($line in (dotnet user-secrets list --project $project)) {
    $i = $line.IndexOf(" = ")
    if ($i -lt 1) { continue }
    $key = $line.Substring(0, $i).Trim().Replace(":", "__")
    $value = $line.Substring($i + 3)
    [Environment]::SetEnvironmentVariable($key, $value, "Process")
    $count++
}
Write-Host "Đã nạp $count bí mật từ user-secrets (chỉ cho tiến trình này)."

$env:ASPNETCORE_ENVIRONMENT = "Production"

if ($Tunnel) {
    # Mọi yêu cầu đi qua cloudflared nên đều đến từ 127.0.0.1. Bật đọc header X-Forwarded-For /
    # X-Forwarded-Proto để lịch sử đăng nhập ghi đúng IP người dùng và app biết trang đang chạy HTTPS.
    # An toàn vì app chỉ nghe ở localhost: chỉ cloudflared trên máy này gửi được header đó.
    $env:ASPNETCORE_FORWARDEDHEADERS_ENABLED = "true"
    $Lan = $false
    Write-Host "Chế độ Cloudflare Tunnel: mở cửa sổ PowerShell khác và chạy"
    Write-Host "  cloudflared tunnel --url http://localhost:5200"
}
if ($Lan) {
    # 0.0.0.0 = nhận kết nối từ mọi card mạng, không chỉ từ chính máy này
    $env:ASPNETCORE_URLS = "http://0.0.0.0:5200"
    $ips = Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -notlike "127.*" -and $_.IPAddress -notlike "169.254.*" } |
        Select-Object -ExpandProperty IPAddress
    Write-Host "Máy khác cùng mạng mở một trong các địa chỉ sau:"
    foreach ($ip in $ips) { Write-Host "  http://${ip}:5200" }
    Write-Host "Trên máy này vẫn mở http://localhost:5200 - Ctrl+C để dừng."
} else {
    $env:ASPNETCORE_URLS = "http://localhost:5200"
    Write-Host "Mở http://localhost:5200 - Ctrl+C để dừng."
}
Push-Location $publish
try { dotnet HoTroSinhVien.dll } finally { Pop-Location }
