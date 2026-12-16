param(
    [Parameter(Mandatory=$true)][System.Net.IPAddress]$ListenAddress,
    [Parameter(Mandatory=$true)][System.Net.IPAddress]$ConnectAddress,
    [Parameter(Mandatory=$true)][string]$ResultPath
)
$ErrorActionPreference='Stop'
try {
    $principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    if(-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Windows administrator approval is required.'}
    $listen=$ListenAddress.ToString();$connect=$ConnectAddress.ToString()
    $interface=Get-NetIPAddress -AddressFamily IPv4 -IPAddress $listen -ErrorAction Stop
    if($interface.InterfaceAlias -like '*WSL*' -or -not $listen.StartsWith('192.168.')){throw 'Expected the selected physical private LAN interface.'}
    if(-not ($connect.StartsWith('172.') -or $connect.StartsWith('192.168.') -or $connect.StartsWith('10.'))){throw 'Expected a private WSL destination.'}
    $existing=@(& netsh interface portproxy show v4tov4)
    $mapping=$existing | Where-Object {$_ -match ('^\s*'+[regex]::Escape($listen)+'\s+17662\s+')}
    if($mapping -and $mapping -notmatch ('\s'+[regex]::Escape($connect)+'\s+17662\s*$')){throw 'Port 17662 already forwards elsewhere.'}
    $occupied=Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object {$_.LocalPort -eq 17662 -and $_.LocalAddress -in @($listen,'0.0.0.0','::')}
    if($occupied -and -not $mapping){throw 'Port 17662 belongs to another listener.'}
    $name='NhatTanHRM.LinuxFaceLanTrial'
    $rule=Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue
    if($rule){
        $address=$rule | Get-NetFirewallAddressFilter;$port=$rule | Get-NetFirewallPortFilter
        if($rule.Group -ne 'NhatTanHRM Linux Development Trial' -or $address.LocalAddress -ne $listen -or (@($address.RemoteAddress) -join ',') -ne 'LocalSubnet' -or $port.LocalPort -ne '17662'){throw 'Existing firewall rule differs from this LAN face-transfer trial.'}
        Enable-NetFirewallRule -Name $name
    }else{
        New-NetFirewallRule -Name $name -DisplayName 'NhatTanHRM Linux face transfer LAN trial' -Group 'NhatTanHRM Linux Development Trial' -Direction Inbound -Action Allow -Protocol TCP -LocalAddress $listen -LocalPort 17662 -RemoteAddress LocalSubnet -Profile Any | Out-Null
    }
    if((Get-Service iphlpsvc).Status -ne 'Running'){Start-Service iphlpsvc}
    if(-not $mapping){
        & netsh interface portproxy add v4tov4 "listenaddress=$listen" listenport=17662 "connectaddress=$connect" connectport=17662 protocol=tcp | Out-Null
        if($LASTEXITCODE -ne 0){throw 'Windows could not forward TCP 17662.'}
    }
    @{Success=$true;ListenAddress=$listen;ConnectAddress=$connect;TcpPort=17662;RemoteScope='LocalSubnet'} | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding UTF8
}catch{
    @{Success=$false;Error=$_.Exception.Message} | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding UTF8
    exit 1
}
