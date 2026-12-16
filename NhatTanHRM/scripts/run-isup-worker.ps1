param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$AdvertisedAddress
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$webConfigPath = Join-Path $repoRoot 'src/NhatTanHRM.Web/appsettings.json'
$workerProject = Join-Path $repoRoot 'src/NhatTanHRM.ISUP.Worker/NhatTanHRM.ISUP.Worker.csproj'
$sdkDirectory = Join-Path $repoRoot 'src/NhatTanHRM.Web/Hikvision.ISUP.SDK/lib64'

if (Get-Process -Name 'NhatTanHRM.ISUP.Worker', 'QuanLyNhanSu.ISUP.Worker' -ErrorAction SilentlyContinue) {
    throw 'ISUP Worker đang chạy. Kiểm tra phiên hiện tại trước khi mở thêm một phiên.'
}
if (-not (Test-Path -LiteralPath $sdkDirectory -PathType Container)) {
    throw 'Không tìm thấy thư mục SDK ISUP.'
}

$webConfig = Get-Content -LiteralPath $webConfigPath -Raw | ConvertFrom-Json
$connectionString = [string]$webConfig.ConnectionStrings.DefaultConnection
if ([string]::IsNullOrWhiteSpace($connectionString)) {
    throw 'Thiếu ConnectionStrings:DefaultConnection trong cấu hình Web App.'
}

$env:ConnectionStrings__DefaultConnection = $connectionString
$env:Isup__SdkPath = (Resolve-Path -LiteralPath $sdkDirectory).Path
$env:Isup__AdvertisedAddress = $AdvertisedAddress

Push-Location $repoRoot
try {
    dotnet run --project $workerProject -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "ISUP Worker thoát với mã $LASTEXITCODE." }
}
finally {
    Pop-Location
}
