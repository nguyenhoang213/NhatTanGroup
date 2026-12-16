# Explicit local update. No production deployment, migrations or initialization.
param([switch]$RestartOnly)
$ErrorActionPreference='Stop'
$workspacePath=Split-Path $PSScriptRoot -Parent
$websiteRoot=Join-Path $workspacePath 'src/NhatTanWebsite.Web'
$testProject=Join-Path $workspacePath 'tests/NhatTanWebsite.Tests.csproj'
$buildRoot=Join-Path $workspacePath 'artifacts/signature-build'
$newAssembly=Join-Path $buildRoot 'bin/NhatTanWebsite.Web/release/NhatTanWebsite.dll'
$oldAssembly=Join-Path $websiteRoot 'bin/Release/net10.0/NhatTanWebsite.dll'
$logRoot=Join-Path $workspacePath 'artifacts/local-host'
New-Item -ItemType Directory -Force -Path $logRoot | Out-Null
Push-Location $workspacePath
try {
    dotnet build $testProject -c Release --no-restore --artifacts-path $buildRoot
    if($LASTEXITCODE -ne 0){throw 'Build failed; existing website was not stopped.'}
    dotnet (Join-Path $buildRoot 'bin/NhatTanWebsite.Tests/release/NhatTanWebsite.Tests.dll') --hospitality-publication
    if($LASTEXITCODE -ne 0){throw 'Publication checks failed; existing website was not stopped.'}

    $listener=Get-NetTCPConnection -State Listen -LocalPort 7240 -ErrorAction SilentlyContinue | Select-Object -First 1
    $existingProcess=$null
    if($listener){
        $existingProcess=Get-Process -Id $listener.OwningProcess
        $module=$existingProcess.Modules | Where-Object ModuleName -eq 'NhatTanWebsite.dll' | Select-Object -First 1
        if(-not $module -or $module.FileName -notin @($oldAssembly,$newAssembly)){throw 'Port 7240 belongs to another application; update cancelled.'}
    }
    # Check DB access before stopping the working host. This command never changes schema/data.
    dotnet $newAssembly --environment Development --contentRoot $websiteRoot --database-status
    if($LASTEXITCODE -ne 0){throw 'Local WEBSITE_DB check failed; existing website was not stopped.'}

    function Start-LocalWebsite([string]$assembly,[string]$logName){
        $arguments=@('"'+$assembly+'"','--environment','Development','--contentRoot','"'+$websiteRoot+'"','--urls','"https://localhost:7240;http://localhost:5240"')
        Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList $arguments -WorkingDirectory $websiteRoot -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logRoot ($logName+'.stdout.log')) -RedirectStandardError (Join-Path $logRoot ($logName+'.stderr.log')) -PassThru
    }
    $stoppedAssembly=if($existingProcess){$module.FileName}else{$null}
    if($existingProcess){Stop-Process -Id $existingProcess.Id -ErrorAction Stop;$existingProcess.WaitForExit(10000) | Out-Null}
    $updatedProcess=$null
    try {
        if(-not $RestartOnly){
            dotnet $newAssembly --environment Development --contentRoot $websiteRoot --publish-hospitality-introduction
            if($LASTEXITCODE -ne 0){throw 'Introduction publication failed.'}
        }
        $updatedProcess=Start-LocalWebsite $newAssembly 'hospitality-update'
        $updatedProcess.Id | Set-Content (Join-Path $logRoot 'hospitality-update.pid')
        $verified=$false
        $verificationUrl=if($RestartOnly){'http://localhost:5240/vi/brands'}else{'http://localhost:5240/vi/pages/gioi-thieu'}
        for($attempt=0;$attempt -lt 30;$attempt++){
            if($updatedProcess.HasExited){throw 'Updated website stopped; see artifacts/local-host/hospitality-update.stderr.log.'}
            try {
                $response=Invoke-WebRequest $verificationUrl -UseBasicParsing -TimeoutSec 5
                if($response.StatusCode -eq 200 -and ($RestartOnly -or $response.Content.Contains('nta-hotels'))){$verified=$true;break}
            } catch {Start-Sleep -Milliseconds 500}
        }
        if(-not $verified){throw 'Updated introduction could not be verified.'}
        Write-Output ('UPDATED: '+$verificationUrl.Replace('http://localhost:5240','https://localhost:7240'))
    } catch {
        if($updatedProcess -and -not $updatedProcess.HasExited){Stop-Process -Id $updatedProcess.Id -ErrorAction SilentlyContinue}
        if($stoppedAssembly){Start-LocalWebsite $stoppedAssembly 'hospitality-recovery' | Out-Null}
        throw
    }
} finally {Pop-Location}
