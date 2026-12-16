param([string]$Sender = 'hnnhattan@gmail.com')
$ErrorActionPreference = 'Stop'
if ($Sender -notmatch '^[^\s@]+@gmail\.com$') { throw 'Nhập địa chỉ Gmail hợp lệ.' }
$secureAppPassword = Read-Host 'Nhập App Password 16 ký tự của Gmail (ẩn khi nhập)' -AsSecureString
$appPassword = ([System.Net.NetworkCredential]::new('', $secureAppPassword)).Password.Replace(' ', '')
if ($appPassword.Length -ne 16) { throw 'App Password của Google cần đủ 16 ký tự.' }
$secretsDirectory = Join-Path $env:APPDATA 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9'
$secretsPath = Join-Path $secretsDirectory 'secrets.json'
$settings = if (Test-Path -LiteralPath $secretsPath) { Get-Content -LiteralPath $secretsPath -Raw -Encoding UTF8 | ConvertFrom-Json } else { [pscustomobject]@{} }
foreach ($entry in @{
    'Email:Smtp:Host' = 'smtp.gmail.com'; 'Email:Smtp:Port' = 587;
    'Email:Smtp:UserName' = $Sender; 'Email:Smtp:FromAddress' = $Sender;
    'Email:Smtp:FromName' = 'HN Nhật Tân'; 'Email:Smtp:Password' = $appPassword
}.GetEnumerator()) { $settings | Add-Member -NotePropertyName $entry.Key -NotePropertyValue $entry.Value -Force }
[System.IO.Directory]::CreateDirectory($secretsDirectory) | Out-Null
[System.IO.File]::WriteAllText($secretsPath, ($settings | ConvertTo-Json -Depth 100), [System.Text.UTF8Encoding]::new($false))
$appPassword = $null
$secureAppPassword.Dispose()
Write-Host 'Đã lưu cấu hình gửi OTP vào User Secrets. Khởi động lại ứng dụng Development để sử dụng.'
