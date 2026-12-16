param([int]$ExpectedPid=11696,[string]$PreviousArtifactsRoot='artifacts/bulk-sync-ui',[string]$ArtifactsRoot='artifacts/bulk-sync-final',[ValidateRange(0,900)][int]$WaitSeconds=0,[switch]$DrainNative,[string]$FaceImageBaseUrl='')
$ErrorActionPreference='Stop'
if($FaceImageBaseUrl){
    $faceUri=$null
    if(-not [Uri]::TryCreate($FaceImageBaseUrl,[UriKind]::Absolute,[ref]$faceUri) -or $faceUri.Scheme -notin @('http','https') -or $faceUri.IsLoopback -or $faceUri.AbsolutePath -ne '/' -or $faceUri.UserInfo -or $faceUri.Query -or $faceUri.Fragment){throw 'Invalid terminal-reachable image base URL.'}
    $FaceImageBaseUrl=$faceUri.AbsoluteUri
}
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Set-Location -LiteralPath $repo
$oldPath=(Resolve-Path (Join-Path $PreviousArtifactsRoot 'bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe')).Path
$newPath=(Resolve-Path (Join-Path $ArtifactsRoot 'bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe')).Path
if(-not $oldPath.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase) -or -not $newPath.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Worker outputs must stay inside this workspace.'}
$worker=Get-CimInstance Win32_Process -Filter ('ProcessId='+$ExpectedPid)
if(-not $worker -or $worker.ExecutablePath -ne $oldPath){throw 'Worker PID/path changed; nothing stopped.'}
$projectXml=[xml](Get-Content -Encoding utf8 src/NhatTanHRM.Web/NhatTanHRM.csproj -Raw)
$secretId=[string]$projectXml.Project.PropertyGroup.UserSecretsId | Where-Object {$_}
$settings=Get-Content -Encoding utf8 src/NhatTanHRM.Web/appsettings.json -Raw | ConvertFrom-Json
$restartConnectionString=$settings.ConnectionStrings.DefaultConnection
$secretPath=Join-Path $env:APPDATA ('Microsoft/UserSecrets/'+$secretId+'/secrets.json')
if(Test-Path -LiteralPath $secretPath){$secrets=Get-Content -Encoding utf8 -LiteralPath $secretPath -Raw | ConvertFrom-Json;if($secrets.'ConnectionStrings:DefaultConnection'){$restartConnectionString=$secrets.'ConnectionStrings:DefaultConnection'}}
if($env:ConnectionStrings__DefaultConnection){$restartConnectionString=$env:ConnectionStrings__DefaultConnection}
$connectionOptions=New-Object System.Data.SqlClient.SqlConnectionStringBuilder($restartConnectionString)
if($connectionOptions.InitialCatalog -ne 'HRM_DB'){throw 'Expected HRM_DB.'}
$connection=New-Object System.Data.SqlClient.SqlConnection($restartConnectionString)
$heldLocks=[System.Collections.Generic.List[string]]::new()
$stopped=$false
try{
    $connection.Open();$command=$connection.CreateCommand();$command.CommandTimeout=10
    if($DrainNative){
        # Use exactly the same SQL session locks as BiometricCommandProcessor.Run.
        # Wait for in-flight native commands; queued children remain durable and
        # cannot cross into Running while these locks are held.
        $command.CommandText='SELECT Id FROM AttendanceDevices ORDER BY Id'
        $reader=$command.ExecuteReader();$deviceIds=[System.Collections.Generic.List[int]]::new()
        try{while($reader.Read()){$deviceIds.Add($reader.GetInt32(0))}}finally{$reader.Close()}
        foreach($deviceId in $deviceIds){
            $resource='Biometrics.DeviceCommand.'+$deviceId
            $command.Parameters.Clear();[void]$command.Parameters.AddWithValue('@resource',$resource)
            $command.CommandTimeout=20
            $command.CommandText="DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',@LockOwner='Session',@LockTimeout=15000; SELECT @r;"
            if([int]$command.ExecuteScalar() -lt 0){throw 'Could not drain native device commands; nothing stopped.'}
            $heldLocks.Add($resource)
        }
        $command.Parameters.Clear()
        $command.CommandText="SELECT COUNT(*) FROM BiometricOperations WHERE LeaseDeviceId IS NOT NULL OR State IN ('Running','WaitingForFinger','Saving','Verifying')"
        if([int]$command.ExecuteScalar() -ne 0){throw 'A capture lease or native operation still needs reconciliation; nothing stopped.'}
        $worker=Get-CimInstance Win32_Process -Filter ('ProcessId='+$ExpectedPid)
        if(-not $worker -or $worker.ExecutablePath -ne $oldPath){throw 'Worker PID/path changed; nothing stopped.'}
        Stop-Process -Id $ExpectedPid -ErrorAction Stop
        $stopped=$true
    }else{
    $command.CommandText="SELECT COUNT(*) FROM BiometricOperations WHERE LeaseDeviceId IS NOT NULL OR State IN ('Queued','Running','WaitingForFinger','Saving','Verifying','BatchRunning')"
    $deadline=[DateTimeOffset]::UtcNow.AddSeconds($WaitSeconds)
    $nextNotice=[DateTimeOffset]::MinValue
    while([int]$command.ExecuteScalar() -ne 0){
        if([DateTimeOffset]::UtcNow -ge $deadline){throw 'A capture, native operation or bulk batch is active; nothing stopped.'}
        if([DateTimeOffset]::UtcNow -ge $nextNotice){Write-Output 'Waiting for existing biometric operations to finish; no process stopped.';$nextNotice=[DateTimeOffset]::UtcNow.AddSeconds(30)}
        Start-Sleep -Seconds 5
    }
    }
}finally{
    foreach($resource in $heldLocks){
        $release=$connection.CreateCommand();$release.CommandTimeout=10
        $release.CommandText="EXEC sys.sp_releaseapplock @Resource=@resource,@LockOwner='Session';"
        [void]$release.Parameters.AddWithValue('@resource',$resource);[void]$release.ExecuteNonQuery()
    }
    $connection.Dispose()
}
$secrets=$null;$restartConnectionString=$null;$connectionOptions=$null
if(-not $stopped){
    $worker=Get-CimInstance Win32_Process -Filter ('ProcessId='+$ExpectedPid)
    if(-not $worker -or $worker.ExecutablePath -ne $oldPath){throw 'Worker PID/path changed while waiting; nothing stopped.'}
    Stop-Process -Id $ExpectedPid -ErrorAction Stop
}
for($attempt=0;$attempt -lt 20;$attempt++){
    if(-not (Get-NetTCPConnection -State Listen -LocalPort 7660,7661 -ErrorAction SilentlyContinue)){break}
    Start-Sleep -Milliseconds 250
}
if(Get-NetTCPConnection -State Listen -LocalPort 7660,7661 -ErrorAction SilentlyContinue){throw 'Worker listener still owned; no second Worker started.'}
$root=(Resolve-Path $ArtifactsRoot).Path
$arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+(Join-Path $repo 'tools/Run-BiometricSharedWorker.ps1')+'"'),'-Mode','Biometrics','-ArtifactsRoot',('"'+$ArtifactsRoot+'"'),'-McctestLanAddress','192.168.1.100')
if($FaceImageBaseUrl){
    $arguments+=@('-FaceImageBaseUrl',('"'+$FaceImageBaseUrl+'"'))
}
$launcher=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -WorkingDirectory $repo -WindowStyle Hidden -RedirectStandardOutput (Join-Path $root 'worker-lan.stdout.log') -RedirectStandardError (Join-Path $root 'worker-lan.stderr.log') -PassThru
Write-Output ('Worker launcher PID='+$launcher.Id)
