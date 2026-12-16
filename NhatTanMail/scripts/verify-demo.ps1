$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src/NhatTanMail.Web'
$logs = Join-Path $repo 'logs'
$port = 5206
$uri = "http://127.0.0.1:$port"
New-Item -ItemType Directory -Force -Path $logs | Out-Null

dotnet build (Join-Path $repo 'NhatTanMail.slnx') -c Debug
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$priorEnvironment = $env:ASPNETCORE_ENVIRONMENT
$priorMode = $env:Mail__Mode
$priorTestUrl = $env:NHATTAN_TEST_URL
$priorOutputEncoding = $env:PYTHONIOENCODING
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Mail__Mode = 'Demo'
$env:NHATTAN_TEST_URL = $uri
$env:PYTHONIOENCODING = 'utf-8'
$process = $null
try {
    $process = Start-Process -FilePath dotnet -ArgumentList @('bin/Debug/net10.0/NhatTanMail.dll', '--urls', $uri) `
        -WorkingDirectory $project -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logs 'demo-test.stdout.log') `
        -RedirectStandardError (Join-Path $logs 'demo-test.stderr.log')
    $deadline = (Get-Date).AddSeconds(25)
    $ready = $false
    while ((Get-Date) -lt $deadline) {
        if ($process.HasExited) { throw "Demo exited. Check logs/demo-test.stderr.log." }
        try { $ready = (Invoke-WebRequest "$uri/Account/Login" -UseBasicParsing -TimeoutSec 1).StatusCode -eq 200 }
        catch { Start-Sleep -Milliseconds 250 }
        if ($ready) { break }
    }
    if (!$ready) { throw 'Demo did not become available.' }
    python (Join-Path $repo 'tests/demo_browser.py')
    if ($LASTEXITCODE -ne 0) { throw 'Demo browser checks failed.' }
}
finally {
    if ($process -and !$process.HasExited) { Stop-Process -Id $process.Id }
    $env:ASPNETCORE_ENVIRONMENT = $priorEnvironment
    $env:Mail__Mode = $priorMode
    $env:NHATTAN_TEST_URL = $priorTestUrl
    $env:PYTHONIOENCODING = $priorOutputEncoding
}
