const assert=require('assert/strict'),fs=require('fs'),path=require('path');
const {chromium}=require(process.env.PLAYWRIGHT_PACKAGE||'playwright');
const base=process.env.ACCOUNTING_URL||'http://127.0.0.1:5279';
const password=process.env.ACCOUNTING_TEST_PASSWORD;
if(!password)throw Error('Set ACCOUNTING_TEST_PASSWORD');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe'});
 const checks=[];const check=(v,name)=>{assert(v,name);checks.push(name);console.log('PASS '+name);};
 try{
 const page=await browser.newPage({viewport:{width:1440,height:950}});const errors=[];page.on('pageerror',e=>errors.push(e.message));
 const health=await page.request.get(base+'/health/ready');check(health.status()===200,'SQL readiness');
 await page.goto(base+'/Account/Login');await page.locator('[name=UserName]').fill('admin');await page.locator('[name=Password]').fill(password);
 await Promise.all([page.waitForURL(url=>url.pathname==='/'),page.getByRole('button',{name:'Đăng nhập →'}).click()]);
 check(!(await page.locator('main').innerText()).includes('CHẾ ĐỘ DEMO'),'SQL web is not memory demo');
 const company=await page.locator('#scope-company').inputValue();const branch=await page.locator('select[name=BranchId] option').nth(1).getAttribute('value');
 const query=`companyId=${company}&branchId=${branch}`;
 for(const kind of ['Trial','Income','Balance','Flow','Branches','Journal','Ledger','Debt','Cash','Bank','Stock','Assets','Budget']){
  const response=await page.goto(base+`/Reports?${query}&Kind=${kind}`);check(response.status()===200,'SQL report '+kind);
 }
 for(const [name,url] of [['catalog',`/Catalog?${query}`],['settings',`/Settings?companyId=${company}`],['security','/Settings/Security'],['budget',`/Management/Budget?${query}`],['assets',`/Management/Assets?${query}`],['bank',`/Management/Bank?${query}`],['integrations',`/Integrations?companyId=${company}`],['audit',`/Settings/Audit?${query}`],['document editor',`/Documents/Create?${query}&module=General`]]){
  const response=await page.goto(base+url);check(response.status()===200,'SQL screen '+name);
 }
 check(errors.length===0,'no JavaScript errors');
 const output=path.resolve(__dirname,'../artifacts/sql-browser');fs.mkdirSync(output,{recursive:true});
 await page.goto(base+'/');await page.screenshot({path:path.join(output,'dashboard.png'),fullPage:true});
 fs.writeFileSync(path.join(output,'result.json'),JSON.stringify({provider:'SQL Server Accounting_DB',mode:'Read-only screens; login audit only',checks,errors},null,2));
 console.log(`SQL BROWSER: ${checks.length} checks passed`);
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
