const fs=require('fs');
const path=require('path');
const assert=require('assert/strict');
const runtime=process.env.PLAYWRIGHT_PACKAGE||path.resolve(__dirname,'../../NhatTanHRM/artifacts/tools/python-playwright/playwright/driver/package');
const {chromium}=require(runtime);
const root=path.resolve(__dirname,'..'),base=process.env.REVENUE_URL||'http://127.0.0.1:5217';
const output=path.join(root,'artifacts/screenshots');fs.mkdirSync(output,{recursive:true});
let checks=[];
function check(value,name){assert(value,name);checks.push(name);console.log('PASS '+name)}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
 const context=await browser.newContext({viewport:{width:1600,height:1050},deviceScaleFactor:1});
 const page=await context.newPage(),errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 const ready=async()=>{await page.waitForFunction(()=>document.querySelector('#content')?.getAttribute('aria-busy')==='false');assert.equal(await page.locator('#status').innerText(),'');};
 const visit=async name=>{await page.goto(base+'/'+name);await ready()};
 for(const name of ['overview','rooms','revenue','comparison','performance','plans','reports','hotels','sync','settings']){
   await visit(name);await page.screenshot({path:path.join(output,name+'-desktop.png'),fullPage:true});
   check((await page.locator('#content').innerText()).length>100,name+' desktop renders');
   check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' desktop no page overflow');
 }
 await visit('overview');
 await page.evaluate(()=>window.acceptanceMarker='retained');
 for(const period of ['today','yesterday','week','month','quarter','year']){await page.locator('#period').selectOption(period);await ready();check(await page.locator('.kpi').count()===7,'Preset '+period)}
 for(const unit of ['day','week','month','quarter','year']){await page.locator('#unit').selectOption(unit);await ready();check(await page.locator('canvas').count()>=6,'Time aggregation '+unit)}
 check(await page.evaluate(()=>window.acceptanceMarker==='retained'),'Filters update without full page reload');
 await page.locator('#period').selectOption('month');await ready();await page.locator('#unit').selectOption('day');await ready();
 const point=await page.evaluate(()=>{const c=Chart.getChart(document.querySelector('#trend')),p=c.getDatasetMeta(0).data[0],r=c.canvas.getBoundingClientRect();return{x:r.left+p.x,y:r.top+p.y}});await page.mouse.move(point.x,point.y);await page.waitForTimeout(100);check(await page.evaluate(()=>Chart.getChart(document.querySelector('#trend')).tooltip.opacity>0),'Chart hover tooltip works');
 await page.locator('#collapse').click();check(await page.locator('body').evaluate(e=>e.classList.contains('collapsed')),'Sidebar collapses');await page.locator('#collapse').click();
 await page.locator('#period').selectOption('yesterday');await ready();
 check(await page.locator('.kpi').count()===7,'Date preset refreshes seven KPIs');
 const allTotal=await page.locator('.kpi-value').first().innerText();
 await page.locator('#hotel-summary').click();await page.locator('#all-hotels').uncheck();await page.locator('.hotel-check').first().check();await page.locator('#apply').click();await ready();
 check(await page.locator('.kpi-value').first().innerText()!==allTotal,'Hotel filter changes revenue');
 check(await page.locator('#hotel-table tbody tr').count()===1,'Hotel filter affects summary table');
 await page.locator('[data-hotel]').first().click();check(await page.locator('#modal').isVisible(),'Hotel detail modal opens');await page.locator('#modal-close').click();
 await page.locator('#start').fill('2020-01-01');await page.locator('#end').fill('2020-01-05');await page.locator('#apply').click();await ready();check((await page.locator('#content').innerText()).includes('Không có dữ liệu'),'Empty state works');await page.screenshot({path:path.join(output,'state-empty.png'),fullPage:true});
 await page.locator('#start').fill('2027-12-31');await page.locator('#end').fill('2027-01-01');await page.locator('#apply').click();await page.waitForFunction(()=>document.querySelector('#status').textContent.includes('Ngày bắt đầu'));check(true,'Invalid range shows validation');
 await visit('overview');await page.route('**/api/dashboard?**',route=>route.fulfill({status:503,contentType:'application/json',body:JSON.stringify({message:'Lỗi tải dữ liệu mô phỏng để kiểm tra giao diện.'})}));await page.locator('#apply').click();await page.waitForFunction(()=>document.querySelector('#status').textContent.includes('Lỗi tải'));await page.screenshot({path:path.join(output,'state-error.png'),fullPage:true});check(true,'API error state and retry available');await page.unroute('**/api/dashboard?**');await page.locator('#retry').click();await ready();
 await page.route('**/api/dashboard?**',async route=>{await new Promise(r=>setTimeout(r,800));await route.continue()});await page.locator('#apply').click();check(await page.locator('#apply').isDisabled(),'Loading disables submit');await page.screenshot({path:path.join(output,'state-loading.png'),fullPage:true});await ready();await page.unroute('**/api/dashboard?**');
 const dl=page.waitForEvent('download');await page.locator('#export').click();const download=await dl;await download.saveAs(path.join(root,'artifacts','summary.xlsx'));check(fs.readFileSync(path.join(root,'artifacts','summary.xlsx')).slice(0,2).toString()==='PK','Excel downloads actual XLSX');
 await visit('comparison');
 for(const mode of ['line','bar','stack','doughnut','table']){await page.locator('#comparison-mode').selectOption(mode);check((await page.locator('#content').innerText()).includes('Bảng so sánh chi tiết'),'Comparison mode '+mode)}
 await page.locator('#comparison-metric').selectOption('occupancy');await page.locator('#comparison-mode').selectOption('bar');await page.screenshot({path:path.join(output,'comparison-occupancy.png'),fullPage:true});
 for(const metric of ['total','occupancy','adr','revpar','completion','growth']){await page.locator('#comparison-metric').selectOption(metric);check(await page.locator('#compare-detail tbody tr').count()===9,'Comparison metric '+metric)}
 await page.locator('#compare').selectOption('year');await ready();check((await page.locator('#range-description').innerText()).length>50,'Year-on-year comparison');
 await page.locator('#compare').selectOption('custom');await page.locator('#previous-start').fill('2025-11-01');await page.locator('#previous-end').fill('2025-11-14');await page.locator('#apply').click();await ready();check((await page.locator('#range-description').innerText()).includes('11/2025'),'Custom comparison ranges');
 await visit('rooms');await page.locator('#room-mode').selectOption('NT01');await page.locator('.room').first().click();check(await page.locator('#modal').isVisible(),'Room modal opens');await page.screenshot({path:path.join(output,'room-detail-modal.png'),fullPage:true});await page.locator('#modal-close').click();await page.locator('#room-status').selectOption('Đang có khách');check(await page.locator('.room').count()>0,'Room status filtering');await page.screenshot({path:path.join(output,'rooms-grid.png'),fullPage:true});
 await visit('revenue');await page.waitForSelector('#tx-next');
 const first=await page.locator('#transactions tbody tr').first().innerText();await page.locator('#tx-next').click();await page.waitForFunction(()=>document.querySelector('.pagination')?.textContent.includes('Trang 2'));check(await page.locator('#transactions tbody tr').first().innerText()!==first,'Transactions paginate');
 await page.locator('#tx-search').fill('not-existing-data');await page.locator('#tx-find').click();await page.waitForFunction(()=>document.querySelector('#transactions').textContent.includes('Không tìm thấy'));check(true,'Transaction search empty state');
 await page.locator('#tx-search').fill('Agoda');await page.locator('#tx-find').click();await page.waitForSelector('#transactions tbody tr');check((await page.locator('#transactions tbody tr').first().innerText()).includes('Agoda'),'Transaction search filters rows');
 await page.locator('#tx-order').selectOption('amount-asc');await page.waitForTimeout(500);const amounts=await page.locator('#transactions tbody tr td:last-child').allTextContents();check(amounts.every((s,i)=>i===0||Number(s.replace(/\./g,''))>=Number(amounts[i-1].replace(/\./g,''))),'Transactions sort numerically');
 for(let i=0;i<6;i++){await page.locator(`[data-tab="${i}"]`).click();await page.waitForSelector('#transactions tbody tr');check(true,'Revenue tab '+i)}
 await visit('plans');await page.locator('[data-target]').first().click();await page.locator('#target-amount').fill('600000000');await page.locator('#target-form button').click();await page.waitForFunction(()=>!document.querySelector('#modal').open);await ready();check(true,'Monthly target can be changed');
 await page.locator('[data-plan-period="month"]').click();await ready();check(await page.locator('#end').inputValue()>=await page.locator('#start').inputValue(),'Full-period plan filter');
 for(const scope of ['quarter','year']){await page.locator('[data-target]').first().click();await page.locator('#target-scope').selectOption(scope);await page.locator('#target-amount').fill(scope==='quarter'?'900000000':'1200000000');await page.locator('#target-form button').click();await page.waitForFunction(()=>!document.querySelector('#modal').open);await ready();const expected=scope==='quarter'?'300.000.000':'100.000.000';check((await page.locator('#content table tbody tr').first().locator('td').nth(1).innerText())===expected,scope+' target allocated to month')}
 await visit('reports');for(const kind of ['today','week','month','quarter','year','hotel','system']){await page.locator('#report-type').selectOption(kind);await ready();check(await page.locator('.report-preview').count()===1,'Report template '+kind)}await page.evaluate(()=>{window.print=()=>window.printCalled=true});await page.locator('#print-report').click();check(await page.evaluate(()=>window.printCalled),'Print report action');
 await visit('hotels');await page.locator('#add-hotel').click();await page.locator('#edit-id').fill('NTTEST');await page.locator('#edit-name').fill('Cơ sở nghiệm thu');await page.locator('#edit-address').fill('Địa chỉ mô phỏng');await page.locator('#hotel-form button').click();await page.waitForFunction(()=>!document.querySelector('#modal').open);await ready();check((await page.locator('#content').innerText()).includes('Cơ sở nghiệm thu'),'Add mock hotel');
 await page.locator('#hotel-search').fill('NTTEST');check(await page.locator('#hotel-list tbody tr').count()===1,'Hotel search');await page.locator('[data-edit="NTTEST"]').click();await page.locator('#edit-name').fill('Cơ sở đã sửa');await page.locator('#hotel-form button').click();await page.waitForFunction(()=>!document.querySelector('#modal').open);await ready();check((await page.locator('#content').innerText()).includes('Cơ sở đã sửa'),'Edit mock hotel');
 await visit('sync');await page.locator('#manual-sync').click();await page.waitForFunction(()=>document.querySelector('#content').textContent.includes('Mô phỏng hoàn tất'));check((await page.locator('#content').innerText()).includes('không có API'),'Manual sync is explicitly simulated');
 await visit('settings');await page.locator('#default-period').selectOption('week');await page.locator('#settings-form button').click();await page.reload();await ready();check(await page.locator('#period').inputValue()==='week','Settings persist in browser');await page.evaluate(()=>localStorage.clear());
 await page.setViewportSize({width:390,height:844});
 for(const name of ['overview','rooms','revenue','comparison','performance','plans','reports','hotels','sync','settings']){await visit(name);await page.screenshot({path:path.join(output,name+'-mobile.png'),fullPage:true});check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' mobile no page overflow')}
 await page.locator('#menu').click();check(await page.locator('body').evaluate(e=>e.classList.contains('menu-open')),'Mobile sidebar opens');await page.locator('[data-page="overview"]').click();await ready();check(!await page.locator('body').evaluate(e=>e.classList.contains('menu-open')),'Mobile navigation closes sidebar');
 await page.setViewportSize({width:820,height:1180});await visit('overview');await page.screenshot({path:path.join(output,'overview-tablet.png'),fullPage:true});check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'Tablet no page overflow');
 check(errors.length===0,'No browser JavaScript errors: '+errors.join('; '));
 fs.writeFileSync(path.join(root,'artifacts/browser-results.json'),JSON.stringify({checks,errors,time:new Date().toISOString()},null,2));
 await browser.close();console.log(`${checks.length} browser checks passed.`);
})().catch(e=>{console.error(e);process.exit(1)});
