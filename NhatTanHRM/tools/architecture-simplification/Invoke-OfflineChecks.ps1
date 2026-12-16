$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location -LiteralPath $repoRoot
try {
    $outputRoot = Join-Path $repoRoot 'artifacts/architecture-simplification'
    New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null
    dotnet build NhatTanHRM.slnx --artifacts-path artifacts/architecture-simplification/build -v minimal *> (Join-Path $outputRoot 'solution-build.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Solution build failed' }
    dotnet artifacts/architecture-simplification/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --all *> (Join-Path $outputRoot 'tests.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Offline/RAM tests failed; see artifacts/architecture-simplification/tests.txt' }
    Get-Content -LiteralPath (Join-Path $outputRoot 'tests.txt') -Tail 5
} finally { Pop-Location }
