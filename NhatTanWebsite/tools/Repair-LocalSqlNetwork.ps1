param([Parameter(Mandatory=$true)][string]$ResultPath)
$ErrorActionPreference='Stop'
$result=@{Success=$false;Changed=$false;Message='';Service='';LocalConnection=$false}
try {
    $tcpRoot='HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQLServer\SuperSocketNetLib\Tcp'
    $oldIp=Join-Path $tcpRoot 'IP13'
    $loopback=Get-ItemProperty -LiteralPath (Join-Path $tcpRoot 'IP12')
    $old=Get-ItemProperty -LiteralPath $oldIp
    if($old.IpAddress -ne '172.26.32.1'){throw 'IP13 no longer matches the reviewed stale address.'}
    if($loopback.IpAddress -ne '127.0.0.1' -or $loopback.Enabled -ne 1 -or $loopback.TcpPort -ne '1433'){throw 'Loopback configuration no longer matches the reviewed configuration.'}
    Set-ItemProperty -LiteralPath $oldIp -Name Enabled -Value 0
    $result.Changed=$true
    Start-Service -Name MSSQLSERVER
    (Get-Service -Name MSSQLSERVER).WaitForStatus('Running',[TimeSpan]::FromSeconds(30))
    $result.Service=(Get-Service -Name MSSQLSERVER).Status.ToString()
    $client=New-Object Net.Sockets.TcpClient
    try {$task=$client.ConnectAsync('127.0.0.1',1433);if(-not $task.Wait(10000)){throw 'Local TCP connection timed out.'};$result.LocalConnection=$client.Connected}finally{$client.Dispose()}
    $result.Success=$result.Service -eq 'Running' -and $result.LocalConnection
    $result.Message='Disabled only stale IP13; SQL Server is running on localhost:1433. No SQL statements were executed.'
}catch{$result.Message=$_.Exception.Message}
$result | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding UTF8
if(-not $result.Success){exit 1}
