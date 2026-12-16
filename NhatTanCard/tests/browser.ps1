param([string]$App = 'http://127.0.0.1:5230', [string]$DebugEndpoint = 'http://127.0.0.1:9228')
$ErrorActionPreference = 'Stop'
$script:commandId = 0
$tab = (Invoke-RestMethod "$DebugEndpoint/json/list") | Where-Object type -eq 'page' | Select-Object -First 1
$socket = [Net.WebSockets.ClientWebSocket]::new()
$limit = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(90))
$null = $socket.ConnectAsync([Uri]$tab.webSocketDebuggerUrl, $limit.Token).GetAwaiter().GetResult()
function Invoke-Cdp($Method, $Params = @{}) {
    $script:commandId++
    $id = $script:commandId
    $bytes = [Text.Encoding]::UTF8.GetBytes((@{id=$id; method=$Method; params=$Params} | ConvertTo-Json -Depth 12 -Compress))
    $socket.SendAsync([ArraySegment[byte]]::new($bytes), [Net.WebSockets.WebSocketMessageType]::Text, $true, $limit.Token).GetAwaiter().GetResult()
    $buffer = [byte[]]::new(16384)
    do {
        $stream = [IO.MemoryStream]::new()
        do {
            $frame = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $limit.Token).GetAwaiter().GetResult()
            if ($frame.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { throw 'Browser closed connection.' }
            $stream.Write($buffer, 0, $frame.Count)
        } until ($frame.EndOfMessage)
        $message = [Text.Encoding]::UTF8.GetString($stream.ToArray()) | ConvertFrom-Json
        $stream.Dispose()
    } until ($message.id -eq $id)
    if ($message.error) { throw ($message.error | ConvertTo-Json -Compress) }
    return $message.result
}
function Invoke-Js([string]$Expression) {
    $result = Invoke-Cdp 'Runtime.evaluate' @{expression=$Expression; returnByValue=$true; awaitPromise=$true}
    if ($result.exceptionDetails) { throw ($result.exceptionDetails | ConvertTo-Json -Depth 6 -Compress) }
    return $result.result.value
}
function Wait-For([string]$Expression) {
    for ($i = 0; $i -lt 65; $i++) {
        try { if (Invoke-Js $Expression) { return } } catch { if ($limit.IsCancellationRequested) { throw } }
        Start-Sleep -Milliseconds 180
    }
    throw "Browser did not reach expected state: $Expression ($(Invoke-Js 'location.href'))"
}
function Check($Value, $Message) {
    if (!$Value) { throw $Message }
    Write-Output "PASS $Message"
}
function Go([string]$Path, [string]$Selector) {
    $null = Invoke-Cdp 'Page.navigate' @{url="$App$Path"}
    Wait-For "document.readyState === 'complete' && !!document.querySelector('$Selector')"
}
function Login([string]$Username) {
    Go '/Account/Login' 'input[name=username]'
    $null = Invoke-Js "document.querySelector('input[name=username]').value='$Username';document.querySelector('input[name=password]').value='Card!Smoke2026';document.querySelector('form').requestSubmit()"
    Wait-For "!!document.querySelector('.metrics') && location.pathname !== '/Account/Login'"
}
function Save-Shot([string]$Filename) {
    $data = Invoke-Cdp 'Page.captureScreenshot' @{format='png';fromSurface=$true}
    [IO.File]::WriteAllBytes((Join-Path (Resolve-Path artifacts) $Filename), [Convert]::FromBase64String($data.data))
}

try {
    New-Item -ItemType Directory -Force -Path artifacts | Out-Null
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440; height=1000; deviceScaleFactor=1; mobile=$false}
    $null = Invoke-Cdp 'Network.clearBrowserCookies'
    Login 'acceptance-admin'
    Check (Invoke-Js "document.querySelector('link[rel=icon]').href.includes('favicon.ico')") 'NhatTan favicon is linked'
    Check (Invoke-Js "document.querySelectorAll('canvas').length >= 5 && document.querySelectorAll('.metric').length === 6") 'desktop dashboard and charts'
    Save-Shot 'dashboard-desktop.png'
    Go '/Documents/Edit?kind=Receipt&company=1' '#serial-groups .product'
    Check (Invoke-Js "document.querySelectorAll('.serial-editor table').length === 1 && document.querySelectorAll('#serial-groups th').length === 8 && !document.querySelector('.serial-bulk-rate').open") 'receipt uses one eight-column table and hides bulk discount fields'
    $null = Invoke-Js "document.getElementById('CompanyId').nextElementSibling.click();const picker=document.querySelector('.select-popup input');picker.value='sai gon';picker.dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelectorAll('.select-popup [role=option]').length === 1 && document.querySelector('.select-popup [role=option]').textContent.includes('Sài Gòn')") 'searches companies without Vietnamese accents'
    $null = Invoke-Js "document.querySelector('.select-popup input').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}))"
    Check (Invoke-Js "document.getElementById('CompanyId').value === '2'") 'keyboard selection updates native company value'
    $null = Invoke-Js "document.getElementById('CompanyId').nextElementSibling.click();const filter=document.querySelector('.select-popup input');filter.value='ha noi';filter.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('.select-popup [role=option]').click();document.getElementById('PartnerId').nextElementSibling.click();const supplier=document.querySelector('.select-popup input');supplier.value='doi tac thu';supplier.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('.select-popup [role=option]').click()"
    Check (Invoke-Js "document.getElementById('PartnerId').value === '1' && document.getElementById('CompanyId').value === '1'") 'supplier search preserves the form values'
    $null = Invoke-Js "document.querySelector('#serial-groups .product').nextElementSibling.click();const face=document.querySelector('.select-popup input');face.value='vt100';face.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('.select-popup [role=option]').click()"
    Check (Invoke-Js "document.querySelector('#serial-groups .product').value === '1'") 'finds a denomination by its short card code'
    $null = Invoke-Js "document.getElementById('PartnerId').value='1';document.getElementById('PartnerId').dispatchEvent(new Event('change'));const row=document.querySelector('#serial-groups .serial-range');row.querySelector('.start').value='0980';row.querySelector('.qty').value='6';row.querySelector('.qty').dispatchEvent(new Event('input',{bubbles:true}));"
    Wait-For "document.querySelector('.rate').value === '6'"
    Check (Invoke-Js "document.querySelector('#total-qty').textContent === '6'") 'browser discount and leading-zero serial arithmetic'
    Check (Invoke-Js "document.querySelector('.serial-group-footer [data-group-total=qty]').textContent === '6' && document.querySelector('[data-range-amount]').textContent === '564.000' && document.querySelector('[data-group-total=amount]').textContent === '564.000'") 'range amount and group subtotal show in the amount column'
    Check (Invoke-Js "document.querySelector('#serial-groups .end').value === '0985' && getComputedStyle(document.querySelector('.document-sticky-footer')).position === 'sticky'") 'quantity derives the end serial and the totals bar is sticky'
    $null = Invoke-Js "document.querySelector('#serial-groups .start').focus()"
    $null = Invoke-Cdp 'Input.dispatchKeyEvent' @{type='rawKeyDown';key='Tab';code='Tab';windowsVirtualKeyCode=9}
    $null = Invoke-Cdp 'Input.dispatchKeyEvent' @{type='keyUp';key='Tab';code='Tab';windowsVirtualKeyCode=9}
    Check (Invoke-Js "document.activeElement.matches('#serial-groups .end')") 'Tab follows the serial columns'
    $null = Invoke-Js "const quantity=document.querySelector('#serial-groups .qty');quantity.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true}))"
    Check (Invoke-Js "document.querySelectorAll('#serial-groups tr.serial-range').length === 2 && document.activeElement.matches('.start') && document.activeElement.value === ''") 'Enter adds a range and focuses its start'
    Check (Invoke-Js "!!document.querySelector('#serial-groups tbody tr:first-child .product') && !document.querySelector('#serial-groups tbody tr:nth-child(2) .product') && document.querySelector('#serial-groups tbody tr:first-child').getBoundingClientRect().height <= 38") 'card controls appear in the first compact range row only'
    $null = Invoke-Js "const rate=document.querySelector('.rate');rate.value='8';rate.dispatchEvent(new Event('input',{bubbles:true}));document.getElementById('PartnerId').dispatchEvent(new Event('change'));document.getElementById('preview').click()"
    Wait-For "document.querySelector('#preview-feedback').classList.contains('success')"
    Check (Invoke-Js "document.querySelector('.rate').value === '8'") 'manual discount survives header change'
    $null = Invoke-Js "document.querySelector('button[name=confirm][value=false]').click()"
    Wait-For "location.pathname.includes('/Detail') && !!document.querySelector('main table')"
    Check (Invoke-Js "document.querySelector('main').textContent.includes('0980')") 'saving draft through MVC'
    $null = Invoke-Js "window.confirm = () => true; document.querySelector('form[action*=Confirm] button').click()"
    Wait-For "document.querySelector('main').textContent.includes('Đã xác nhận')"
    Check (Invoke-Js "document.querySelector('main').textContent.includes('0985')") 'confirming saved receipt updates status'
    Go '/Documents/Edit?kind=Receipt&company=1' '#serial-groups .product'
    $null = Invoke-Js "document.querySelector('[data-open=import-dialog]').click()"
    $dom = Invoke-Cdp 'DOM.getDocument'
    $file = Invoke-Cdp 'DOM.querySelector' @{nodeId=$dom.root.nodeId; selector='#import-file'}
    $null = Invoke-Cdp 'DOM.setFileInputFiles' @{nodeId=$file.nodeId; files=@((Resolve-Path artifacts/browser-import.xlsx).Path)}
    $null = Invoke-Js "document.getElementById('apply-import').click()"
    Wait-For "document.querySelector('#serial-groups .start').value === '0991'"
    Check (Invoke-Js "document.querySelector('#serial-groups .rate').value === '4'") 'XLSX import preserves serial and discount'
    $null = Invoke-Js "document.querySelector('[data-open=paste-dialog]').click();document.getElementById('paste-data').value=['Viettel','100,000','0995','0996','5'].join(String.fromCharCode(9));document.getElementById('apply-paste').click()"
    Wait-For "document.querySelectorAll('#serial-groups tr.serial-range').length === 2"
    Check (Invoke-Js "document.querySelector('#total-qty').textContent === '5'") 'Excel paste appends and recalculates total'
    Check (Invoke-Js "Array.from(document.querySelectorAll('#serial-groups .rate')).map(x=>x.value).join(',') === '4,5'") 'Excel creates separate groups for one card type with different discounts'
    $null = Invoke-Js "document.querySelector('.serial-bulk-rate summary').click(); document.querySelector('#bulk-rate').value='7'; document.querySelector('#apply-rate').click()"
    Check (Invoke-Js "Array.from(document.querySelectorAll('#serial-groups .rate')).map(x=>x.value).join(',') === '7,7' && !document.querySelector('.serial-bulk-rate').open && document.activeElement.matches('.serial-bulk-rate summary')") 'bulk discount applies to all groups and returns focus to its control'
    $null = Invoke-Js "const firstGroup=document.querySelector('#serial-groups tbody');firstGroup.querySelector('[data-add-range]').click();const oldProduct=firstGroup.querySelector('.product');firstGroup.querySelector('.remove').click()"
    Check (Invoke-Js "firstGroup.firstElementChild.querySelector('.product') === oldProduct && firstGroup.querySelector('.rate').value === '7'") 'removing the first range preserves the searchable card control and discount'
    $null = Invoke-Js "for(let i=0;i<25;i++) document.querySelector('#add-group').click()"
    $null = Invoke-Js "new Promise(resolve=>requestAnimationFrame(()=>{window.scrollTo(0,scrollY+document.querySelector('#serial-groups').getBoundingClientRect().top+140);requestAnimationFrame(resolve)}))"
    Check (Invoke-Js "Math.abs(document.querySelector('#serial-groups thead th').getBoundingClientRect().top - document.querySelector('.topbar').getBoundingClientRect().bottom) <= 1 && Math.abs(document.querySelector('.document-sticky-footer').getBoundingClientRect().bottom - innerHeight) <= 1") 'table headings and document footer stay visible during desktop scrolling'
    Go '/Documents/Edit?kind=Sale&company=1' '#serial-groups .product'
    $null = Invoke-Js "const salePartner=document.getElementById('PartnerId');salePartner.value='1';salePartner.dispatchEvent(new Event('change'));const saleType=document.querySelector('#serial-groups .product');saleType.value='1';saleType.dispatchEvent(new Event('change'));const saleStart=document.querySelector('#serial-groups .start');const saleEnd=document.querySelector('#serial-groups .end');saleStart.value='0007';saleEnd.value='0015';saleEnd.dispatchEvent(new Event('input',{bubbles:true}))"
    Wait-For "document.getElementById('stock-invalid').textContent === '6'"
    Check (Invoke-Js "document.getElementById('stock-valid').textContent === '3' && document.querySelector('.stock-feedback').textContent.includes('0008') && document.getElementById('confirm-document').disabled") 'stock validates the interior of a manually entered range and blocks confirmation'
    $null = Invoke-Js "document.querySelector('button[name=confirm][value=false]').click()"
    Wait-For "location.pathname.includes('/Detail') && !!document.querySelector('main table')"
    Check (Invoke-Js "document.querySelector('main').textContent.includes('Nháp')") 'stock errors can be saved as a draft'
    $null = Invoke-Js "Array.from(document.querySelectorAll('main a')).find(x=>x.textContent.includes('Sửa phiếu nháp')).click()"
    Wait-For "document.querySelector('#serial-groups .end').value === '0015'"
    Check (Invoke-Js "document.querySelector('#serial-groups .start').value === '0007'") 'reopening the draft preserves the entered invalid interval'

    Go '/Documents/Edit?kind=Sale&company=1' '#serial-groups .product'
    $null = Invoke-Js "const browseType=document.querySelector('#serial-groups .product');browseType.value='1';browseType.dispatchEvent(new Event('change'));document.querySelector('[data-browse-group]').click()"
    Wait-For "!!document.querySelector('#sale-stock-results input[type=checkbox]') && !document.getElementById('apply-sale-stock').disabled"
    $null = Invoke-Js "const stockInputs=document.querySelector('#sale-stock-results tr').querySelectorAll('input');stockInputs[1].value='0005';stockInputs[2].value='2';stockInputs[2].dispatchEvent(new Event('input',{bubbles:true}));document.getElementById('apply-sale-stock').click()"
    Wait-For "document.getElementById('stock-valid').textContent === '2'"
    Check (Invoke-Js "document.querySelector('#serial-groups .end').value === '0006'") 'stock picker supports selecting part of a range'
    $null = Invoke-Js "document.querySelector('[data-fifo-group]').click();document.getElementById('fifo-qty').value='2';document.getElementById('apply-fifo').click()"
    Wait-For "document.getElementById('stock-valid').textContent === '4'"
    Check (Invoke-Js "Array.from(document.querySelectorAll('#serial-groups .start')).map(x=>x.value).join(',') === '0005,0004,0007'") 'FIFO skips the range already selected on the same form'
    Go '/Reports/Sales?group=day' 'main table'
    Check (Invoke-Js "document.querySelector('main table').textContent.includes('1.300.000')") 'sales report executes grouped totals'
    $null = Invoke-Js "window.salesReportAlive = true; const groupSelect = document.querySelector('#report-filter select[name=group]'); groupSelect.value='carrier'; groupSelect.dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "document.querySelector('[data-report-result]').dataset.group === 'carrier'"
    Check (Invoke-Js "window.salesReportAlive && document.querySelector('main table tbody').textContent.includes('Viettel') && new URL(location.href).searchParams.get('group') === 'carrier'") 'sales report changes grouping without reloading'
    Go '/Documents/Export/3?format=print&handover=true' '.signatures'
    Check (Invoke-Js "!document.querySelector('table').textContent.includes('CK (%)') && document.querySelector('table').textContent.includes('0008')") 'A4 handover excludes finance'
    Check (Invoke-Js "document.querySelector('.handover-heading p').textContent.includes(' tháng ') && document.querySelector('th[colspan=\x222\x22]').textContent === 'Sêri' && document.querySelector('.handover-total').textContent.includes('Tổng cộng')") 'handover follows sample header, grouped serial columns and total'
    Check (Invoke-Js "(async()=> (await fetch('/Documents/Export/3?format=pdf&handover=true')).headers.get('content-type') === 'application/pdf')()") 'PDF download endpoint'
    Check (Invoke-Js "(async()=> (await fetch('/Documents/Export/3?format=xlsx&handover=true')).headers.get('content-type').includes('spreadsheetml'))()") 'Excel download endpoint'
    Check (Invoke-Js "Array.from(document.querySelectorAll('.handover-parties dd')).at(-1).textContent.trim() === 'Hà Nội'") 'handover uses company delivery address'
    Go '/Documents/Detail/3' 'form[action*=ChangeDiscountReconciliation]'
    $null = Invoke-Js "window.confirm=()=>true;document.querySelector('form[action*=ChangeDiscountReconciliation] button').click()"
    Wait-For "!!document.querySelector('form[action*=ChangeDiscountReconciliation] [name=wasSeparate][value=true]')"
    Go '/Reports/Discounts?company=1&partner=1' 'main table'
    Check (Invoke-Js "document.querySelector('h1').textContent === 'Báo cáo chiết khấu' && document.querySelector('main table tbody tr').lastElementChild.textContent.trim() === '12.000'") 'discount report shows the amount to reconcile by customer and company'
    $null = Invoke-Js "window.discountReportAlive = true; const companySelect = document.querySelector('#report-filter select[name=company]'); companySelect.value='2'; companySelect.dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "document.querySelector('[data-report-result]').dataset.company === '2'"
    Check (Invoke-Js "window.discountReportAlive && document.querySelector('main table tbody tr').textContent.includes('2.000') && document.getElementById('global-company').value === '2'") 'discount report filters the selected company without reloading'
    $null = Invoke-Js "history.back()"
    Wait-For "document.querySelector('[data-report-result]').dataset.company === '1'"
    Check (Invoke-Js "window.discountReportAlive && document.querySelector('main table tbody tr').lastElementChild.textContent.trim() === '12.000'") 'browser Back restores report data without reloading'
    Go '/Inventory/Serial?start=0001' '.table-wrap'
    Check (Invoke-Js "document.querySelectorAll('main table').length === 2") 'serial status and movement history'
    Go '/Catalog/Discounts?company=1' '[data-discounts]'
    $null = Invoke-Js "window.catalogAjaxProbe = true"
    $null = Invoke-Js "const input=document.querySelector('.rate');input.value='7';input.form.requestSubmit()"
    Wait-For "document.querySelector('.rate').dataset.original === '7'"
    Check (Invoke-Js "location.pathname === '/Catalog/Discounts'") 'inline discount update'
    $null = Invoke-Js "const partnerFilter=document.querySelector('[data-discount-scope] [name=partner]');partnerFilter.value='1';partnerFilter.dispatchEvent(new Event('change',{bubbles:true}));"
    Wait-For "new URL(location.href).searchParams.get('partner') === '1' && document.querySelector('[data-discounts]').elements.partner.value === '1'"
    Check (Invoke-Js "window.catalogAjaxProbe && document.querySelector('.rate').value === '6'") 'supplier scope loads its own saved receipt rate via AJAX'
    $null = Invoke-Js "const supplierRate=document.querySelector('.rate');supplierRate.value='6.5';supplierRate.form.requestSubmit()"
    Wait-For "document.querySelector('.rate').dataset.original === '6.5'"
    $null = Invoke-Js "const companyFilter=document.querySelector('[data-discount-scope] [name=company]');companyFilter.value='2';companyFilter.dispatchEvent(new Event('change',{bubbles:true}));"
    Wait-For "new URL(location.href).searchParams.get('company') === '2' && document.querySelector('[data-discounts]').elements.partner.value === '1'"
    Check (Invoke-Js "document.querySelector('.rate').value === ''") 'same supplier in another company has independent rates'
    Go '/Catalog/Discounts?company=1' '[data-discounts]'
    Check (Invoke-Js "document.querySelector('.rate').value === '7'") 'supplier edit did not overwrite the company default'
    Go '/Catalog/Partners' 'input[type=search]'
    $null = Invoke-Js "window.searchAjaxProbe=true;const search=document.querySelector('main input[type=search]');search.value='zz-chua-co';search.dispatchEvent(new Event('input',{bubbles:true}))"
    Wait-For "new URL(location.href).searchParams.get('search') === 'zz-chua-co' && !!document.querySelector('main td.empty')"
    Check (Invoke-Js "window.searchAjaxProbe") 'partner text search uses AJAX without Enter'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=390; height=844; deviceScaleFactor=1; mobile=$true}
    Go '/' '.metrics'
    Check (Invoke-Js 'document.documentElement.scrollWidth <= 390') 'mobile dashboard fits 390px viewport'
    $null = Invoke-Js "document.getElementById('global-company').nextElementSibling.click();const mobileSearch=document.querySelector('.select-popup input');mobileSearch.value='ha noi';mobileSearch.dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelectorAll('.select-popup [role=option]').length === 1 && document.querySelector('.select-popup').getBoundingClientRect().right <= 390") 'mobile company search fits the viewport'
    $null = Invoke-Js "document.querySelector('.select-popup input').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))"
    $null = Invoke-Js "document.getElementById('toggle-menu').click()"
    Check (Invoke-Js "document.body.classList.contains('mobile-menu')") 'mobile sidebar opens'
    $null = Invoke-Js "document.getElementById('toggle-menu').click()"
    Save-Shot 'dashboard-mobile.png'
    Go '/Documents/Edit?kind=Sale&company=1' '#serial-groups .product'
    $null = Invoke-Js "document.querySelector('.serial-bulk-rate summary').click()"
    Check (Invoke-Js "document.documentElement.scrollWidth <= 390 && document.querySelector('.serial-bulk-panel').getBoundingClientRect().right <= 390") 'mobile sale editor and bulk discount fit the viewport'
    Check (Invoke-Js "const mobileTable=document.querySelector('.serial-table-scroll');mobileTable.scrollLeft=mobileTable.scrollWidth;mobileTable.scrollLeft > 0 && document.querySelector('.serial-group-footer [data-browse-group]') && document.querySelector('.serial-group-footer [data-fifo-group]') && getComputedStyle(document.querySelector('.document-footer-row')).flexWrap === 'nowrap'") 'mobile table scrolls horizontally with stock controls in the group footer and a single-row document bar'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440; height=1000; deviceScaleFactor=1; mobile=$false}
    Go '/Catalog/Products' '[data-open=product-dialog]'
    Check (Invoke-Js "document.querySelector('.brand small').textContent === 'Quản lý kho thẻ' && getComputedStyle(document.querySelector('.brand small')).fontSize === '11px'") 'readable Vietnamese brand caption'
    $null = Invoke-Js "document.querySelector('.actions [data-open=product-dialog]').click();document.querySelector('#product-dialog select[name=CarrierId]').nextElementSibling.click();const carrierSearch=document.querySelector('#product-dialog .select-popup input');carrierSearch.value='vinaphone';carrierSearch.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#product-dialog .select-popup [role=option]').click();document.querySelector('[name=Face]').focus()"
    foreach ($digit in '1','0','0','0','0','0') {
        $null = Invoke-Cdp 'Input.insertText' @{text=$digit}
    }
    Check (Invoke-Js "document.querySelector('[name=Face]').value === '100,000'") 'money entry groups 100000 as 100,000 while typing'
    $null = Invoke-Js "document.querySelector('#product-dialog form').requestSubmit()"
    Wait-For "Array.from(document.querySelectorAll('[data-record]')).some(x => JSON.parse(x.dataset.record).CarrierId === 2)"
    Check (Invoke-Js "document.querySelector('main').textContent.includes('VN100')") 'new denominations receive a searchable card code'
    $null = Invoke-Js "Array.from(document.querySelectorAll('[data-record]')).find(x => JSON.parse(x.dataset.record).CarrierId === 2).click()"
    Check (Invoke-Js "document.querySelector('[name=Face]').value === '100,000'") 'grouped denomination saves and reopens correctly'
    $null = Invoke-Js "document.querySelector('#product-dialog').close();Array.from(document.querySelectorAll('[data-open=carrier-dialog][data-record]')).find(x=>JSON.parse(x.dataset.record).Id===2).click();document.querySelector('#carrier-dialog [name=Active]').value='false';document.querySelector('#carrier-dialog form').requestSubmit()"
    Wait-For "!document.querySelector('main').textContent.includes('VN100') && document.querySelector('main').textContent.includes('Đã tắt')"
    Check (Invoke-Js "Array.from(document.querySelector('#product-dialog [name=CarrierId]').options).every(x => x.value !== '2')") 'disabled carrier hides all its denominations and product options'
    $null = Invoke-Js "Array.from(document.querySelectorAll('[data-open=carrier-dialog][data-record]')).find(x=>JSON.parse(x.dataset.record).Id===2).click();document.querySelector('#carrier-dialog [name=Active]').value='true';document.querySelector('#carrier-dialog [name=SortOrder]').value='1';document.querySelector('#carrier-dialog form').requestSubmit()"
    Wait-For "document.querySelector('main').textContent.includes('VN100') && document.querySelector('main tbody tr td').textContent.trim() === 'VinaPhone'"
    Check (Invoke-Js "document.querySelector('main tbody tr td').textContent.trim() === 'VinaPhone'") 'carrier order and reactivation persist'
    $null = Invoke-Js "document.querySelector('form[action*=Logout]').submit()"
    Wait-For "location.pathname.includes('/Account/Login')"
    Login 'acceptance-viewer'
    Check (Invoke-Js "(async()=> (await fetch('/Inventory/Index?company=2')).status === 403)()") 'backend rejects unauthorized company'
    Check (Invoke-Js "!document.querySelector('main').textContent.includes('Lợi nhuận gộp')") 'restricted user cannot see profit'
}
finally {
    $socket.Dispose()
    $limit.Dispose()
}
