param(
    [Parameter(Mandatory=$true)][System.Net.IPAddress]$ListenAddress,
    [Parameter(Mandatory=$true)][System.Net.IPAddress]$ConnectAddress,
    [Parameter(Mandatory=$true)][string]$ResultPath
)
$ErrorActionPreference = 'Stop'
try {
    $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Windows administrator approval is required for port forwarding and firewall rules.' }
    $listen = $ListenAddress.ToString()
    $connect = $ConnectAddress.ToString()
    $interface = Get-NetIPAddress -AddressFamily IPv4 -IPAddress $listen -ErrorAction Stop
    if ($interface.InterfaceAlias -like '*WSL*' -or $listen -eq '0.0.0.0' -or $listen.StartsWith('127.')) { throw 'ListenAddress must be the selected physical LAN interface.' }
    if (-not ($connect.StartsWith('172.') -or $connect.StartsWith('192.168.') -or $connect.StartsWith('10.'))) { throw 'ConnectAddress must be the private WSL IPv4 address.' }
    $ports = @(17660,17661)
    $existing = @(& netsh interface portproxy show v4tov4)
    foreach ($port in $ports) {
        $mapping = $existing | Where-Object { $_ -match ('^\s*' + [regex]::Escape($listen) + '\s+' + $port + '\s+') }
        if ($mapping -and $mapping -notmatch ('\s' + [regex]::Escape($connect) + '\s+' + $port + '\s*$')) { throw "Port $port already maps to a different destination; nothing will be replaced." }
        $occupied = Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $_.LocalPort -eq $port -and $_.LocalAddress -in @($listen,'0.0.0.0','::') }
        if ($occupied -and -not $mapping) { throw "Port $port is already owned by another listener." }
    }
    $ruleName = 'NhatTanHRM.LinuxIsupLanTrial'
    $rule = Get-NetFirewallRule -Name $ruleName -ErrorAction SilentlyContinue
    if ($rule) {
        $address = $rule | Get-NetFirewallAddressFilter
        $filter = $rule | Get-NetFirewallPortFilter
        if ($rule.Group -ne 'NhatTanHRM Linux Development Trial' -or $address.LocalAddress -ne $listen -or
            (@($address.RemoteAddress) -join ',') -ne 'LocalSubnet' -or
            (@($filter.LocalPort | Sort-Object) -join ',') -ne '17660,17661') { throw 'An existing firewall rule differs from this explicit LAN trial.' }
        Enable-NetFirewallRule -Name $ruleName
    } else {
        New-NetFirewallRule -Name $ruleName -DisplayName 'NhatTanHRM Linux ISUP LAN trial' -Group 'NhatTanHRM Linux Development Trial' `
            -Direction Inbound -Action Allow -Protocol TCP -LocalAddress $listen -LocalPort $ports -RemoteAddress LocalSubnet -Profile Any | Out-Null
    }
    if ((Get-Service iphlpsvc).Status -ne 'Running') { Start-Service iphlpsvc }
    foreach ($port in $ports) {
        $mapping = $existing | Where-Object { $_ -match ('^\s*' + [regex]::Escape($listen) + '\s+' + $port + '\s+') }
        if (-not $mapping) {
            & netsh interface portproxy add v4tov4 "listenaddress=$listen" "listenport=$port" "connectaddress=$connect" "connectport=$port" protocol=tcp | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "Windows could not forward TCP port $port." }
        }
    }
    @{ Success=$true; ListenAddress=$listen; ConnectAddress=$connect; TcpPorts=$ports; RemoteScope='LocalSubnet' } | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding UTF8
} catch {
    @{ Success=$false; Error=$_.Exception.Message } | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding UTF8
    exit 1
}
