param([string]$DebugEndpoint = 'http://127.0.0.1:9237')
$ErrorActionPreference = 'Stop'
$driver = [regex]::Split((Get-Content tests/browser.ps1 -Raw -Encoding UTF8), '(?m)^try \{', 2)[0]
. ([scriptblock]::Create($driver)) -DebugEndpoint $DebugEndpoint
$snapshots = (Resolve-Path artifacts/redesign-ui).Path
function Snapshot([string]$Name) {
    $uri = [Uri]::new((Join-Path $snapshots ($Name + '.html')))
    $null = Invoke-Cdp 'Page.navigate' @{url=$uri.AbsoluteUri}
    Wait-For "document.readyState === 'complete' && !!document.querySelector('main.content')"
}
try {
    $null = Invoke-Cdp 'Page.enable'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440;height=1000;deviceScaleFactor=1;mobile=$false}
    Snapshot 'local-products'
    Check (Invoke-Js "document.querySelectorAll('main>.panel>.table-wrap>table').length===1 && !document.querySelector('main>.dashboard-tables')") 'one full-width catalog table replaces parallel paper/carrier tables'
    Check (Invoke-Js "document.querySelectorAll('.catalog-counts>span').length===4 && document.querySelectorAll('nav.tabs a').length===4") 'four counts and four category tabs'
    Check (Invoke-Js "document.querySelectorAll('main>.panel table thead th').length===8") 'eight product columns including prepaid/postpaid'
    Check (Invoke-Js "Array.from(document.querySelectorAll('main>.panel tbody tr')).some(r=>r.innerText.includes('Trả trước')) && Array.from(document.querySelectorAll('main>.panel tbody tr')).some(r=>r.innerText.includes('Trả sau'))") 'Topup payment types are visible in catalog rows'
    Check (Invoke-Js 'document.documentElement.scrollWidth<=innerWidth+1') 'catalog fits desktop width'
    Save-Shot 'redesign-ui/products-unified-desktop.png'
    $null = Invoke-Js "document.querySelector('.pagehead [data-open=carrier-dialog]').click()"
    Check (Invoke-Js "document.querySelector('#carrier-dialog').open && document.querySelectorAll('#carrier-dialog tbody tr').length>0") 'carrier manager uses the actual shared carrier list'
    $null = Invoke-Js "document.querySelector('#carrier-dialog [data-record]').click()"
    Check (Invoke-Js "Number(document.querySelector('#carrier-dialog [name=Id]').value)>0 && document.querySelector('#carrier-dialog [name=Name]').value.length>0") 'carrier edit populates the existing record'
    Save-Shot 'redesign-ui/products-carriers.png'
    $null = Invoke-Js "document.querySelector('#carrier-dialog').close();document.querySelector('.pagehead [data-open=product-dialog]').click()"
    Check (Invoke-Js "document.querySelector('#product-dialog').open && !document.querySelector('[name=Face]').disabled && !document.querySelector('[name=LowStock]').disabled") 'paper product keeps face and low-stock fields'
    $null = Invoke-Js "document.querySelector('[name=Type][value=topup]').click()"
    Check (Invoke-Js "document.querySelector('[name=Face]').disabled && document.querySelector('[name=LowStock]').disabled && !document.querySelector('[name=TopupKind]').disabled") 'Topup hides face, stock quantity and serial controls'
    Save-Shot 'redesign-ui/products-topup-dialog.png'
    $null = Invoke-Js "document.querySelector('[name=Type][value=pincode]').click()"
    Check (Invoke-Js "!document.querySelector('[name=Face]').disabled && !document.querySelector('[name=TrackStock]').disabled") 'Pincode exposes face and tracking choice'
    $null = Invoke-Js "document.querySelector('[name=TrackStock]').value='false';document.querySelector('[name=TrackStock]').dispatchEvent(new Event('change',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('[data-product-note]').textContent.length>40") 'sales-only Pincode explains explicit actual-cost handling'
    Save-Shot 'redesign-ui/products-pincode-dialog.png'
    $null = Invoke-Js "document.querySelector('#product-dialog').close();document.querySelector('main>.panel tbody [data-record]').click()"
    Check (Invoke-Js "document.querySelector('[name=Key]').value.startsWith('p:') && document.querySelector('[name=Code]').value.length>0") 'editing preserves the original product identity'
    $null = Invoke-Js "document.querySelector('#product-dialog').close();document.querySelector('.pagehead [data-open=product-dialog]').click()"
    Check (Invoke-Js "document.querySelector('[name=Key]').value==='' && !document.querySelector('[name=Type][value=topup]').disabled") 'new dialog resets type controls after editing'
    $null = Invoke-Js "document.querySelector('#product-dialog').close()"
    Snapshot 'local-partners'
    Check (Invoke-Js "document.querySelectorAll('nav.tabs a').length===3 && !document.querySelector('main').innerText.includes('Đại lý')") 'partner tabs show all, suppliers and customers without dealer labels'
    $null = Invoke-Js "document.querySelector('[data-open=partner-dialog]').click()"
    Check (Invoke-Js "document.querySelectorAll('#partner-dialog [name=Kind] option').length===3 && document.querySelectorAll('#partner-dialog [name=CardScope] option').length===3") 'partner role and card scope are independent three-way choices'
    Save-Shot 'redesign-ui/partners-role-scope.png'
    Check (Invoke-Js "!document.querySelector('#partner-electronic-dialog') && document.querySelectorAll('#partner-dialog [name=ElectronicCompanies]').length===2") 'company selection is inline checkboxes without a second dialog'
    Check (Invoke-Js "!document.querySelector('.company-picker').open && document.querySelector('.company-picker summary').getBoundingClientRect().height>=35") 'company choices initially appear as one closed select field'
    $null = Invoke-Js "document.querySelector('#partner-dialog').close();Array.from(document.querySelectorAll('main>.panel [data-open=partner-dialog]')).find(b=>(JSON.parse(b.dataset.record).CardScope & 2)!==0).click()"
    Check (Invoke-Js "Array.from(document.querySelectorAll('#partner-dialog [name=ElectronicCompanies]')).filter(c=>c.checked).length===JSON.parse(Array.from(document.querySelectorAll('main>.panel [data-open=partner-dialog]')).find(b=>(JSON.parse(b.dataset.record).CardScope & 2)!==0).dataset.record).ElectronicCompanies.length") 'editing restores the selected companies'
    $null = Invoke-Js "document.querySelectorAll('#partner-dialog [name=ElectronicCompanies]').forEach(c=>c.checked=true)"
    Check (Invoke-Js "new FormData(document.querySelector('#partner-dialog form')).getAll('ElectronicCompanies').length===2") 'one save includes multiple independently selected companies'
    $null = Invoke-Js "document.querySelector('#partner-dialog [name=CardScope]').value='1';document.querySelector('#partner-dialog [name=CardScope]').dispatchEvent(new Event('change',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('[data-partner-companies]').hidden && !new FormData(document.querySelector('#partner-dialog form')).has('ConfigureElectronicCompanies')") 'paper-only partner hides electronic company options without submitting changes'
    $null = Invoke-Js "document.querySelector('#partner-dialog [name=CardScope]').value='3';document.querySelector('#partner-dialog [name=CardScope]').dispatchEvent(new Event('change',{bubbles:true}))"
    $null = Invoke-Js "document.querySelector('.company-picker summary').click()"
    Check (Invoke-Js "document.querySelector('.company-picker').open && document.querySelector('.company-picker-menu').getBoundingClientRect().height>0 && document.querySelector('[data-company-summary]').textContent.includes('2')") 'opening company field reveals checkboxes and displays selected count'
    $null = Invoke-Js "document.querySelector('[data-company-search]').value='nhat tan';document.querySelector('[data-company-search]').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelectorAll('.company-picker-options label:not([hidden])').length===1") 'company search matches names without accents'
    $null = Invoke-Js "document.querySelector('[data-company-search]').value='';document.querySelector('[data-company-search]').dispatchEvent(new Event('input',{bubbles:true}))"
    Save-Shot 'redesign-ui/partners-company-accounts.png'
    $null = Invoke-Js "document.querySelector('[data-company-search]').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))"
    Check (Invoke-Js "!document.querySelector('.company-picker').open && document.querySelector('#partner-dialog').open") 'Escape closes company choices while retaining the partner dialog'
    Snapshot 'local-funds'
    Check (Invoke-Js "document.querySelectorAll('[data-ajax-tabs] a').length===2 && document.querySelectorAll('[data-funds-filter] input[type=date]').length===2 && !document.querySelector('[data-funds-filter] select[name=outgoing]') && !document.querySelector('[data-funds-filter] input[type=month]')") 'wallet tabs replace document type and month filters with start/end dates'
    Save-Shot 'redesign-ui/funds-supplier-tab.png'
    $null = Invoke-Js "document.querySelector('[data-open=electronic-fund]').click();const amount=document.querySelector('#electronic-fund [name=Amount]');amount.value='99449103';amount.dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('#electronic-fund [name=Amount]').value==='99,449,103' && new FormData(document.querySelector('#electronic-fund form')).get('Amount')==='99449103'") 'fund amount displays thousands separators and submits the exact value'
    $null = Invoke-Js "document.querySelector('#electronic-fund [name=Amount]').value='882,400 ₫';document.querySelector('#electronic-fund [name=Amount]').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('#electronic-fund [name=Amount]').value==='882,400' && new FormData(document.querySelector('#electronic-fund form')).get('Amount')==='882400'") 'pasting a formatted currency value removes the currency symbol and preserves the amount'
    $null = Invoke-Js "document.querySelector('#electronic-fund [name=Kind]').value='4';document.querySelector('#electronic-fund [name=Kind]').dispatchEvent(new Event('change',{bubbles:true}));document.querySelector('#electronic-fund [name=Amount]').value='-1234.50';document.querySelector('#electronic-fund [name=Amount]').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('#electronic-fund [name=Amount]').value==='-1,234.50' && new FormData(document.querySelector('#electronic-fund form')).get('Amount')==='-1234.50'") 'fund formatting preserves negative adjustments and decimal cents'
    Check (Invoke-Js "document.querySelector('.fund-actions button').getBoundingClientRect().left>document.querySelector('#electronic-fund').getBoundingClientRect().left+document.querySelector('#electronic-fund').getBoundingClientRect().width/2 && document.querySelector('.fund-actions').getBoundingClientRect().top>document.querySelector('#electronic-fund [name=Note]').getBoundingClientRect().bottom") 'fund action is on a separate row aligned to the right'
    Save-Shot 'redesign-ui/fund-amount-and-action.png'
    Check (Invoke-Js "document.querySelector('[data-funds-filter][data-ajax-list]') && !document.querySelector('[data-funds-filter] button[type=submit]') && !document.querySelector('[data-funds-filter]>button')") 'fund filters use AJAX without a filter button'
    $customerHtml = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes((Get-Content (Join-Path $snapshots 'local-funds-customer.html') -Raw -Encoding UTF8)))
    $null = Invoke-Js "document.querySelector('#electronic-fund').close();window.ajaxHtml=new TextDecoder().decode(Uint8Array.from(atob('$customerHtml'),c=>c.charCodeAt(0)));window.ajaxCalls=[];history.pushState=()=>{};history.replaceState=()=>{};window.fetch=async url=>{window.ajaxCalls.push(String(url));return {ok:true,status:200,redirected:false,url:String(url),text:async()=>window.ajaxHtml}};Object.assign(document.querySelector('[data-ajax-tabs] a:last-child'),{href:location.href+'?outgoing=true'}).click()"
    Wait-For "window.ajaxCalls.length===1 && !document.querySelector('main').hasAttribute('aria-busy')"
    Check (Invoke-Js "window.ajaxCalls[0].includes('outgoing=true') && document.querySelector('[data-funds-filter] [name=outgoing]').value==='true' && document.querySelector('#electronic-fund-form').dataset.walletReady==='true' && document.querySelector('.ajax-list-status').hidden") 'changing fund type updates results and reinitializes the fund form without navigation'
    Check (Invoke-Js "document.querySelector('#global-company').value===document.querySelector('[data-funds-filter] [name=company]').value") 'AJAX preserves the company selected by the server instead of changing the header implicitly'
    Check (Invoke-Js "Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='2') && Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='3') && !Array.from(document.querySelectorAll('main h2')).some(h=>h.textContent==='Số dư của tôi tại nhà cung cấp')") 'customer tab has its own balances and deposit/refund actions'
    Save-Shot 'redesign-ui/funds-customer-tab.png'
    $null = Invoke-Js "Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='2').click()"
    Check (Invoke-Js "document.querySelector('#electronic-fund').open && document.querySelector('#electronic-fund [name=Outgoing]').value==='true' && Number(document.querySelector('#electronic-fund [name=PartnerId]').value)>0") 'customer receive action preselects its company, customer and wallet direction'
    $null = Invoke-Js "document.querySelector('#electronic-fund').close();Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='3').click()"
    Check (Invoke-Js "document.querySelector('#electronic-fund [name=Outgoing]').value==='true' && document.querySelector('#electronic-fund [name=Kind]').value==='3'") 'customer refund action cannot default to a supplier wallet'
    $null = Invoke-Js "document.querySelector('#electronic-fund').close()"
    $null = Invoke-Js "document.querySelector('[data-funds-filter] [name=from]').value='2026-11-01';document.querySelector('[data-funds-filter] [name=from]').dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "window.ajaxCalls.length===2 && !document.querySelector('main').hasAttribute('aria-busy')"
    Check (Invoke-Js "window.ajaxCalls[1].includes('from=2026-11-01')") 'changing start date automatically requests updated results'
    $null = Invoke-Js "document.querySelector('[data-funds-filter] [name=partner]').selectedIndex=1;document.querySelector('[data-funds-filter] [name=partner]').dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "window.ajaxCalls.length===3 && !document.querySelector('main').hasAttribute('aria-busy')"
    Check (Invoke-Js "!window.ajaxCalls[2].endsWith('partner=') && document.querySelector('.ajax-list-status').hidden") 'changing partner automatically requests filtered results'
    $null = Invoke-Js "document.querySelector('[data-funds-filter] [name=to]').value='2026-12-15';document.querySelector('[data-funds-filter] [name=to]').dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "window.ajaxCalls.length===4 && !document.querySelector('main').hasAttribute('aria-busy')"
    Check (Invoke-Js "window.ajaxCalls[3].includes('to=2026-12-15') && document.querySelector('.ajax-list-status').hidden") 'changing end date automatically requests updated results'
    $null = Invoke-Js "document.querySelector('[data-open=electronic-fund]').click();document.querySelector('#electronic-fund [name=Amount]').value='882,400 ₫';document.querySelector('#electronic-fund [name=Amount]').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('#electronic-fund [name=Amount]').value==='882,400' && document.querySelector('#electronic-fund [name=ReturnCompany]').value===document.querySelector('[data-funds-filter] [name=company]').value") 'currency cleanup and return company still work after repeated AJAX updates'
    Check (Invoke-Js "Array.from(document.querySelectorAll('[data-funds-filter] [name=partner] option')).some(o=>o.textContent.endsWith(' - NT')) && Array.from(document.querySelectorAll('[data-funds-filter] [name=partner] option')).some(o=>o.textContent.endsWith(' - HLP'))") 'shared customers have distinguishable company suffixes'
    Check (Invoke-Js "Array.from(document.querySelectorAll('form[data-wallet-confirm]')).every(form=>new FormData(form).get('outgoing')==='true')") 'customer cancellation submits the literal true value from real rendered forms'
    $null = Invoke-Js "window.writeCalls=[];window.expectedHeader=document.querySelector('#global-company').value;history.pushState=()=>{};history.replaceState=()=>{};window.fetch=async (url,options={})=>{if(options.method==='POST'){window.writeCalls.push({url:String(url),company:options.body.get('Company')||options.body.get('company'),amount:options.body.get('Amount'),xhr:options.headers['X-Requested-With']});return {ok:!window.failWrites,status:window.failWrites?400:200,headers:new Headers({'content-type':'application/json'}),json:async()=>window.failWrites?{message:'Không đủ số dư kiểm thử.'}:{saved:true,message:'Đã lưu kiểm thử.'}};}return {ok:true,status:200,redirected:false,url:String(url),text:async()=>window.ajaxHtml}};Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='2').click();document.querySelector('#electronic-fund [name=Amount]').value='882,400 ₫';document.querySelector('#electronic-fund [name=Amount]').dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#electronic-fund-form').requestSubmit();document.querySelector('#electronic-fund-form').dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}))"
    Wait-For "window.writeCalls.length===1 && !document.querySelector('main').hasAttribute('aria-busy') && !document.querySelector('#electronic-fund').open"
    Check (Invoke-Js "window.writeCalls[0].xhr==='XMLHttpRequest' && window.writeCalls[0].amount==='882400' && document.querySelector('#global-company').value===window.expectedHeader && document.querySelector('[data-funds-filter] [name=outgoing]').value==='true'") 'fund save posts once through AJAX, refreshes results and preserves company/tab'
    $null = Invoke-Js "window.confirm=()=>false;const cancel=document.querySelector('form[data-wallet-confirm]');cancel.closest('details').open=true;cancel.elements.reason.value='Kiểm tra';cancel.requestSubmit()"
    Check (Invoke-Js "window.writeCalls.length===1") 'declining cancellation confirmation sends no write request'
    $null = Invoke-Js "window.confirm=()=>true;document.querySelector('form[data-wallet-confirm]').requestSubmit()"
    Wait-For "window.writeCalls.length===2 && !document.querySelector('main').hasAttribute('aria-busy') && !document.querySelector('form[data-wallet-confirm]').dataset.completed"
    Check (Invoke-Js "window.writeCalls[1].xhr==='XMLHttpRequest' && document.querySelector('#global-company').value===window.expectedHeader && document.querySelector('[data-funds-filter] [name=outgoing]').value==='true'") 'voucher cancellation uses AJAX without changing company or tab'
    $null = Invoke-Js "window.failWrites=true;Array.from(document.querySelectorAll('[data-wallet-outgoing=true]')).find(b=>b.dataset.walletKind==='2').click();document.querySelector('#electronic-fund [name=Amount]').value='1';document.querySelector('#electronic-fund [name=Amount]').dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#electronic-fund-form').requestSubmit()"
    Wait-For "document.querySelector('#electronic-fund [data-wallet-error]').textContent.length>0"
    Check (Invoke-Js "document.querySelector('#electronic-fund').open && !document.querySelector('.fund-actions button').disabled && document.querySelector('#global-company').value===window.expectedHeader") 'write errors stay inline, keep the dialog open and never switch company'
    Snapshot 'local-electronic-prices'
    Check (Invoke-Js "document.querySelectorAll('[data-price-tabs] a').length===2 && document.querySelector('[data-price-grid] table') && !document.querySelector('#electronic-price')") 'electronic prices use two tabs and a paper-style horizontal grid'
    $null = Invoke-Js "document.querySelectorAll('[data-price-product] .mark')[0].checked=true;document.querySelector('[data-price-bulk]').value='2.3';document.querySelector('[data-price-bulk]').dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('[data-price-fill]').click()"
    Check (Invoke-Js "document.querySelector('[data-price-bulk]').value==='2,3' && document.querySelector('[data-price-product] .rate').value==='2,3' && document.querySelectorAll('[data-price-product] .rate')[1].value===''") 'electronic bulk rate normalizes decimal commas and fills only checked rows'
    Check (Invoke-Js "document.querySelector('[name=effectiveFrom]') && document.querySelector('[name=effectiveTo]') && document.querySelector('[data-price-grid] button.primary').getBoundingClientRect().left>document.querySelector('[data-price-fill]').getBoundingClientRect().right") 'price grid keeps effective dates and a right-aligned save button'
    Save-Shot 'redesign-ui/prices-grid-import.png'
    Snapshot 'local-statistics-topup-in'
    Check (Invoke-Js "document.querySelectorAll('[data-statistics-tabs]')[0].querySelectorAll('a').length===3 && document.querySelectorAll('[data-statistics-tabs]')[1].querySelectorAll('a').length===2 && !document.querySelector('[data-statistics-filter] button[type=submit]')") 'statistics has exactly three product tabs, nested import/export tabs and automatic filters'
    Check (Invoke-Js "document.querySelector('main.content').textContent.includes('Nhập theo nhà cung cấp') && document.querySelector('main.content').textContent.includes('VinaPhone') && document.querySelector('tfoot').textContent.includes('838.480.000')") 'statistics uses corrected VinaPhone purchases from both real companies and a matching total'
    Save-Shot 'redesign-ui/statistics-topup-import.png'
    $null = Invoke-Js "document.querySelector('main.content details').open=true"
    Check (Invoke-Js "document.querySelector('main.content details table thead').textContent.includes('Tổng kỳ') && document.documentElement.scrollWidth<=innerWidth+1") 'daily statistics matrix scrolls inside the table without widening the page'
    Save-Shot 'redesign-ui/statistics-daily-matrix.png'
    Snapshot 'local-statistics-topup-out'
    Check (Invoke-Js "document.querySelector('main.content').textContent.includes('Xuất theo khách hàng') && document.querySelector('tfoot').textContent.includes('816.612.284')") 'customer export statistics show actual sale revenue rather than purchase spending'
    Save-Shot 'redesign-ui/statistics-topup-export.png'
    Snapshot 'local-funds-customer'
    Check (Invoke-Js "document.querySelector('tfoot').textContent.includes('Tổng cộng') && document.querySelector('main.content').textContent.includes('Tiền bán hàng') && Array.from(document.querySelectorAll('tbody tr')).some(r=>r.textContent.includes('Tiền bán hàng')&&r.textContent.includes('-195.756.356'))") 'customer wallet includes total row and negative sale spending linked to its source voucher'
    Save-Shot 'redesign-ui/wallet-customer-total-and-spending.png'
    Snapshot 'local-direct-posted-edit'
    Check (Invoke-Js "document.querySelector('[name=PostedEdit]').value.toLowerCase()==='true' && !document.querySelector('#electronic-direct-form button[value=false]') && document.querySelector('[data-direct-post]').textContent==='Lưu thay đổi'") 'posted direct pair opens for editing with one update action and no draft downgrade'
    Save-Shot 'redesign-ui/direct-posted-edit.png'
    Snapshot 'local-paper-posted-edit'
    Check (Invoke-Js "document.querySelector('[name=PostedEdit]').value.toLowerCase()==='true' && !document.querySelector('#document-form button[value=false]') && document.querySelector('#confirm-document').textContent==='Lưu thay đổi'") 'posted paper editor exposes update and preserves posted status'
    Snapshot 'local-electronic-editor'
    Check (Invoke-Js "document.querySelector('[data-add-electronic]').getBoundingClientRect().top>=document.querySelector('#electronic-lines').closest('.table-wrap').getBoundingClientRect().bottom && !document.querySelector('#electronic-lines').closest('section').querySelector('.panel-head:first-child [data-add-electronic]')") 'add electronic line button is below the product table'
    Check (Invoke-Js "Array.from(document.querySelector('.product').options).some(o=>o.textContent.includes(' - Trả trước')) && Array.from(document.querySelector('.product').options).some(o=>o.textContent.includes(' - Trả sau'))") 'Topup choices clearly distinguish prepaid and postpaid services'
    $null = Invoke-Js "const line=document.querySelector('#electronic-lines tr');line.querySelector('.product').value=Array.from(line.querySelector('.product').options).find(o=>o.value&&!o.disabled&&o.dataset.pincode==='false').value;line.querySelector('.product').dispatchEvent(new Event('change',{bubbles:true}));line.querySelector('.nominal').value='1000000';line.querySelector('.nominal').dispatchEvent(new Event('input',{bubbles:true}));line.querySelector('.rate').value='2.3';line.querySelector('.rate').dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('[data-add-electronic]').click()"
    Check (Invoke-Js "document.querySelector('#electronic-lines .rate').value==='2,3' && document.querySelector('#electronic-lines .line-amount').textContent.replace(/[^0-9]/g,'')==='977000' && JSON.parse(document.querySelector('[name=Rows]').value)[0].rate===2.3") 'electronic row uses comma rate display while calculating and serializing the correct amount'
    $null = Invoke-Js "window.confirmCalls=0;window.confirm=()=>{window.confirmCalls++;return true};document.querySelector('#electronic-document-form button[value=false]').click()"
    Check (Invoke-Js "window.confirmCalls===0 && document.querySelector('#electronic-document-form button[value=false]').formNoValidate && JSON.parse(document.querySelector('[name=Rows]').value).every(r=>Number.isFinite(r.quantity)&&Number.isFinite(r.nominal))") 'incomplete draft submit has no company-ID confirmation and keeps blank numeric fields serializable'
    Save-Shot 'redesign-ui/electronic-editor-footer.png'
    Snapshot 'local-commission'
    $null = Invoke-Js "document.querySelector('[data-open=commission-policy]').click();document.querySelector('.commission-products-picker summary').click();document.querySelectorAll('.commission-products-picker input[type=checkbox]')[1].click();document.querySelectorAll('.commission-products-picker input[type=checkbox]')[2].click();document.querySelector('#commission-policy-form [name=Rate]').value='2.3';document.querySelector('#commission-policy-form [name=Rate]').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "new FormData(document.querySelector('#commission-policy-form')).getAll('ProductIds').length===2 && document.querySelector('.commission-products-picker summary').textContent.includes('2')") 'commission product picker submits multiple checked products as one policy'
    Check (Invoke-Js "document.querySelector('#commission-policy-form [name=Rate]').value==='2,3' && new FormData(document.querySelector('#commission-policy-form')).get('Rate')==='2.3'") 'commission rate accepts a point and uses comma display without changing its value'
    Check (Invoke-Js "document.querySelector('#commission-policy-form .fund-actions button').getBoundingClientRect().left>document.querySelector('#commission-policy').getBoundingClientRect().left+document.querySelector('#commission-policy').getBoundingClientRect().width/2 && document.querySelector('#commission-policy-form .fund-actions').getBoundingClientRect().top>document.querySelector('#commission-policy-form .grid-form').getBoundingClientRect().bottom") 'commission save button is separated and right aligned'
    Save-Shot 'redesign-ui/commission-multiple-products.png'
    $null = Invoke-Js "document.querySelector('.commission-products-picker input[type=checkbox]').click()"
    Check (Invoke-Js "new FormData(document.querySelector('#commission-policy-form')).getAll('ProductIds').length===0") 'all-products scope clears individual selections consistently'
    Snapshot 'local-electronic-direct'
    Check (Invoke-Js "document.querySelector('#electronic-direct-form') && document.querySelectorAll('.direct-parties>.panel').length===2 && document.querySelectorAll('#direct-lines tr').length===1") 'direct page reuses standard panels and starts with one shared product row'
    Check (Invoke-Js "!document.querySelector('#electronic-direct-form').textContent.includes('@if') && document.querySelectorAll('#electronic-direct-form input[name=CompanyId]').length===0 && new FormData(document.querySelector('#electronic-direct-form')).getAll('CompanyId').length===1") 'new direct form submits exactly its selected company without a stale hidden company field'
    $null = Invoke-Js "window.directRequests=[];window.fetch=async(url,options={})=>{if(options.method==='POST'){window.directRequests.push({url:String(url),rows:options.body.get('Rows'),confirm:options.body.get('confirm')});if(options.body.get('confirm')!==null)return {ok:false,status:400,headers:new Headers({'content-type':'application/json'}),json:async()=>({message:'Kiểm tra dữ liệu thử nghiệm.'})};return {ok:true,headers:new Headers({'content-type':'application/json'}),json:async()=>({nominal:1000000,purchase:945000,sale:952000,profit:7000,commission:1904,net:5096,supplierAfter:9000000,customerAfter:9000000})}}const query=new URL(String(url),location.href).searchParams;return {ok:true,json:async()=>({rate:query.get('outgoing')==='true'?4.8:5.5})}};const direct=document.querySelector('#electronic-direct-form');direct.elements.SupplierId.value=Array.from(direct.elements.SupplierId.options).find(o=>o.value&&!o.disabled).value;direct.elements.CustomerId.value=Array.from(direct.elements.CustomerId.options).find(o=>o.value&&!o.disabled).value;direct.elements.SupplierId.dispatchEvent(new Event('change',{bubbles:true}));direct.elements.CustomerId.dispatchEvent(new Event('change',{bubbles:true}));const product=document.querySelector('#direct-lines .product');product.value=Array.from(product.options).find(o=>o.value&&!o.disabled&&o.dataset.pincode==='true'&&o.dataset.face==='100000').value;product.dispatchEvent(new Event('change',{bubbles:true}));document.querySelector('#direct-lines .qty').value='10';document.querySelector('#direct-lines .qty').dispatchEvent(new Event('input',{bubbles:true}))"
    Wait-For "document.querySelector('[data-direct-total=commission]').textContent!=='—'"
    Check (Invoke-Js "document.querySelector('#direct-lines .nominal').readOnly && !document.querySelector('#direct-lines .sell-rate').readOnly && !document.querySelector('#direct-lines .buy-rate').readOnly && document.querySelector('#direct-lines .sell-rate').value==='4,8' && !document.querySelector('[name=DefaultBuyRate]')") 'direct discounts auto-fill and allow authorized row edits without a default supplier rate field'
    Check (Invoke-Js "document.querySelector('[data-direct-total=profit]').textContent.replace(/[^0-9]/g,'')==='7000' && document.querySelector('[data-direct-total=commission]').textContent.replace(/[^0-9]/g,'')==='1904'") 'direct preview shows gross profit and the policy-based commission separately'
    Save-Shot 'redesign-ui/electronic-direct-desktop.png'
    $null = Invoke-Js "document.querySelector('[data-add-direct]').click();const secondDirectProduct=document.querySelectorAll('#direct-lines .product')[1];secondDirectProduct.value=Array.from(secondDirectProduct.options).find(o=>o.value&&!o.disabled&&o.dataset.pincode==='false').value;secondDirectProduct.dispatchEvent(new Event('change',{bubbles:true}))"
    Check (Invoke-Js "document.querySelectorAll('#direct-lines .qty')[1].disabled && !document.querySelectorAll('#direct-lines .nominal')[1].readOnly") 'direct Topup takes nominal total without requiring a quantity'
    $null = Invoke-Js "window.directConfirmCalls=0;window.confirm=()=>{window.directConfirmCalls++;return true};document.querySelector('#electronic-direct-form button[value=false]').click()"
    Wait-For "document.querySelector('[data-direct-status]').textContent.includes('Kiểm tra dữ liệu thử nghiệm.')"
    Check (Invoke-Js "window.directConfirmCalls===0 && window.directRequests.some(r=>r.confirm==='false') && !document.querySelector('#electronic-direct-form').inert && JSON.parse(document.querySelector('[name=Rows]').value)[0].sellRate===null") 'direct draft uses AJAX and leaves automatic sale rates to the server'
    $null = Invoke-Js "document.querySelector('#direct-lines .sell-rate').value='2.3';document.querySelector('#direct-lines .sell-rate').dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('#direct-lines .buy-rate').value='3.4';document.querySelector('#direct-lines .buy-rate').dispatchEvent(new Event('input',{bubbles:true}))"
    Check (Invoke-Js "document.querySelector('#direct-lines .sell-rate').value==='2,3' && JSON.parse(document.querySelector('[name=Rows]').value)[0].sellRate===2.3 && JSON.parse(document.querySelector('[name=Rows]').value)[0].buyRate===3.4") 'both manually edited discount rates use comma display and numeric payloads'
    $null = Invoke-Js "window.fetch=async()=>({ok:false,json:async()=>({message:'Chưa có chiết khấu bán hiệu lực vào ngày giao dịch.'})});document.querySelector('#direct-lines .product').dispatchEvent(new Event('change',{bubbles:true}))"
    Wait-For "document.querySelector('#direct-lines .line-error').textContent==='Thiếu chiết khấu'"
    Check (Invoke-Js "document.querySelector('#direct-lines .line-error').textContent==='Thiếu chiết khấu'") 'missing buy and sale price messages collapse to one short label'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=390;height=844;deviceScaleFactor=1;mobile=$true}
    Snapshot 'local-electronic-direct'
    Check (Invoke-Js 'document.documentElement.scrollWidth<=innerWidth+1') 'direct page fits mobile with horizontal scrolling restricted to its product table'
    Save-Shot 'redesign-ui/electronic-direct-mobile.png'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440;height=1000;deviceScaleFactor=1;mobile=$false}
    Snapshot 'local-paper-sale-editor'
    $null = Invoke-Js "window.fillPlannedGroup=(group,quantity)=>{const type=group.querySelector('.product');type.value=Array.from(type.options).find(o=>o.value && !o.disabled).value;type.dispatchEvent(new Event('change',{bubbles:true}));const rate=group.querySelector('.rate');rate.value='3.4';rate.dispatchEvent(new Event('input',{bubbles:true}));const qty=group.querySelector('.qty');qty.value=quantity;qty.dispatchEvent(new Event('input',{bubbles:true}))};window.fillPlannedGroup(document.querySelector('.serial-group'),'5000');document.querySelector('#add-group').click();window.fillPlannedGroup(document.querySelectorAll('.serial-group')[1],'2000')"
    Check (Invoke-Js "Array.from(document.querySelectorAll('.serial-range .qty')).map(q=>q.value).join('|')==='5,000|2,000' && document.querySelector('#total-qty').textContent.replace(/[^0-9]/g,'')==='7000'") 'planned quantities are grouped with commas and included in totals before serials arrive'
    Check (Invoke-Js "document.querySelectorAll('.range-pending').length===2 && document.querySelector('#total-qty').classList.contains('provisional-total') && document.querySelector('#total-amount').classList.contains('provisional-total') && document.querySelector('#total-amount').textContent!=='—'") 'quantity-only totals and amounts are calculated and marked red as provisional'
    Wait-For "Array.from(document.querySelectorAll('.stock-status')).some(s=>s.textContent==='Chờ sêri')"
    Check (Invoke-Js "document.querySelector('#confirm-document').disabled") 'provisional quantities cannot bypass serial inventory validation'
    $null = Invoke-Js "new Promise(resolve=>requestAnimationFrame(resolve))"
    $null = Invoke-Js "document.querySelectorAll('.serial-range .qty')[0].focus();document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Tab',bubbles:true,cancelable:true}))"
    Check (Invoke-Js "document.activeElement===document.querySelectorAll('.serial-range .qty')[1]") 'Tab moves straight down to the next quantity field'
    $null = Invoke-Js "document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Tab',shiftKey:true,bubbles:true,cancelable:true}))"
    Check (Invoke-Js "document.activeElement===document.querySelectorAll('.serial-range .qty')[0]") 'Shift Tab moves to the previous quantity field'
    Save-Shot 'redesign-ui/paper-planned-quantities.png'
    $null = Invoke-Js "document.querySelector('#PartnerId').selectedIndex=1;document.querySelector('#document-form button[name=confirm][value=false]').click()"
    Check (Invoke-Js "JSON.parse(document.querySelector('#sale-draft').value).map(g=>g.ranges[0].quantity).join('|')==='5000|2000'") 'sale draft payload preserves exact planned quantities without separators'
    $null = Invoke-Js "document.querySelectorAll('.serial-range').forEach((row,i)=>{row.querySelector('.start').value=i?'200000':'100000';row.querySelector('.start').dispatchEvent(new Event('input',{bubbles:true}))})"
    Check (Invoke-Js "document.querySelectorAll('.range-pending').length===0 && !document.querySelector('#total-qty').classList.contains('provisional-total') && document.querySelectorAll('.serial-range .end')[0].value==='104999' && document.querySelectorAll('.serial-range .qty')[0].value==='5,000'") 'adding serials computes exact end values and clears provisional styling without losing quantities'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=390;height=844;deviceScaleFactor=1;mobile=$true}
    Snapshot 'local-products'
    Check (Invoke-Js 'document.documentElement.scrollWidth<=innerWidth+1') 'catalog fits mobile with table-only horizontal scroll'
    Save-Shot 'redesign-ui/products-unified-mobile.png'
    $null = Invoke-Js "document.querySelector('.pagehead [data-open=product-dialog]').click()"
    Check (Invoke-Js "document.querySelector('#product-dialog').getBoundingClientRect().width<=innerWidth") 'shared product dialog fits mobile viewport'
    Save-Shot 'redesign-ui/products-dialog-mobile.png'
    $null = Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{width=1440;height=1000;deviceScaleFactor=1;mobile=$false}
    $null = Invoke-Cdp 'Page.navigate' @{url=([Uri]::new((Join-Path $snapshots 'local-handover.html'))).AbsoluteUri}
    Wait-For "document.readyState === 'complete' && !!document.querySelector('.handover-total')"
    Check (Invoke-Js "Array.from(document.querySelectorAll('.handover-total td')).every(c=>getComputedStyle(c).borderBottomWidth==='1px' && getComputedStyle(c).borderBottomStyle==='solid')") 'handover total retains its entire bottom border on screen'
    $null = Invoke-Cdp 'Emulation.setEmulatedMedia' @{media='print'}
    Check (Invoke-Js "Array.from(document.querySelectorAll('.handover-table tbody tr:last-child td')).every(c=>getComputedStyle(c).borderBottomWidth==='1px' && getComputedStyle(c).borderBottomStyle==='solid')") 'all handover row groups and total keep borders when printing to PDF'
    Save-Shot 'redesign-ui/handover-bottom-border.png'
    $print = Invoke-Cdp 'Page.printToPDF' @{landscape=$true;preferCSSPageSize=$true;printBackground=$true}
    [IO.File]::WriteAllBytes((Join-Path $snapshots 'handover-browser-print.pdf'), [Convert]::FromBase64String($print.data))
    $null = Invoke-Cdp 'Emulation.setEmulatedMedia' @{media=''}
} finally { $socket.Dispose(); $limit.Dispose() }
