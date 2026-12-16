# Read-only independent aggregate checks against the existing Development database.
$ErrorActionPreference = 'Stop'
$secretFile = Join-Path $env:APPDATA 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json'
$config = Get-Content -LiteralPath $secretFile -Raw -Encoding UTF8 | ConvertFrom-Json
$connectionString = $config.'ConnectionStrings:DefaultConnection'
if (-not $connectionString) { $connectionString = $config.ConnectionStrings.DefaultConnection }
if (-not $connectionString) {
    foreach ($settingsFile in @('appsettings.json','appsettings.Development.json')) {
        $settingsPath = Join-Path $PSScriptRoot "../../NhatTanHRM/$settingsFile"
        if (Test-Path -LiteralPath $settingsPath) {
            $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($settings.ConnectionStrings.DefaultConnection) { $connectionString = $settings.ConnectionStrings.DefaultConnection }
        }
    }
}
if ($env:ConnectionStrings__DefaultConnection) { $connectionString = $env:ConnectionStrings__DefaultConnection }
if (-not $connectionString) { throw 'Development connection is not configured.' }
$connection = New-Object System.Data.SqlClient.SqlConnection $connectionString
if ($connection.Database -ne 'HRM_DB') { throw 'Expected the existing HRM_DB.' }
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = @'
DECLARE @today date=CONVERT(date,DATEADD(hour,7,SYSUTCDATETIME()));
DECLARE @from datetime2=DATEADD(hour,-7,CONVERT(datetime2,DATEFROMPARTS(YEAR(@today),MONTH(@today),1)));
DECLARE @until datetime2=DATEADD(month,1,@from);
SELECT
(SELECT COUNT(*) FROM Employees WHERE isActive=1) AS employees,
(SELECT COUNT(DISTINCT e.EmployeeId) FROM AttendanceEvents e JOIN Employees p ON p.EmployeeID=e.EmployeeId
 WHERE p.isActive=1 AND e.Kind=1 AND e.Status IN (2,3) AND e.OccurredAt>=DATEADD(hour,-7,CONVERT(datetime2,@today))
 AND e.OccurredAt<DATEADD(hour,17,CONVERT(datetime2,@today)) AND e.OccurredAt<=SYSUTCDATETIME()) AS present,
((SELECT COUNT(*) FROM WorkRequests WHERE Status=0 AND CreatedAt>=@from AND CreatedAt<@until)+
 (SELECT COUNT(*) FROM EmployeeChangeRequests WHERE Status='Pending' AND RequestDate>=DATEADD(hour,7,@from) AND RequestDate<DATEADD(hour,7,@until))) AS requests;
'@
    $reader = $command.ExecuteReader()
    if ($reader.Read()) {
        $totals = @{employees=$reader.GetInt32(0);present=$reader.GetInt32(1);requests=$reader.GetInt32(2)}
        $totals | ConvertTo-Json -Compress
    }
    $reader.Close()
} finally { $connection.Dispose() }
