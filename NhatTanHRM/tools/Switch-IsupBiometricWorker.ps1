param(
    [Parameter(Mandatory=$true)][ValidateSet('Test','Restore')][string]$Mode,
    [Parameter(Mandatory=$true)][int]$ExpectedProcessId
)
$ErrorActionPreference='Stop'
$repoRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ((git -C $repoRoot branch --show-current) -ne 'test/isup-biometric') { throw 'Switch is allowed only on test/isup-biometric.' }
$localDirectory=Join-Path $repoRoot 'artifacts/isup-biometric'
$originalExe=Join-Path $repoRoot 'artifacts/build/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe'
$backupExe=Join-Path $localDirectory 'running-worker-backup/NhatTanHRM.ISUP.Worker.exe'
$testExe=Join-Path $repoRoot 'artifacts/isup-biometric-build/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe'
$launcher=Join-Path $localDirectory 'Run-Worker.ps1'
foreach($required in @($backupExe,$launcher,(Join-Path $localDirectory 'worker-environment.dpapi.xml'))) {
    if(-not(Test-Path -LiteralPath $required -PathType Leaf)){throw 'Required local rollback artifact is missing.'}
}
if($Mode -eq 'Test' -and -not(Test-Path -LiteralPath $testExe)){throw 'Test build is missing.'}
$running=@(Get-Process -Name NhatTanHRM.ISUP.Worker -ErrorAction SilentlyContinue)
if($running.Count -gt 1){throw 'Multiple Workers found; no process was stopped.'}
if($running.Count -eq 1){
    if($running[0].Id -ne $ExpectedProcessId -or $running[0].Path -notin @($originalExe,$backupExe,$testExe)){throw 'Worker identity/path changed; no process was stopped.'}
    if($running[0].Path -eq $testExe){
        $diagnosticStatus=(& (Join-Path $PSScriptRoot 'Invoke-McctestBiometric.ps1') -Action Status) | ConvertFrom-Json
        if($diagnosticStatus.Busy){throw 'A biometric operation is active. Cancel it and wait for Busy=false before switching.'}
    }
    Stop-Process -Id $ExpectedProcessId -ErrorAction Stop
    $running[0].WaitForExit(10000) | Out-Null
} elseif($ExpectedProcessId -ne 0) { throw 'Expected Worker is absent; pass 0 only after verifying it stopped.' }
function Start-LocalWorker([string]$startMode){
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $args=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+$launcher+'"'),'-Mode',$startMode)
    Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $args -WorkingDirectory $repoRoot -WindowStyle Hidden -RedirectStandardOutput (Join-Path $localDirectory ($startMode+'-'+$stamp+'.stdout.log')) -RedirectStandardError (Join-Path $localDirectory ($startMode+'-'+$stamp+'.stderr.log')) | Out-Null
    Start-Sleep -Seconds 3
    return @(Get-Process -Name NhatTanHRM.ISUP.Worker -ErrorAction SilentlyContinue)
}
$started=@(Start-LocalWorker $Mode)
if($started.Count -ne 1){
    if($Mode -eq 'Test'){
        $restored=@(Start-LocalWorker 'Restore')
        if($restored.Count -eq 1){throw ('Test failed; backup Worker restored, PID '+$restored[0].Id)}
    }
    throw 'Worker start failed; inspect local stderr metadata logs.'
}
[pscustomobject]@{Mode=$Mode;ProcessId=$started[0].Id;Path=$started[0].Path}
