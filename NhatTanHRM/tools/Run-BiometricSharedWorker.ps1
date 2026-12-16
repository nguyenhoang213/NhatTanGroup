param([ValidateSet('Biometrics','Restore')][string]$Mode='Biometrics',
    [string]$ArtifactsRoot='artifacts/biometric-management-live',
    [string]$McctestLanAddress='',
    [string]$FaceImageBaseUrl='')
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if((git -C $repo branch --show-current) -notin @('main','test/isup-biometric')){throw 'Use main or the biometric test branch.'}
foreach($port in @(7660,7661)){
    if(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue){throw 'Existing Worker still owns a listener. No process was stopped.'}
}
$binary=if($Mode -eq 'Restore'){
    Join-Path $repo 'artifacts/isup-biometric/running-worker-backup/NhatTanHRM.ISUP.Worker.exe'
}else{
    Join-Path $repo ($ArtifactsRoot+'/bin/NhatTanHRM.ISUP.Worker/release/NhatTanHRM.ISUP.Worker.exe')
}
if(-not(Test-Path -LiteralPath $binary -PathType Leaf)){throw 'Worker build is missing.'}
$secret=Import-Clixml -LiteralPath (Join-Path $repo 'artifacts/isup-biometric/worker-environment.dpapi.xml')
$credential=New-Object Management.Automation.PSCredential('local-worker',$secret)
$original=$credential.GetNetworkCredential().Password|ConvertFrom-Json
$start=New-Object Diagnostics.ProcessStartInfo
$start.FileName=$binary;$start.UseShellExecute=$false;$start.CreateNoWindow=$true
$start.WorkingDirectory=Join-Path $repo 'src/NhatTanHRM.ISUP.Worker'
$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
$start.EnvironmentVariables.Clear()
foreach($property in $original.PSObject.Properties){$start.EnvironmentVariables[$property.Name]=[string]$property.Value}
$start.EnvironmentVariables['Isup__BiometricTestEnabled']='false'
$start.EnvironmentVariables['Isup__BiometricsEnabled']=if($Mode -eq 'Biometrics'){'true'}else{'false'}
$start.EnvironmentVariables['Isup__BiometricsOnly']='false'
$start.EnvironmentVariables['Isup__CmsPort']='7660'
$start.EnvironmentVariables['Isup__AlarmTcpPort']='7661'
$start.EnvironmentVariables['Isup__AlarmUdpPort']='7661'
if($Mode -eq 'Biometrics' -and $FaceImageBaseUrl){
    $faceUri=$null
    if(-not [Uri]::TryCreate($FaceImageBaseUrl,[UriKind]::Absolute,[ref]$faceUri) -or $faceUri.Scheme -notin @('http','https') -or $faceUri.IsLoopback -or $faceUri.AbsolutePath -ne '/' -or $faceUri.UserInfo -or $faceUri.Query -or $faceUri.Fragment){throw 'Invalid terminal-reachable image base URL.'}
    $start.EnvironmentVariables['Isup__FaceImageBaseUrl']=$faceUri.AbsoluteUri
}
if($McctestLanAddress){
    $localTestIp=$null
    if(-not [System.Net.IPAddress]::TryParse($McctestLanAddress,[ref]$localTestIp) -or [System.Net.IPAddress]::IsLoopback($localTestIp)){throw 'Invalid MCCTEST LAN address.'}
    $start.EnvironmentVariables['Isup__DeviceAdvertisedAddresses__MCCTEST']=$localTestIp.ToString()
}
$secret=$null;$credential=$null;$original=$null
$process=New-Object Diagnostics.Process;$process.StartInfo=$start
if(-not $process.Start()){throw 'Worker did not start.'}
$start.EnvironmentVariables.Clear()
$stdout=$process.StandardOutput.BaseStream.CopyToAsync([Console]::OpenStandardOutput())
$stderr=$process.StandardError.BaseStream.CopyToAsync([Console]::OpenStandardError())
$process.WaitForExit();[Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($stdout,$stderr))
exit $process.ExitCode
