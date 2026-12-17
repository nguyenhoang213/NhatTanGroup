param([string]$DebugEndpoint = 'http://127.0.0.1:9237')
$ErrorActionPreference = 'Stop'
$driver = [regex]::Split((Get-Content tests/browser.ps1 -Raw -Encoding UTF8), '(?m)^try \{', 2)[0]
. ([scriptblock]::Create($driver)) -DebugEndpoint $DebugEndpoint
$snapshots = (Resolve-Path artifacts/redesign-ui).Path
function Snapshot([string]$Name) {
    $uri = [Uri]::new((Join-Path $snapshots ($Name + '.html')))
    $null = Invoke-Cdp 'Page.navigate' @{url=$uri.AbsoluteUri}
    Wait-For "document.readyState === 'complete' && !!document.querySelector('.nav-group')"
}
try {
    $null = Invoke-Cdp 'Page.enable'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440;height=1000;deviceScaleFactor=1;mobile=$false}
    Snapshot 'local-dashboard'
    $null = Invoke-Js "localStorage.removeItem('nhattancard.sidebar.groups');localStorage.removeItem('card-sidebar')"
    Snapshot 'local-dashboard'
    Check (Invoke-Js "document.querySelectorAll('.nav-group').length===7 && document.querySelectorAll('.nav-link').length===24") 'seven groups and 24 real menu destinations'
    Check (Invoke-Js "Array.from(document.querySelectorAll('.sidebar .nav-link')).every(x=>getComputedStyle(x).height==='38px' && getComputedStyle(x).fontSize==='13px')") 'consistent 38px rows and 13px labels'
    Check (Invoke-Js "Array.from(document.querySelectorAll('.sidebar .nav-link .icon')).every(x=>getComputedStyle(x).width==='16px' && getComputedStyle(x).strokeWidth==='1.7px')") 'consistent 16px icons and stroke width'
    Check (Invoke-Js "document.querySelectorAll('.sidebar [aria-current=page]').length===1 && new Set(Array.from(document.querySelectorAll('.nav-group>summary')).map(x=>getComputedStyle(x).color)).size===1") 'single selected link and neutral group headings'
    $null = Invoke-Js "(()=>{const groups=document.querySelectorAll('.nav-group');groups.forEach((x,i)=>x.open=i<3);})()"
    Save-Shot 'redesign-ui/sidebar-desktop.png'
    $data = Invoke-Cdp 'Page.captureScreenshot' @{format='png';fromSurface=$true;clip=@{x=0;y=0;width=250;height=1000;scale=1}}
    [IO.File]::WriteAllBytes((Join-Path $snapshots 'sidebar-detail.png'),[Convert]::FromBase64String($data.data))
    $null = Invoke-Js "document.querySelectorAll('.nav-group')[3].open=true;new Promise(resolve=>setTimeout(resolve,60))"
    Snapshot 'local-dashboard'
    Check (Invoke-Js "document.querySelectorAll('.nav-group')[3].open") 'expanded group is remembered after reload'
    $null = Invoke-Js "document.querySelectorAll('.nav-group')[3].open=false;new Promise(resolve=>setTimeout(resolve,60))"
    Snapshot 'local-dashboard'
    Check (Invoke-Js "!document.querySelectorAll('.nav-group')[3].open") 'collapsed group is remembered after reload'
    $null = Invoke-Js "document.querySelectorAll('.nav-group').forEach(x=>x.open=true);new Promise(resolve=>setTimeout(resolve,60))"
    $brandTop = Invoke-Js "document.querySelector('.brand').getBoundingClientRect().top"
    $null = Invoke-Js "document.querySelector('.sidebar nav').scrollTop=10000"
    Check ((Invoke-Js "document.querySelector('.brand').getBoundingClientRect().top") -eq $brandTop) 'brand stays fixed while sidebar scrolls'
    Save-Shot 'redesign-ui/sidebar-bottom.png'
    foreach ($name in @('local-electronic','local-adjustments','local-funds','local-paper-report','local-electronic-report','local-profit','local-products','local-partners','local-accounts','local-permissions','local-commission')) {
        Snapshot $name
        Check (Invoke-Js "document.querySelectorAll('.sidebar [aria-current=page]').length===1") "$name selects exactly its own menu item"
        Check (Invoke-Js 'document.documentElement.scrollWidth<=innerWidth+1') "$name fits desktop viewport"
        if ($name -eq 'local-funds') {
            Check (Invoke-Js "document.querySelector('#electronic-fund-form [name=Outgoing]').value==='false' && document.querySelectorAll('main .metrics .metric').length===3") 'my supplier balances have separate summary and default deposit direction'
            Save-Shot 'redesign-ui/my-supplier-balances.png'
        }
    }
    $null = Invoke-Js "document.querySelector('[data-open=commission-policy]').click()"
    Check (Invoke-Js "document.querySelector('[name=Basis]').value==='2'") 'new commission policy defaults to actual sale revenue'
    Save-Shot 'redesign-ui/commission-revenue-default.png'
    Snapshot 'local-dashboard'
    $null = Invoke-Js "document.querySelector('#toggle-menu').click()"
    Wait-For "Math.abs(document.querySelector('.sidebar').getBoundingClientRect().width-68)<1"
    Check (Invoke-Js "document.body.classList.contains('collapsed') && document.querySelector('.sidebar').getBoundingClientRect().width===68") 'compact desktop keeps accessible icons'
    Save-Shot 'redesign-ui/sidebar-compact.png'
    $null = Invoke-Js "document.querySelector('#toggle-menu').click()"
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=390;height=844;deviceScaleFactor=1;mobile=$true}
    Snapshot 'local-dashboard'
    $null = Invoke-Js "document.querySelector('#toggle-menu').click();document.querySelectorAll('.nav-group').forEach((x,i)=>x.open=i<3)"
    Wait-For "document.querySelector('.sidebar').getBoundingClientRect().left>=-1"
    Check (Invoke-Js 'document.documentElement.scrollWidth<=innerWidth+1') 'mobile sidebar does not overflow the page'
    Save-Shot 'redesign-ui/sidebar-mobile.png'
} finally { $socket.Dispose(); $limit.Dispose() }
