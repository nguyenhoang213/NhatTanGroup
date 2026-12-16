// Run only against explicit Development --demo; fixtures are not suitable for production.
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require(process.env.PLAYWRIGHT_PACKAGE||'playwright');
const base=process.env.ACCOUNTING_URL||'http://127.0.0.1:5279';
const password=process.env.ACCOUNTING_TEST_PASSWORD;if(!password)throw Error('Set ACCOUNTING_TEST_PASSWORD');
const output=path.resolve(__dirname,'../artifacts/browser');fs.mkdirSync(output,{recursive:true});
const checks=[],errors=[];let page;
function check(v,name){assert(v,name);checks.push(name);console.log('PASS '+name);}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
 try{
 const context=await browser.newContext({viewport:{width:1600,height:1000}});page=await context.newPage();page.on('pageerror',e=>errors.push(e.message));
 let response=await page.goto(base+'/Documents/Index?companyId=1&module=Cash');check(page.url().includes('/Account/Login'),'anonymous routes require login');
 await page.locator('[name=UserName]').fill('admin');await page.locator('[name=Password]').fill(password);await Promise.all([page.waitForURL(url=>!url.pathname.includes('/Account/Login')),page.getByRole('button',{name:'Đăng nhập →'}).click()]);
 await page.goto(base+'/');check(await page.locator('main').innerText().then(x=>x.includes('CHẾ ĐỘ DEMO')),'demo-only fixture safety');
 check(await page.locator('.metric-card').count()===8,'dashboard shows eight posted-ledger metrics');
 const company=await page.locator('#scope-company').inputValue();const branch=await page.locator('[name=BranchId] option').nth(1).getAttribute('value');
 const baseQuery=`companyId=${company}&branchId=${branch}`;
 const routes=[['dashboard','/'],['catalog',`/Catalog?${baseQuery}`],['settings',`/Settings?companyId=${company}`],['security','/Settings/Security'],['budget',`/Management/Budget?${baseQuery}`],['assets',`/Management/Assets?${baseQuery}`],['tools',`/Management/Assets?${baseQuery}&tools=true`],['bank',`/Management/Bank?${baseQuery}`],['integrations',`/Integrations?companyId=${company}`],['audit',`/Settings/Audit?${baseQuery}`]];
 for(const kind of ['Trial','Income','Balance','Flow','Branches','Journal','Ledger','Debt','Cash','Bank','Stock','Assets','Budget'])routes.push(['report-'+kind,`/Reports?${baseQuery}&Kind=${kind}`]);
 for(const module of ['Cash','Bank','Purchases','Sales','Debt','Inventory','Advances','Payroll','Assets','Tools','General'])routes.push(['module-'+module,`/Documents?${baseQuery}&module=${module}`]);
 for(const [name,url] of routes){response=await page.goto(base+url);check(response.status()===200,name+' returns 200');check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' desktop contained layout');if(['dashboard','catalog','report-Trial','settings'].includes(name))await page.screenshot({path:path.join(output,name+'.png'),fullPage:true});}
 await page.goto(base+`/Documents/Create?${baseQuery}&module=General`);check(await page.locator('#entry-table tbody tr').count()===1,'new document has entry row');
 await page.locator('[name=Number]').fill('BROWSER-'+Date.now());await page.locator('[name="Lines[0].Amount"]').fill('123456.7891');
 await page.locator('#add-row').click();await page.locator('[name="Lines[1].Amount"]').fill('0.2109');check((await page.locator('#entry-total').innerText()).includes('123.457'),'fixed point total is exact');
 await page.locator('.remove-row').last().click();await page.locator('.copy-row').first().click();check(await page.locator('#entry-table tbody tr').count()===2,'row copy supported');await page.locator('.remove-row').last().click();
 await page.locator('.quick-add[data-kind=CostItem]').first().click();await page.locator('#quick-form [name=code]').fill('UI-'+Date.now());await page.locator('#quick-form [name=name]').fill('Khoản mục kiểm thử');await page.locator('#quick-form button[type=submit],#quick-form button:not([type])').first().click();await page.waitForFunction(()=>!document.querySelector('#quick-dialog').open);check(await page.locator('select[data-catalog=CostItem] option').count()>=3,'quick create persists and updates choices');
 await page.screenshot({path:path.join(output,'document-desktop.png'),fullPage:true});
 await Promise.all([page.waitForURL(/\/Documents\/Edit/),page.getByRole('button',{name:'Lưu nháp',exact:true}).click()]);check((await page.locator('h1').innerText()).includes('BROWSER-'),'draft persisted by backend');
 const id=Number(new URL(page.url()).pathname.split('/').pop()||new URL(page.url()).searchParams.get('id'));
 const csrf=await page.evaluate(async()=>{const r=await fetch('/Documents/Transition',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded'},body:'id=1&command=Delete'});return r.status;});check(csrf===400,'CSRF rejects tokenless POST');
 page.on('dialog',d=>d.accept());
 for(const label of ['Gửi duyệt','Duyệt chứng từ','Ghi sổ']){await Promise.all([page.waitForNavigation(),page.getByRole('button',{name:label,exact:true}).click()]);}
 check(await page.locator('h1 .badge').innerText()==='Đã ghi sổ','full draft-approve-post workflow');check(await page.getByRole('button',{name:'Lưu nháp',exact:true}).count()===0,'posted document disables edits');
 const editUrl=page.url();await page.goto(base+`/Reports?${baseQuery}&Kind=Trial`);check((await page.locator('tfoot').innerText()).includes('Cân đối'),'trial balance remains balanced');
 await page.setViewportSize({width:390,height:844});
 for(const [name,url] of [['dashboard','/'],['catalog',`/Catalog?${baseQuery}`],['document',editUrl.replace(base,'')],['report',`/Reports?${baseQuery}&Kind=Trial`]]){response=await page.goto(base+url);check(response.status()===200,name+' mobile renders');check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' mobile no page overflow');await page.screenshot({path:path.join(output,name+'-mobile.png'),fullPage:true});}
 await page.locator('#toggle-sidebar').click();check(await page.locator('body').evaluate(e=>e.classList.contains('sidebar-collapsed')),'mobile navigation opens');
 check(errors.length===0,'no browser JavaScript errors');
 const manifest=await context.request.get(base+'/manifest.webmanifest');check(manifest.ok()&&(await manifest.json()).display==='standalone','PWA manifest');
 await page.setViewportSize({width:1600,height:1000});await page.goto(base+'/Settings/Security');
 const token=await page.locator('input[name=__RequestVerificationToken]').first().inputValue();const viewer='viewer-'+Date.now();
 const roleId=await page.locator('select[name=roleId] option').filter({hasText:'Viewer'}).getAttribute('value');
 let created=await context.request.post(base+'/Settings/CreateUser',{headers:{'X-CSRF-TOKEN':token},form:{userName:viewer,email:viewer+'@test.local',displayName:'Branch viewer',password,role:'Viewer'}});check(created.ok(),'admin creates scoped test user');
 for(const module of ['General','Reports']){const grant=await context.request.post(base+'/Settings/Grant',{headers:{'X-CSRF-TOKEN':token},form:{roleId,companyId:company,branchId:branch,module,action:'View'}});check(grant.ok(),'dynamic branch grant '+module);}
 const restricted=await browser.newContext(),vp=await restricted.newPage();await vp.goto(base+'/Account/Login');await vp.locator('[name=UserName]').fill(viewer);await vp.locator('[name=Password]').fill(password);await Promise.all([vp.waitForURL(url=>url.pathname==='/'),vp.getByRole('button',{name:'Đăng nhập →'}).click()]);
 let scoped=await vp.goto(base+`/Reports?${baseQuery}&Kind=Trial`);check(scoped.status()===200,'branch viewer can view authorized report');
 scoped=await vp.goto(base+`/Reports?companyId=${company}&Kind=Trial`);check(scoped.status()===403,'branch viewer cannot expand report to whole company');
 scoped=await vp.goto(base+`/Reports?companyId=99999&Kind=Trial`);check(scoped.status()===403,'cross-company report request denied');
 scoped=await restricted.request.get(base+`/Reports/Export?${baseQuery}&Kind=Trial`);check(scoped.status()===403,'export permission enforced at backend');
 await vp.goto(editUrl);const viewerToken=await vp.locator('input[name=__RequestVerificationToken]').first().inputValue();const version=await vp.locator('input[name=Version]').inputValue();
 const forbidden=await restricted.request.post(base+'/Documents/Transition',{headers:{'X-CSRF-TOKEN':viewerToken},form:{id,command:'Unpost',version}});check(forbidden.status()===403,'forged unpost rejected by backend');
 check(await vp.getByRole('button',{name:'Bỏ ghi sổ',exact:true}).count()===0,'workflow buttons respect scoped role');await restricted.close();
 fs.writeFileSync(path.join(output,'result.json'),JSON.stringify({provider:'Development InMemory demo; SQL Server not exercised',checks,errors},null,2));console.log(`BROWSER: ${checks.length} checks passed`);
 }catch(e){if(page){fs.writeFileSync(path.join(output,'failure.txt'),(await page.locator('body').innerText()).slice(0,15000));await page.screenshot({path:path.join(output,'failure.png'),fullPage:true}).catch(()=>{});}throw e;}finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
