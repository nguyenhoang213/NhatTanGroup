param(
    [Parameter(Mandatory=$true)][ValidateSet('Web','Worker')][string]$Kind,
    [string]$DeviceIds='MCCTEST',
    [string]$AdvertisedAddress='192.168.1.100',
    [ValidateRange(1024,65535)][int]$CmsPort=17660,
    [ValidateRange(1024,65535)][int]$AlarmPort=17661,
    [string]$EmployeeDeviceCode='',
    [ValidateRange(1024,65535)][int]$WebPort=5086,
    [ValidateSet('http','https')][string]$WebScheme='http',
    [string]$ArtifactsRoot='artifacts/biometric-management-final'
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=if($Kind -eq 'Web'){'NhatTanHRM'}else{'NhatTanHRM.ISUP.Worker'}
$binary=Join-Path $repo ($ArtifactsRoot+'/bin/'+$project+'/release/'+$project+'.exe')
if(-not(Test-Path -LiteralPath $binary -PathType Leaf)){throw 'Build the reviewed trial first.'}
$start=New-Object Diagnostics.ProcessStartInfo
$start.FileName=$binary;$start.UseShellExecute=$false;$start.CreateNoWindow=$true
$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
$start.WorkingDirectory=Join-Path $repo $(if($Kind -eq 'Web'){'src/NhatTanHRM.Web'}else{'src/NhatTanHRM.ISUP.Worker'})
# Reuse the original local environment without exposing secrets on a command line or in source.
$protectedEnvironment=Join-Path $repo 'artifacts/isup-biometric/worker-environment.dpapi.xml'
if(Test-Path -LiteralPath $protectedEnvironment){
    $secret=Import-Clixml -LiteralPath $protectedEnvironment
    $credential=New-Object Management.Automation.PSCredential('local-worker',$secret)
    $original=$credential.GetNetworkCredential().Password|ConvertFrom-Json
    foreach($property in $original.PSObject.Properties){
        if($property.Name -match '^(ConnectionStrings__|Isup__)'){$start.EnvironmentVariables[$property.Name]=[string]$property.Value}
    }
    $secret=$null;$credential=$null;$original=$null
}
$start.EnvironmentVariables['DOTNET_ENVIRONMENT']='Development'
$start.EnvironmentVariables['ASPNETCORE_ENVIRONMENT']='Development'
if($Kind -eq 'Web'){
    $start.EnvironmentVariables['ASPNETCORE_URLS']=$WebScheme+'://localhost:'+$WebPort
    $start.EnvironmentVariables['urls']=$WebScheme+'://localhost:'+$WebPort
}else{
    if($CmsPort -eq 7660 -or $AlarmPort -eq 7661){throw 'Trial must use separate CMS/Alarm ports.'}
    $allowed=@($DeviceIds.Split(',')|ForEach-Object {$_.Trim()})
    if($allowed.Count -lt 1 -or $allowed.Count -gt 4 -or @($allowed|Where-Object {$_ -notmatch '^[A-Za-z0-9_-]{1,80}$'}).Count -gt 0){throw 'Specify one to four explicit device IDs.'}
    for($i=0;$i -lt $allowed.Count;$i++){$start.EnvironmentVariables['Isup__BiometricAllowedDevices__'+$i]=$allowed[$i]}
    $start.EnvironmentVariables['Isup__BiometricTestEnabled']='false'
    $start.EnvironmentVariables['Isup__BiometricsEnabled']='true'
    $start.EnvironmentVariables['Isup__BiometricsOnly']='true'
    $start.EnvironmentVariables['Isup__CmsPort']=[string]$CmsPort
    $start.EnvironmentVariables['Isup__AlarmTcpPort']=[string]$AlarmPort
    $start.EnvironmentVariables['Isup__AlarmUdpPort']=[string]$AlarmPort
    $start.EnvironmentVariables['Isup__AdvertisedAddress']=$AdvertisedAddress
    $start.EnvironmentVariables['Isup__BiometricTrialEmployeeCode']=$EmployeeDeviceCode
}
$process=New-Object Diagnostics.Process;$process.StartInfo=$start
if(-not $process.Start()){throw 'Trial process did not start.'}
$start.EnvironmentVariables.Clear()
$stdout=$process.StandardOutput.BaseStream.CopyToAsync([Console]::OpenStandardOutput())
$stderr=$process.StandardError.BaseStream.CopyToAsync([Console]::OpenStandardError())
$process.WaitForExit();[Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($stdout,$stderr))
exit $process.ExitCode
