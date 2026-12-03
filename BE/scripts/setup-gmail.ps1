# Cau hinh gui email OTP qua Gmail cho SportsCenterManagement API.
# Chay:
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/setup-gmail.ps1
#
# Yeu cau: tai khoan Gmail da bat 2 buoc (2-Step Verification) va da tao
# "App Password" tai https://myaccount.google.com/apppasswords
# (mat khau ung dung 16 ky tu, KHONG phai mat khau dang nhap Gmail).

param(
    [string]$Email,
    [switch]$FromClipboard
)

$ErrorActionPreference = "Stop"
$apiProject = Join-Path $PSScriptRoot "..\src\SportsCenterManagement.Api"

if (-not (Test-Path (Join-Path $apiProject "SportsCenterManagement.Api.csproj"))) {
    Write-Host "Khong tim thay project API tai $apiProject" -ForegroundColor Red
    exit 1
}

if ([string]::IsNullOrWhiteSpace($Email)) {
    $Email = Read-Host "Nhap dia chi Gmail gui OTP (vi du: ban@gmail.com)"
}

$Email = $Email.Trim().ToLowerInvariant()
if ($Email -notmatch "^[^@\s]+@[^@\s]+\.[^@\s]+$") {
    Write-Host "Dia chi email khong hop le." -ForegroundColor Red
    exit 1
}

if ($FromClipboard) {
    $appPassword = (Get-Clipboard -Raw)
    if ([string]::IsNullOrWhiteSpace($appPassword)) {
        Write-Host "Clipboard dang trong - hay copy ma App Password truoc." -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host ""
    Write-Host "Tao App Password tai: https://myaccount.google.com/apppasswords" -ForegroundColor Cyan
    Write-Host "(Google co the hien thi ma 16 ky tu, co the co dau cach - cu nhap ca ma)." -ForegroundColor DarkGray
    $secure = Read-Host "Nhap App Password (se khong hien tren man hinh)" -AsSecureString

    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try {
        $appPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    } finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

$appPassword = $appPassword -replace "\s", ""
if ($appPassword.Length -lt 16) {
    Write-Host "App Password phai gom 16 ky tu (da nhap $($appPassword.Length))." -ForegroundColor Red
    exit 1
}

Push-Location $apiProject
try {
    dotnet user-secrets set "Smtp:Host" "smtp.gmail.com" | Out-Null
    dotnet user-secrets set "Smtp:Port" "587" | Out-Null
    dotnet user-secrets set "Smtp:UseStartTls" "true" | Out-Null
    dotnet user-secrets set "Smtp:UserName" $Email | Out-Null
    dotnet user-secrets set "Smtp:Password" $appPassword | Out-Null
    dotnet user-secrets set "Smtp:FromEmail" $Email | Out-Null
    dotnet user-secrets set "Smtp:FromName" "SportHub" | Out-Null
} finally {
    Pop-Location
    Remove-Variable appPassword -ErrorAction SilentlyContinue
    Remove-Variable secure -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host "Da luu cau hinh SMTP Gmail cho $Email." -ForegroundColor Green
Write-Host "Khoi dong lai API de ap dung:"
Write-Host "  cd src/SportsCenterManagement.Api"
Write-Host "  dotnet run --launch-profile http"
Write-Host ""
Write-Host "Kiem tra: dang ky mot tai khoan voi email that, hop thu se nhan ma 6 so."
