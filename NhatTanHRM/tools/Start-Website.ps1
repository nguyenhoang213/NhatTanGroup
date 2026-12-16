param([string]$Urls = 'https://0.0.0.0:7189;http://0.0.0.0:5057')
$ErrorActionPreference = 'Stop'
$base = Join-Path $env:LOCALAPPDATA 'NhatTanHRM'
$production = Join-Path $base 'Production'
$hostRoot = Join-Path $base 'ProductionHost'
$ports = foreach ($url in $Urls.Split(';')) {
    $parsedUrl = $null
    if (![Uri]::TryCreate($url, [UriKind]::Absolute, [ref]$parsedUrl) -or $parsedUrl.Scheme -notin @('http', 'https') -or $parsedUrl.Port -lt 1 -or $parsedUrl.UserInfo -or $parsedUrl.AbsolutePath -ne '/' -or $parsedUrl.Query -or $parsedUrl.Fragment) { throw 'Invalid website URL.' }
    $parsedUrl.Port
}
if (Get-NetTCPConnection -State Listen -LocalPort ($ports | Select-Object -Unique) -ErrorAction SilentlyContinue) { throw 'Website ports already in use.' }
$config = Get-Content (Join-Path $hostRoot 'host-environment.json') -Raw | ConvertFrom-Json
foreach ($property in $config.PSObject.Properties) { [Environment]::SetEnvironmentVariable($property.Name,[string]$property.Value,'Process') }
if ($env:ASPNETCORE_ENVIRONMENT -ne 'Production' -or $env:DOTNET_ENVIRONMENT -ne 'Production') { throw 'Production environment required.' }
$process = Start-Process -FilePath 'dotnet' -ArgumentList @(('"'+(Join-Path $production 'NhatTanHRM.dll')+'"'),'--contentRoot',('"'+$production+'"'),'--urls',('"'+$Urls+'"')) -WorkingDirectory $production -WindowStyle Hidden -RedirectStandardOutput (Join-Path $hostRoot 'stdout.txt') -RedirectStandardError (Join-Path $hostRoot 'stderr.txt') -PassThru
Write-Output ('Website PID='+$process.Id)
