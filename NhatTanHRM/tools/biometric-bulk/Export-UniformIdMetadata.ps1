param([string]$OutputPath='artifacts/face-url-readback/uniform-id-metadata.json')
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Set-Location -LiteralPath $repo
$destination=[IO.Path]::GetFullPath((Join-Path $repo $OutputPath))
if(-not $destination.StartsWith((Join-Path $repo 'artifacts')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Metadata output must stay in workspace artifacts.'}
$project=[xml](Get-Content -Encoding UTF8 src/NhatTanHRM.Web/NhatTanHRM.csproj -Raw)
$secretId=[string]$project.Project.PropertyGroup.UserSecretsId|Where-Object {$_}
$settings=Get-Content -Encoding UTF8 src/NhatTanHRM.Web/appsettings.json -Raw|ConvertFrom-Json
$databaseText=$settings.ConnectionStrings.DefaultConnection
$secretPath=Join-Path $env:APPDATA ('Microsoft/UserSecrets/'+$secretId+'/secrets.json')
if(Test-Path -LiteralPath $secretPath){$secrets=Get-Content -Encoding UTF8 -LiteralPath $secretPath -Raw|ConvertFrom-Json;if($secrets.'ConnectionStrings:DefaultConnection'){$databaseText=$secrets.'ConnectionStrings:DefaultConnection'}}
if($env:ConnectionStrings__DefaultConnection){$databaseText=$env:ConnectionStrings__DefaultConnection}
$options=New-Object System.Data.SqlClient.SqlConnectionStringBuilder($databaseText)
if($options.InitialCatalog -ne 'HRM_DB'){throw 'Expected HRM_DB.'}
$connection=New-Object System.Data.SqlClient.SqlConnection($databaseText)
try{
    $connection.Open()
    function Read-Metadata([string]$query){
        $command=$connection.CreateCommand();$command.CommandText=$query;$command.CommandTimeout=15
        $reader=$command.ExecuteReader();$text=New-Object Text.StringBuilder
        try{while($reader.Read()){[void]$text.Append($reader.GetString(0))}}finally{$reader.Dispose()}
        $rows=$text.ToString()|ConvertFrom-Json
        foreach($row in $rows){Write-Output $row}
    }
    $result=[ordered]@{
        Employees=Read-Metadata 'SELECT EmployeeID,EmployeeCode,isActive FROM Employees ORDER BY EmployeeCode FOR JSON PATH'
        Devices=Read-Metadata 'SELECT Id,Name,IsActive,IsRegistered,IsupOnline FROM AttendanceDevices WHERE IsActive=1 AND IsRegistered=1 ORDER BY Id FOR JSON PATH'
        Bindings=Read-Metadata 'SELECT DeviceId,EmployeeId,DeviceEmployeeCode,NumericId,State,EffectiveFrom FROM AttendanceDeviceEmployeeMappings ORDER BY EmployeeId,DeviceId FOR JSON PATH'
        Common=Read-Metadata 'SELECT EmployeeId,DeviceEmployeeCode,IsActive,EffectiveFrom,EffectiveTo FROM AttendanceEmployeeMappings ORDER BY EmployeeId FOR JSON PATH'
    }
    $result|ConvertTo-Json -Depth 8|Set-Content -Encoding UTF8 -LiteralPath $destination
    Write-Output 'Exported identity metadata only; no database or device changes.'
}finally{$connection.Dispose();$databaseText=$null;$secrets=$null}
