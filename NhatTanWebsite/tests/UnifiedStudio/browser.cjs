// Real CMS interactions against a disposable in-memory host; never uses WEBSITE_DB.
const {chromium}=require(process.env.WEBSITE_PLAYWRIGHT_PACKAGE||'playwright');
const {spawn}=require('node:child_process');
const fs=require('node:fs'),path=require('node:path'),net=require('node:net'),crypto=require('node:crypto');
const root=process.cwd(),out=path.join(root,'artifacts/unified-studio');fs.mkdirSync(out,{recursive:true});
let host,browser;const checks=[];
function check(ok,label){if(!ok)throw Error(label);checks.push(label);console.log('PASS: '+label);}
(async()=>{
 const port=await new Promise(resolve=>{const server=net.createServer();server.listen(0,'127.0.0.1',()=>{const p=server.address().port;server.close(()=>resolve(p));});});
 const base='http://127.0.0.1:'+port,password='Test!9aA'+crypto.randomBytes(20).toString('hex');
 const log=fs.openSync(path.join(out,'server.log'),'w');
 const env={...process.env,ASPNETCORE_ENVIRONMENT:'Testing',ASPNETCORE_URLS:base,Testing__Initialize:'true',Bootstrap__Email:'studio@example.invalid',Bootstrap__Password:password,Website__DataRoot:path.join(out,'data'),Website__Origin:base,Logging__EventLog__LogLevel__Default:'None'};delete env.ConnectionStrings__Website;
 host=spawn('dotnet',[process.env.WEBSITE_TEST_ASSEMBLY],{cwd:path.join(root,'src/NhatTanWebsite.Web'),env,stdio:['ignore',log,log],windowsHide:true});
 for(let i=0;i<100;i++){try{await fetch(base+'/vi');break;}catch{await new Promise(r=>setTimeout(r,200));}}
 browser=await chromium.launch({channel:'msedge',headless:true});const context=await browser.newContext({viewport:{width:1440,height:1000}});await context.route(/https:\/\//,r=>r.abort());
 const page=await context.newPage();page.on('pageerror',error=>console.error('PAGE ERROR: '+error.message));await page.goto(base+'/admin/account/login');await page.locator('#Email').fill('studio@example.invalid');await page.locator('#Password').fill(password);await page.locator('button[type=submit],button.button').click();await page.waitForURL(base+'/admin');
 async function data(id){const r=await page.request.get(base+'/admin/designer/'+id+'/data');check(r.ok(),'Studio data '+id);return r.json();}
 async function formValues(html,selector='form'){return page.evaluate(({html,selector})=>Object.fromEntries(new FormData(new DOMParser().parseFromString(html,'text/html').querySelector(selector))),{html,selector});}
 async function content(module,changes){const url=base+'/admin/content/edit?module='+module+'&language=vi';let f=await formValues(await(await page.request.get(url)).text(),'#content-form');const r=await page.request.post(url,{form:{...f,...changes}});check(r.ok(),'Create fixture '+module);f=await formValues(await r.text(),'#content-form');check((await page.request.post(base+'/admin/content/publish/'+f.Id,{form:{__RequestVerificationToken:f.__RequestVerificationToken,version:f.Version}})).ok(),'Publish fixture '+module);return f.Id;}
 async function openSlot(kind,slot,language='vi'){
  await page.goto(base+'/admin/site-design/'+kind+'/'+slot+'?language='+language);
  if(page.url().includes('/new')){await page.locator('#new-title').fill(slot+' '+language);await page.locator('form[action="/admin/designer/create"] button').click();}
  console.log('Opened '+page.url());const id=new URL(page.url()).pathname.split('/').pop();await page.waitForFunction(()=>window.ntEditor&&document.querySelector('#save-button')?.disabled===false).catch(async e=>{fs.writeFileSync(path.join(out,'failed-page.html'),await page.content());throw e;});
  return data(id);
 }
 async function saveAndApply(d){
  const token=await page.locator('#designer-csrf input').inputValue();
  const r=await page.request.post(base+'/admin/designer/'+d.id+'/save',{headers:{RequestVerificationToken:token},data:{version:d.version,title:d.title,slug:d.slug,page:{formatVersion:1,html:d.html,css:d.css,projectJson:'{}',showPageHeading:false,showFeaturedImage:false,useSiteLayout:true}}});
  if(!r.ok())console.error(await r.text());check(r.ok(),'Save '+d.module+'/'+d.slug);const saved=await r.json();
  const applied=await page.request.post(base+'/admin/designer/'+d.id+'/apply',{headers:{RequestVerificationToken:token},data:{version:saved.version,fingerprint:saved.fingerprint}});
  check(applied.ok(),'Apply '+d.module+'/'+d.slug);return data(d.id);
 }
 async function isolated(d,selector){
  check(d.header===''&&d.footer==='','Canvas excludes unrelated shared chrome: '+d.slug);
  const frame=page.frameLocator('.gjs-frame');await frame.locator(selector).first().waitFor();
  check(await frame.locator('.site-header').count()===(d.slug==='header'?1:0),'Canvas Header isolation '+d.slug);
  check(await frame.locator('.site-footer').count()===(d.slug==='footer'?1:0),'Canvas Footer isolation '+d.slug);
  const r=await page.request.get(base+'/admin/designer/render/'+d.id+'?version='+d.version);check(r.ok(),'Isolated preview '+d.slug);
  const html=await r.text();fs.writeFileSync(path.join(out,d.slug+'-'+d.language+'.html'),html);fs.writeFileSync(path.join(out,d.slug+'-'+d.language+'.json'),JSON.stringify(d));
  const counts=await page.evaluate(html=>{const dom=new DOMParser().parseFromString(html,'text/html');return {header:dom.querySelectorAll('.site-header').length,footer:dom.querySelectorAll('.site-footer').length,home:dom.querySelectorAll('.hospitality-home').length};},html);
  check(counts.header===(d.slug==='header'?1:0)&&counts.footer===(d.slug==='footer'?1:0)&&counts.home===0,'Preview shows only the owned part: '+d.slug);
  await page.evaluate(()=>{window.ntEditor.getWrapper().append('<p class="studio-edit-check">Editable part</p>');});
  const saved=page.waitForResponse(r=>r.url().endsWith('/'+d.id+'/save')&&r.request().method()==='POST');await page.locator('#save-button').click();const response=await saved;
  check(response.ok(),'Actual Studio save with component project: '+d.slug);
  Object.assign(d,await data(d.id));check(d.html.includes('studio-edit-check'),'Edited components persisted '+d.slug);
 }
 await page.goto(base+'/admin/site-design');check(await page.locator('a[href*="/admin/site-design/shared/header"]').count()>0&&await page.locator('a[href*="/admin/site-design/shared/footer"]').count()>0,'Header and Footer have separate admin links');
 const brandId=await content('brands',{Slug:'studio-brand','Document.Title':'Studio Hotel','Document.Body':'<p>Hotel details</p>','Document.Category':'Hotels'});
 const jobId=await content('jobs',{Slug:'studio-job','Document.Title':'Studio job','Document.Body':'<p>Role details</p>','Document.BrandId':brandId,'Document.ClosingAt':'2027-12-31T12:00'});
 for(const language of ['vi','en'])for(const slot of ['header','footer']){
  let d=await openSlot('shared',slot,language);await isolated(d,slot==='header'?'.site-header':'.site-footer');
  const token=await page.locator('#designer-csrf input').inputValue();const wrong=await page.request.post(base+'/admin/designer/'+d.id+'/save',{headers:{RequestVerificationToken:token},data:{version:d.version,title:d.title,slug:slot==='header'?'footer':'header',page:{html:d.html,css:'',projectJson:'{}'}}});check(wrong.status()===400,'Cannot change shared slot '+slot);
  d=await saveAndApply(d);await page.goto(base+'/admin/designer/'+d.id);await page.frameLocator('.gjs-frame').locator(slot==='header'?'.site-header':'.site-footer').waitFor();check(true,'Shared design reopens '+slot+'/'+language);
 }
 for(const language of ['vi','en'])for(const slot of ['brands','sectors','news','jobs','contact']){
  let d=await openSlot('page',slot,language);await isolated(d,'h1');
  check(d.html.includes('data-nt-widget="'+(slot==='contact'?'contact':'listing')+'"'),'System layout keeps dynamic data '+slot);
  d=await saveAndApply(d);await page.goto(base+'/'+language+'/'+slot);check(await page.locator('.site-header').count()===1&&await page.locator('.site-footer').count()===1,'Published page assembles chrome once '+slot+'/'+language);
  check(await page.locator('h1').count()===1,'Published layout has one heading '+slot+'/'+language);
 }
 await content('brands',{Slug:'second-studio-brand','Document.Title':'Second live hotel','Document.Body':'<p>New hotel</p>','Document.Category':'Hotels'});
 await page.goto(base+'/vi/brands');check(await page.locator('.content-card').count()===2,'Published layout includes subsequently added records');
 await page.goto(base+'/vi/brands?q=Second');check(await page.locator('.content-card').count()===1,'Layout search remains functional');
 await page.goto(base+'/vi/contact');const token=await page.locator('.public-form input[name=__RequestVerificationToken]').inputValue();let r=await page.request.post(base+'/vi/contact',{form:{__RequestVerificationToken:token,Name:'Retained name',Email:'invalid',Message:'Retained message',Consent:'true'}});let html=await r.text();check(html.includes('Retained name')&&html.includes('validation-summary'),'Designed contact preserves values and validation');
 await page.goto(base+'/vi/contact');r=await page.request.post(base+'/vi/contact',{form:{__RequestVerificationToken:await page.locator('.public-form input[name=__RequestVerificationToken]').inputValue(),Name:'Studio',Email:'studio@example.invalid',Message:'Isolated submission',Consent:'true'}});check(r.ok()&&(await r.text()).includes('success'),'Designed contact submits successfully');
 await page.goto(base+'/admin/designer/'+jobId);await page.waitForFunction(()=>window.ntEditor);let job=await data(jobId);await isolated(job,'h1');check(job.html.includes('data-nt-widget="detail-extras"'),'Job design retains application block');job=await saveAndApply(job);
 await page.goto(base+'/vi/jobs/studio-job');check(await page.locator('.public-form').count()===1,'Designed job renders application form once');
 const jobToken=await page.locator('.public-form input[name=__RequestVerificationToken]').inputValue();r=await page.request.post(base+'/vi/apply/'+jobId,{form:{__RequestVerificationToken:jobToken,Name:'Applicant retained',Email:'applicant@example.invalid',Message:'Application message',Consent:'true'}});html=await r.text();check(r.ok()&&html.includes('Applicant retained')&&html.includes('validation-summary'),'Designed job retains application values and requires CV');
 const anonymous=await browser.newContext();const denial=await anonymous.request.get(base+'/admin/site-design',{maxRedirects:0});check(denial.status()===302,'Anonymous access to design registry is denied');await anonymous.close();
 fs.writeFileSync(path.join(out,'results.json'),JSON.stringify({checks},null,2));console.log(checks.length+' checks passed');
})().catch(e=>{console.error(e.stack);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();if(host){host.kill();await new Promise(r=>host.once('exit',r));}});
