param([switch]$Apply, [switch]$ResumeCreatedLogin)
$ErrorActionPreference = 'Stop'
if (!$Apply) { throw 'Requires -Apply and prior operator approval: changes SQL authentication, networking and restarts MSSQLSERVER.' }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$logPath = Join-Path $repoRoot 'artifacts/isup-linux-probe/sql-trial-setup.log'
function Note([string]$text) { $text | Out-File -LiteralPath $logPath -Append -Encoding utf8 }
$stage = 'preflight'
$connection = $null
try {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Administrator rights required.' }
    $env:WSL_UTF8 = '1'
    $instanceId = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL').MSSQLSERVER
    if (!$instanceId) { throw 'Default SQL instance missing.' }
    $sqlRoot = "HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\$instanceId\MSSQLServer"
    $tcpRoot = "$sqlRoot\SuperSocketNetLib\Tcp"
    $routes = (& wsl.exe -d Ubuntu -u root -- ip -j route) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw 'WSL route inspection failed.' }
    $defaultRoute = @($routes | Where-Object dst -eq 'default')
    $localRoute = @($routes | Where-Object { $_.dev -eq 'eth0' -and $_.prefsrc })
    if ($defaultRoute.Count -ne 1 -or $localRoute.Count -ne 1) { throw 'WSL address is ambiguous.' }
    $wslHost = $defaultRoute[0].gateway
    $wslClient = $localRoute[0].prefsrc
    $adapter = @(Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -eq $wslHost -and $_.InterfaceAlias -like '*WSL*' })
    if ($adapter.Count -ne 1) { throw 'WSL gateway is not the local WSL adapter.' }
    $firewallName = 'NhatTanHRM.LinuxSqlTrial'
    if (Get-NetFirewallRule -Name $firewallName -ErrorAction SilentlyContinue) { throw 'Trial firewall rule already exists; review before changing it.' }
    if (Get-NetTCPConnection -State Listen -LocalPort 1433 -ErrorAction SilentlyContinue) { throw 'Port 1433 is already in use.' }
    $settings = Get-Content (Join-Path $repoRoot 'src/NhatTanHRM.Web/appsettings.json') -Raw | ConvertFrom-Json
    $connection = New-Object System.Data.SqlClient.SqlConnection $settings.ConnectionStrings.DefaultConnection
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = "SELECT CASE WHEN DB_NAME()=N'HRM_DB' AND CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))=CONVERT(nvarchar(128),@machine) AND SERVERPROPERTY('InstanceName') IS NULL AND IS_SRVROLEMEMBER('sysadmin')=1 THEN 1 ELSE 0 END"
    [void]$command.Parameters.AddWithValue('@machine', $env:COMPUTERNAME)
    if ([int]$command.ExecuteScalar() -ne 1) { throw 'Unexpected SQL instance/database or missing sysadmin permission.' }
    $command.Parameters.Clear()
    $command.CommandText = "SELECT (SELECT COUNT(*) FROM sys.server_principals WHERE name=N'hrm_linux_trial')+(SELECT COUNT(*) FROM sys.database_principals WHERE name=N'hrm_linux_trial')"
    $existingPrincipals = [int]$command.ExecuteScalar()
    if ($existingPrincipals -ne 0 -and !$ResumeCreatedLogin) { throw 'Trial login/user already exists; do not replace its credentials or permissions.' }
    if ($ResumeCreatedLogin) {
        if ($existingPrincipals -ne 2 -or !(Test-Path -LiteralPath $logPath) -or
            !((Get-Content -LiteralPath $logPath -Raw) -match 'FAILED at stage=store-private-configuration')) {
            throw 'No matching interrupted creation step to resume.'
        }
        $command.CommandText = @'
SELECT CASE WHEN
    EXISTS (SELECT 1 FROM sys.server_principals WHERE name=N'hrm_linux_trial' AND type='S'
            AND create_date>DATEADD(minute,-30,GETDATE())) AND
    NOT EXISTS (SELECT 1 FROM sys.server_role_members WHERE member_principal_id=SUSER_ID(N'hrm_linux_trial')) AND
    NOT EXISTS (SELECT 1 FROM sys.dm_exec_sessions WHERE login_name=N'hrm_linux_trial') AND
    IS_ROLEMEMBER('db_datareader','hrm_linux_trial')=1 AND IS_ROLEMEMBER('db_datawriter','hrm_linux_trial')=1 AND
    (SELECT COUNT(*) FROM sys.database_role_members WHERE member_principal_id=USER_ID(N'hrm_linux_trial'))=2
    THEN 1 ELSE 0 END
'@
        if ([int]$command.ExecuteScalar() -ne 1) { throw 'Interrupted principal does not match this task; review before changing credentials.' }
    }
    $command.CommandText = 'SELECT COUNT(*) FROM dbo.__EFMigrationsHistory'
    $migrationCount = [int]$command.ExecuteScalar()
    $service = Get-CimInstance Win32_Service -Filter "Name='MSSQLSERVER'"
    if ($service.State -ne 'Running') { throw 'SQL Server must already be running.' }
    if ($service.PathName -notmatch '^"([^\"]+\.exe)"') { throw 'Cannot determine SQL Server executable.' }
    $serverExecutable = $Matches[1]
    Note "Approved setup started. Endpoint=$wslHost`:1433; only WSL client=$wslClient. Existing migration history entries=$migrationCount."

    $stage = 'create-login'
    $random = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($random) } finally { $rng.Dispose() }
    $password = 'Hrm!9Aa' + [Convert]::ToBase64String($random)
    $command.CommandText = @'
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM sys.server_principals WHERE name=N'hrm_linux_trial') OR
   EXISTS (SELECT 1 FROM sys.database_principals WHERE name=N'hrm_linux_trial')
    THROW 50001, 'Trial principal already exists.', 1;
DECLARE @ddl nvarchar(max)=N'CREATE LOGIN [hrm_linux_trial] WITH PASSWORD='+QUOTENAME(@password,'''')+
    N', DEFAULT_DATABASE=[HRM_DB], CHECK_POLICY=ON, CHECK_EXPIRATION=OFF';
EXEC sys.sp_executesql @ddl;
CREATE USER [hrm_linux_trial] FOR LOGIN [hrm_linux_trial];
ALTER ROLE [db_datareader] ADD MEMBER [hrm_linux_trial];
ALTER ROLE [db_datawriter] ADD MEMBER [hrm_linux_trial];
COMMIT TRANSACTION;
'@
    if ($ResumeCreatedLogin) {
        $command.CommandText = @'
DECLARE @ddl nvarchar(max)=N'ALTER LOGIN [hrm_linux_trial] WITH PASSWORD='+QUOTENAME(@password,'''');
EXEC sys.sp_executesql @ddl;
'@
    }
    [void]$command.Parameters.Add('@password',[System.Data.SqlDbType]::NVarChar,128)
    $command.Parameters['@password'].Value = $password
    [void]$command.ExecuteNonQuery()
    $command.Parameters.Clear()
    Note 'hrm_linux_trial has HRM_DB reader/writer roles only. No application grants, business records or schema changed.'

    $stage = 'store-private-configuration'
    $linuxConnection = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $linuxConnection['Data Source'] = "tcp:$wslHost,1433"
    $linuxConnection['Initial Catalog'] = 'HRM_DB'
    $linuxConnection['User ID'] = 'hrm_linux_trial'
    $linuxConnection['Password'] = $password
    $linuxConnection['Encrypt'] = $true
    $linuxConnection['TrustServerCertificate'] = $true
    $linuxConnection['Connect Timeout'] = 5
    $linuxConnection['ConnectRetryCount'] = 0
    $linuxConnection['Application Name'] = 'NhatTanHRM Linux local trial'
    $linuxScript = '/mnt/' + $repoRoot.Substring(0,1).ToLowerInvariant() + $repoRoot.Substring(2).Replace('\','/') + '/tools/linux-system/store_sql_secret.py'
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = "$env:WINDIR/System32/wsl.exe"
    $start.Arguments = "-d Ubuntu -u root -- python3 `"$linuxScript`""
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [Diagnostics.Process]::Start($start)
    $process.StandardInput.WriteLine($linuxConnection.ConnectionString)
    $process.StandardInput.Close()
    $privateOutput = $process.StandardOutput.ReadToEnd()
    $privateError = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw 'Could not store private Linux connection configuration; credentials were not printed.' }
    Note 'Stored Linux connection configuration over stdin, outside the repository, mode 0600.'
    $password = $null
    $linuxConnection['Password'] = ''

    $stage = 'enable-restricted-network'
    $ipKeys = @(Get-ChildItem $tcpRoot | Where-Object PSChildName -match '^IP\d+$')
    foreach ($key in $ipKeys) { Set-ItemProperty -LiteralPath $key.PSPath -Name Enabled -Value 0 }
    foreach ($address in @('127.0.0.1',$wslHost)) {
        $existing = @($ipKeys | Where-Object { (Get-ItemProperty -LiteralPath $_.PSPath).IpAddress -eq $address })
        if ($existing.Count -gt 1) { throw 'Duplicate SQL interface configuration.' }
        if ($existing.Count -eq 1) { $ipPath = $existing[0].PSPath }
        else {
            $numbers = @(Get-ChildItem $tcpRoot | Where-Object PSChildName -match '^IP\d+$' | ForEach-Object { [int]($_.PSChildName.Substring(2)) })
            $nextNumber = ($numbers | Measure-Object -Maximum).Maximum + 1
            $ipPath = Join-Path $tcpRoot "IP$nextNumber"
            [void](New-Item -Path $ipPath)
            [void](New-ItemProperty -LiteralPath $ipPath -Name IpAddress -PropertyType String -Value $address)
            [void](New-ItemProperty -LiteralPath $ipPath -Name Active -PropertyType DWord -Value 1)
        }
        [void](New-ItemProperty -LiteralPath $ipPath -Name Enabled -PropertyType DWord -Value 1 -Force)
        [void](New-ItemProperty -LiteralPath $ipPath -Name TcpPort -PropertyType String -Value '1433' -Force)
        [void](New-ItemProperty -LiteralPath $ipPath -Name TcpDynamicPorts -PropertyType String -Value '' -Force)
    }
    Set-ItemProperty -LiteralPath $tcpRoot -Name ListenOnAllIPs -Value 0
    Set-ItemProperty -LiteralPath $tcpRoot -Name Enabled -Value 1
    Set-ItemProperty -LiteralPath $sqlRoot -Name LoginMode -Value 2
    [void](New-NetFirewallRule -Name $firewallName -DisplayName 'NhatTanHRM Linux SQL trial (WSL only)' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 1433 -LocalAddress $wslHost -RemoteAddress $wslClient -Profile Any -Program $serverExecutable)
    Note 'Enabled Mixed Mode; SQL TCP binds loopback and WSL host address only, with an inbound rule limited to the current WSL client.'
    $connection.Close()

    $stage = 'restart-sql'
    $dependentNames = @((Get-Service MSSQLSERVER -DependentServices) | Where-Object Status -eq 'Running' | Select-Object -ExpandProperty Name)
    foreach ($name in $dependentNames) { Stop-Service -Name $name }
    Restart-Service -Name MSSQLSERVER
    (Get-Service MSSQLSERVER).WaitForStatus('Running',[TimeSpan]::FromSeconds(45))
    foreach ($name in $dependentNames) { Start-Service -Name $name }
    Note 'Restarted MSSQLSERVER once; previously running dependent SQL services restored.'
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = "SELECT CONVERT(int,SERVERPROPERTY('IsIntegratedSecurityOnly'))"
    if ([int]$command.ExecuteScalar() -ne 0) { throw 'Mixed Mode not active after restart.' }
    $command.CommandText = 'SELECT COUNT(*) FROM dbo.__EFMigrationsHistory'
    if ([int]$command.ExecuteScalar() -ne $migrationCount) { throw 'Migration history count changed; investigate.' }
    Note 'PASS: Windows Authentication still connects to HRM_DB; Mixed Mode active; migration history count unchanged.'
    Note 'Setup completed. Next: verify SQL login and migration metadata from Linux, then restart only the Linux Web/Worker.'
} catch {
    Note "FAILED at stage=$stage; script line=$($_.InvocationInfo.ScriptLineNumber); exception type=$($_.Exception.GetType().FullName). No credentials printed. Inspect current state before retrying."
    exit 1
} finally {
    if ($connection) { $connection.Dispose() }
}
