param([string[]]$Areas = @('authorization','http','biometric','attendance','payroll','scheduling','workspace','notifications','startup','login','history','address','relatives','linux'))
$ErrorActionPreference = 'Stop'
$knownAreas = @('authorization','http','schedule-http','biometric','attendance','payroll','scheduling','workspace','notifications','startup','login','history','address','relatives','linux')
foreach ($area in $Areas) {
    if ($area -notin $knownAreas) { throw "Unknown offline suite: $area" }
}
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $repo
try {
    New-Item -ItemType Directory -Force artifacts/linux-production | Out-Null
    $log = 'artifacts/linux-production/build-tests.log'
    & dotnet publish tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj -c Release -r linux-x64 --self-contained false --artifacts-path artifacts/linux-production/build -o artifacts/linux-production/tests -p:UseSharedCompilation=false -v:minimal *> $log
    if ($LASTEXITCODE -ne 0) { Get-Content $log -Tail 35; throw 'Publish failed: NhatTanHRM.Tests' }
    Write-Output "Published NhatTanHRM.Tests; available suites: $($Areas -join ', ')"
} finally { Pop-Location }
