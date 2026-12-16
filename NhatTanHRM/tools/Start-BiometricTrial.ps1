param(
    [Parameter(Mandatory=$true)][ValidateSet('Web','Worker')][string]$Kind,
    [ValidatePattern('^[A-Za-z0-9_,-]{1,324}$')][string]$DeviceIds='MCCTEST',
    [ValidatePattern('^[0-9.]{7,15}$')][string]$AdvertisedAddress='192.168.1.100',
    [ValidateRange(1024,65535)][int]$CmsPort=17660,
    [ValidateRange(1024,65535)][int]$AlarmPort=17661,
    [ValidatePattern('^[A-Za-z0-9_-]{0,32}$')][string]$EmployeeDeviceCode='',
    [ValidateRange(1024,65535)][int]$WebPort=5086,
    [ValidateSet('http','https')][string]$WebScheme='http',
    [string]$ArtifactsRoot='artifacts/biometric-management-final'
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if((git -C $repo branch --show-current) -ne 'test/isup-biometric'){throw 'Use the test/isup-biometric worktree.'}
$ports=if($Kind -eq 'Web'){@($WebPort)}else{@($CmsPort,$AlarmPort)}
if($ports -contains 7660 -or $ports -contains 7661 -or $ports -contains 7190){throw 'Refusing Production listener ports.'}
foreach($port in $ports){if(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue){throw 'A selected trial port is already in use; no process was stopped.'}}
$logs=Join-Path $repo 'artifacts/biometric-management-final/trial'
New-Item -ItemType Directory -Path $logs -Force|Out-Null
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$arguments=@('-NoProfile','-ExecutionPolicy','Bypass','-File',('"'+(Join-Path $PSScriptRoot 'Run-BiometricTrial.ps1')+'"'),'-Kind',$Kind,'-DeviceIds',$DeviceIds,'-AdvertisedAddress',$AdvertisedAddress,'-CmsPort',[string]$CmsPort,'-AlarmPort',[string]$AlarmPort,'-WebPort',[string]$WebPort,'-WebScheme',$WebScheme)
$arguments+=@('-ArtifactsRoot',$ArtifactsRoot)
if($EmployeeDeviceCode){$arguments+=@('-EmployeeDeviceCode',$EmployeeDeviceCode)}
$launcher=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -WindowStyle Hidden -WorkingDirectory $repo -RedirectStandardOutput (Join-Path $logs ($Kind+'-'+$stamp+'.stdout.log')) -RedirectStandardError (Join-Path $logs ($Kind+'-'+$stamp+'.stderr.log')) -PassThru
[pscustomobject]@{Kind=$Kind;LauncherPID=$launcher.Id;Ports=($ports -join ',');Logs=$logs;Website=if($Kind -eq 'Web'){$WebScheme+'://localhost:'+$WebPort}else{''}}
