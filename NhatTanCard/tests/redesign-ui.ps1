param([string]$DebugEndpoint = 'http://127.0.0.1:9237')
$ErrorActionPreference = 'Stop'
# Reuse the existing CDP test driver, without its web/demo scenario.
$driver = [regex]::Split((Get-Content tests/browser.ps1 -Raw -Encoding UTF8), '(?m)^try \{', 2)[0]
. ([scriptblock]::Create($driver)) -DebugEndpoint $DebugEndpoint
$snapshots = (Resolve-Path artifacts/redesign-ui).Path
function Snapshot([string]$Name) {
    $uri = [Uri]::new((Join-Path $snapshots ($Name + '.html')))
    $null = Invoke-Cdp 'Page.navigate' @{url=$uri.AbsoluteUri}
    Wait-For "document.readyState === 'complete' && !!document.querySelector('.content')"
}
try {
    $null = Invoke-Cdp 'Page.enable'
    foreach ($viewport in @(@{name='desktop';width=1440;height=1000;mobile=$false}, @{name='mobile';width=390;height=844;mobile=$true})) {
        $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=$viewport.width;height=$viewport.height;deviceScaleFactor=1;mobile=$viewport.mobile}
        foreach ($name in @('paper-list','paper-editor','electronic-list','electronic-editor','electronic-wallets','business-report','commission-policy','commission-summary','commission-detail')) {
            Snapshot $name
            if ($name -eq 'electronic-editor') {
                $null = Invoke-Js @'
(() => {
    const form=document.querySelector('#electronic-document-form');
    const partner=form.elements.PartnerId;
    partner.value=Array.from(partner.options).find(o=>o.value&&!o.disabled).value;
    partner.dispatchEvent(new Event('change',{bubbles:true}));
    const row=document.querySelector('#electronic-lines tr'), product=row.querySelector('.product');
    product.value=Array.from(product.options).find(o=>o.value&&!o.disabled&&o.dataset.pincode==='true').value;
    product.dispatchEvent(new Event('change',{bubbles:true}));
    row.querySelector('.qty').value='12';row.querySelector('.qty').dispatchEvent(new Event('input',{bubbles:true}));
    row.querySelector('.rate').value='2.5';row.querySelector('.rate').dispatchEvent(new Event('input',{bubbles:true}));
    document.querySelector('[data-add-electronic]').click();
    const second=document.querySelector('#electronic-lines tr:last-child'), topup=second.querySelector('.product');
    topup.value=Array.from(topup.options).find(o=>o.value&&!o.disabled&&o.dataset.pincode==='false').value;
    topup.dispatchEvent(new Event('change',{bubbles:true}));
    second.querySelector('.nominal').value='2000000';second.querySelector('.nominal').dispatchEvent(new Event('input',{bubbles:true}));
    second.querySelector('.rate').value='2.64';second.querySelector('.rate').dispatchEvent(new Event('input',{bubbles:true}));
    return true;
})()
'@
                Check (Invoke-Js "document.querySelectorAll('#electronic-lines tr').length===2 && document.querySelector('#electronic-lines tr:last-child .qty').disabled && document.querySelector('[data-total=nominal]').textContent==='3.200.000'") 'Pincode quantity and Topup nominal share the horizontal editor'
                Check (Invoke-Js @'
(async () => {
    const original=window.fetch; let finish;
    window.fetch=()=>new Promise(resolve=>finish=resolve);
    document.querySelector('[data-electronic-preview]').click();
    const quantity=document.querySelector('#electronic-lines .qty');
    quantity.value='13';quantity.dispatchEvent(new Event('input',{bubbles:true}));
    finish({ok:true,json:async()=>({nominal:999,discount:0,amount:999,balance:999,expected:0})});
    await new Promise(resolve=>setTimeout(resolve,0));
    const valid=document.querySelector('[data-total=nominal]').textContent==='3.300.000';
    window.fetch=original;quantity.value='12';quantity.dispatchEvent(new Event('input',{bubbles:true}));
    return valid;
})()
'@) 'an older preview response cannot overwrite new input totals'
                $null = Invoke-Js "const q=document.querySelector('#electronic-lines .qty');q.focus();q.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true}));"
                Check (Invoke-Js "document.activeElement===document.querySelector('#electronic-lines .nominal')") 'Enter advances to the next input without submitting'
            }
            if ($name -eq 'commission-policy') {
                $null = Invoke-Js "document.querySelector('dialog')?.showModal()"
                Check (Invoke-Js "document.querySelector('[data-tiers]').closest('.panel').hidden") 'fixed commission hides unrelated tier fields'
                $null = Invoke-Js "(()=>{const mode=document.querySelector('[name=Mode]');mode.value='2';mode.dispatchEvent(new Event('change',{bubbles:true}));})()"
                Check (Invoke-Js "!document.querySelector('[data-tiers]').closest('.panel').hidden && document.querySelector('[name=Rate]').closest('label').hidden") 'tier commission shows its horizontal tier table'
                $null = Invoke-Js "(()=>{const mode=document.querySelector('[name=Mode]');mode.value='1';mode.dispatchEvent(new Event('change',{bubbles:true}));})()"
            }
            Check (Invoke-Js 'document.documentElement.scrollWidth <= innerWidth + 1') "$name fits $($viewport.name) viewport"
            Save-Shot "redesign-ui/$name-$($viewport.name).png"
        }
    }
} finally { $socket.Dispose(); $limit.Dispose() }
