# Chạy bản đã publish ở chế độ Production trên máy mình, để thử trước khi đưa lên Azure.
# Ở Production, ASP.NET Core KHÔNG đọc user-secrets, nên script lấy các bí mật từ user-secrets
# và đặt thành biến môi trường cho riêng tiến trình này (không ghi ra file nào).
#
# Cách chạy (đứng ở thư mục ThucTapCoSo):
#   dotnet publish HoTroSinhVien -c Release -o publish
#   powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1
#
# Cho máy khác cùng Wi-Fi vào được (demo trên lớp), thêm -Lan:
#   powershell -ExecutionPolicy Bypass -File deploy\run-production-local.ps1 -Lan
#
# Chia sẻ qua Internet bằng Cloudflare Tunnel, thêm -Tunnel rồi mở cửa sổ khác chạy:
#   cloudflared tunnel --url http://localhost:5200

param([switch]$Lan, [switch]$Tunnel)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "HoTroSinhVien"
$publish = Join-Path $root "publish"

if (-not (Test-Path (Join-Path $publish "HoTroSinhVien.dll"))) {
    Write-Error "Chưa có bản publish. Chạy: dotnet publish HoTroSinhVien -c Release -o publish"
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
