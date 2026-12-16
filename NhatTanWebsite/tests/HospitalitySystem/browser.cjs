// In-memory fixtures only. --live reads static previews without writing to the live CMS.
const {chromium}=require(process.env.WEBSITE_PLAYWRIGHT_PACKAGE||'playwright');
const {spawn}=require('node:child_process');
const fs=require('node:fs'),path=require('node:path'),net=require('node:net'),crypto=require('node:crypto');
const root=process.cwd(),out=path.join(root,'artifacts/hospitality-system');fs.mkdirSync(out,{recursive:true});
const checks=[],routes=[];let browser,host;
function check(ok,name){if(!ok)throw Error(name);checks.push(name);console.log('PASS: '+name);}
(async()=>{
 const live=process.argv.includes('--live'),headerOnly=process.argv.includes('--header');let base='http://127.0.0.1:5240',password;
 if(!live){
  const port=await new Promise(resolve=>{const s=net.createServer();s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p));});});base='http://127.0.0.1:'+port;
  password='Test!9aA'+crypto.randomBytes(20).toString('hex');const log=fs.openSync(path.join(out,'server.log'),'w');
  const env={...process.env,ASPNETCORE_ENVIRONMENT:'Testing',ASPNETCORE_URLS:base,Testing__Initialize:'true',Bootstrap__Email:'system@example.invalid',Bootstrap__Password:password,Website__DataRoot:path.join(out,'data'),Website__Origin:base,Logging__EventLog__LogLevel__Default:'None'};delete env.ConnectionStrings__Website;
  host=spawn('dotnet',[process.env.WEBSITE_TEST_ASSEMBLY],{cwd:path.join(root,'src/NhatTanWebsite.Web'),env,stdio:['ignore',log,log],windowsHide:true});
  for(let i=0;i<100;i++){try{await fetch(base+'/vi');break;}catch{await new Promise(r=>setTimeout(r,200));}}
 }
 browser=await chromium.launch({channel:'msedge',headless:true});const context=await browser.newContext({viewport:{width:1440,height:1000},reducedMotion:'reduce'});await context.route(/https:\/\//,r=>r.abort());
 const page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
 async function fields(html){return page.evaluate(s=>Object.fromEntries(new FormData(new DOMParser().parseFromString(s,'text/html').querySelector('#content-form'))),html);}
 async function publishForm(url,changes={}){
  const initial=await (await page.request.get(base+url)).text();let form=await fields(initial);Object.assign(form,changes);
  const save=await page.request.post(base+url,{form});if(!save.ok())throw Error('Fixture save failed: '+save.status());form=await fields(await save.text());
  const id=form.Id;const result=await page.request.post(base+'/admin/content/publish/'+id,{form:{__RequestVerificationToken:form.__RequestVerificationToken,version:form.Version}});if(!result.ok())throw Error('Fixture publication failed');return id;
 }
 async function documents(module,language){
  const html=await (await page.request.get(base+'/admin/content?module='+module+'&language='+language)).text();
  const ids=await page.evaluate(s=>[...new Set([...new DOMParser().parseFromString(s,'text/html').querySelectorAll('a[href^="/admin/designer/"]')].map(a=>a.getAttribute('href').split('/').pop()).filter(id=>/^[0-9a-f-]{36}$/i.test(id)))],html);
  const docs=[];for(const id of ids)docs.push(await (await page.request.get(base+'/admin/designer/'+id+'/data')).json());return docs;
 }
 if(!live){await page.goto(base+'/admin/account/login');await page.locator('#Email').fill('system@example.invalid');await page.locator('#Password').fill(password);await page.locator('button[type=submit],button.button').click();await page.waitForURL(base+'/admin');}
 if(headerOnly){
  const headers=await documents('menus','vi'),header=headers.find(d=>d.slug==='header');
  const before=(await (await page.request.get(base+'/admin/designer/'+(await documents('home','vi'))[0].id+'/data')).json()).version;
  await page.goto(base+'/preview/header-vi.html');await page.locator('#prepare-cms-draft').click();await page.waitForURL(/\/admin\/designer\/preview\//);
  check(new URL(page.url()).pathname.endsWith(header.id),'Header import targets the existing CMS Header');
  const data=await (await page.request.get(base+'/admin/designer/'+header.id+'/data')).json();
  check(data.module==='menus'&&data.slug==='header','Header remains in the Menu module');
  check(data.html.includes('data-nt-widget="navigation"')&&data.html.includes('data-nt-widget="language"'),'Navigation and language remain dynamic CMS widgets');
  const frame=page.frameLocator('#draft-frame');await frame.locator('.site-header').waitFor();
  check(await frame.locator('.site-header').count()===1,'Header preview renders exactly one topbar');
  await page.locator('#apply-draft').click();await page.locator('#confirm-apply').click();await page.locator('.preview-warning').filter({hasText:'đã được xuất bản thành công'}).waitFor();
  await page.goto(base+'/vi/brands');check(await page.locator('.nt-shared-header .site-header').count()===1,'Published Header is used across public pages');
  check((await (await page.request.get(base+'/admin/designer/'+(await documents('home','vi'))[0].id+'/data')).json()).version===before,'Header import leaves homepage content unchanged');
  await page.goto(base+'/vi/brands');await page.setViewportSize({width:390,height:844});await page.locator('.menu-toggle').click();check(await page.locator('#primary-navigation').evaluate(e=>e.classList.contains('open')),'CMS Header mobile drawer works');
  check(await page.locator('.language-switch a').getAttribute('href')==='/en/brands','CMS Header language switch keeps the current module');
  await page.setViewportSize({width:1440,height:1000});await page.goto(base+'/admin/designer/'+header.id);
  const studio=page.frameLocator('.gjs-frame');await studio.locator('.site-header').waitFor();
  check(await studio.locator('.site-header').count()===1&&await studio.locator('[data-nt-widget="navigation"]').count()===1,'Header reopens as editable components in Studio');
  await page.screenshot({path:path.join(out,'header-studio.png')});
 }else if(live){
  for(const language of ['vi','en'])for(const key of ['sectors','brands','news','jobs','contact'])for(const width of [1440,390]){
   await page.setViewportSize({width,height:900});const response=await page.goto(base+'/preview/site-'+language+'-'+key+'.html');check(response.status()===200,'Local system preview '+language+'/'+key+'/'+width);
   await page.evaluate(()=>document.fonts.ready);check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'Local preview fits '+language+'/'+key+'/'+width);
   check(await page.locator('.signature-heading-photo img').evaluate(i=>i.complete&&i.naturalWidth>0),'Local property photo loaded '+language+'/'+key+'/'+width);
  }
  await page.goto(base+'/preview/header-vi.html');check(await page.locator('#prepare-cms-draft[data-module="menus"]').isVisible(),'Apply Header button is available on local host');
 }else{
  const ownerNames=['Nhật Tân Vĩnh Ngọc','Nhật Tân Đông Trù','Nhật Tân Thăng Long','Nhật Tân Lê Trọng Tấn','Zen Shunga Hotel','Nhật Tân Vĩnh Thanh','Nhật Tân Vườn Đào','Nhật Tân An Phú','Love Hotel','Sapa Symphony','Nhật Tân Red River'];
  const slugs=['nhat-tan-vinh-ngoc','nhat-tan-dong-tru','nhat-tan-thang-long','nhat-tan-le-trong-tan','zen-shunga-hotel','nhat-tan-vinh-thanh','nhat-tan-vuon-dao','nhat-tan-an-phu','love-hotel','sapa-symphony','nhat-tan-red-river'];
  for(const language of ['vi','en']){
   const sectorDocs=await documents('sectors',language);for(const doc of sectorDocs)await publishForm('/admin/content/edit/'+doc.id,{'Document.Summary':language==='vi'?'Trải nghiệm trong hệ thống Nhật Tân.':'Experiences with Nhật Tân.','Document.Body':'<p>Nhật Tân · Hospitality collection.</p>'});
   const hotelSector=sectorDocs.find(d=>d.slug==='khach-san').id;
   for(const doc of await documents('menus',language))if(doc.slug==='header'||doc.slug==='footer')await publishForm('/admin/content/edit/'+doc.id);
   const header=(await documents('menus',language)).find(d=>d.slug==='header');fs.writeFileSync(path.join(out,'header-'+language+'.json'),JSON.stringify(header));
   const brandIds=[];
   for(let i=0;i<ownerNames.length;i++)brandIds.push(await publishForm('/admin/content/edit?module=brands&language='+language,{Slug:slugs[i],'Document.Title':ownerNames[i],'Document.Summary':language==='vi'?'Một điểm lưu trú trong hệ thống Nhật Tân.':'A place to stay in the Nhật Tân collection.','Document.Body':'<p>Nhật Tân · Hospitality collection.</p>','Document.Category':language==='vi'?'Khách sạn':'Hotels','Document.Location':i===9?'Sa Pa':'Hà Nội','Document.SectorId':hotelSector}));
   await publishForm('/admin/content/edit?module=news&language='+language,{Slug:'mau-bo-cuc','Document.Title':language==='vi'?'[Mẫu bố cục] Câu chuyện Nhật Tân':'[Layout sample] A Nhật Tân story','Document.Summary':language==='vi'?'Nội dung minh họa bố cục bài viết, không phải tin tức đã công bố.':'A layout sample, not an announced news story.','Document.Body':'<h2>Nhật Tân</h2><p>Sample editorial layout for review.</p>','Document.Category':'Journal'});
   const jobIds=[];for(let i=0;i<2;i++)jobIds.push(await publishForm('/admin/content/edit?module=jobs&language='+language,{Slug:'mau-vi-tri-'+i,'Document.Title':(language==='vi'?'[Mẫu bố cục] Vị trí ':'[Layout sample] Position ')+(i+1),'Document.Summary':language==='vi'?'Nội dung minh họa bố cục tuyển dụng.':'A sample recruitment layout.','Document.Body':'<p>Sample role description for layout review.</p>','Document.Department':i===0?'Front Office':'Service','Document.Location':'Hà Nội','Document.BrandId':brandIds[i],'Document.ClosingAt':'2027-12-31T12:00'}));
   const samples=[['sectors','/'+language+'/sectors'],['brands','/'+language+'/brands'],['news','/'+language+'/news'],['jobs','/'+language+'/jobs'],['contact','/'+language+'/contact'],['brand-detail','/'+language+'/brands/'+slugs[0]],['sector-detail','/'+language+'/sectors/khach-san'],['news-detail','/'+language+'/news/mau-bo-cuc'],['job-detail','/'+language+'/jobs/mau-vi-tri-0']];
   for(const [key,url] of samples){routes.push({language,key,url});for(const width of [1440,768,390]){
    await page.setViewportSize({width,height:1000});const response=await page.goto(base+url);check(response.status()===200,'Public page '+language+'/'+key+'/'+width);
    if(width===1440)fs.writeFileSync(path.join(out,language+'-'+key+'.html'),await response.text());
    await page.evaluate(async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>{i.loading='eager';return i.decode().catch(()=>{});}));});
    check(await page.locator('h1').count()===1,'One title '+language+'/'+key+'/'+width);check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'No overflow '+language+'/'+key+'/'+width);
    check(await page.locator('img[src^="/images/"]').evaluateAll(items=>items.every(i=>i.naturalWidth>0&&!i.src.includes('/signature/'))),'Local actual photographs '+language+'/'+key+'/'+width);
    await page.screenshot({path:path.join(out,language+'-'+key+'-'+width+'.png'),fullPage:true});
   }}
   await page.goto(base+'/'+language+'/brands?category='+(language==='vi'?encodeURIComponent('Khách sạn'):'Hotels')+'&page=2');check(await page.locator('.content-card').count()===2,'Pagination retains category filter '+language);
   await page.goto(base+'/'+language+'/jobs?brand='+brandIds[0]);check(await page.locator('.hp-job-row').count()===1,'Career brand filter returns only matching jobs '+language);
   await page.goto(base+'/'+language+'/news?q=missing-query');check(await page.locator('.hp-empty').count()===1&&await page.locator('.hp-reset').count()===1,'Empty search offers filter reset '+language);
  }
  await page.goto(base+'/vi/contact');let token=await page.locator('.public-form input[name=__RequestVerificationToken]').inputValue();
  let submitted=await page.request.post(base+'/vi/contact',{form:{__RequestVerificationToken:token,Name:'Layout test',Email:'invalid',Message:'test',Consent:'true'}});check((await submitted.text()).includes('validation-summary'),'Contact validation retains errors after redesign');
  await page.goto(base+'/vi/contact');token=await page.locator('.public-form input[name=__RequestVerificationToken]').inputValue();submitted=await page.request.post(base+'/vi/contact',{form:{__RequestVerificationToken:token,Name:'Layout test',Email:'layout@example.invalid',Message:'Isolated test',Consent:'true'}});check(submitted.ok()&&(await submitted.text()).includes('success'),'Contact form submits in the isolated host');
  fs.writeFileSync(path.join(out,'routes.json'),JSON.stringify(routes,null,2));
 }
 check(errors.length===0,'No system page JavaScript errors');fs.writeFileSync(path.join(out,headerOnly?'header-results.json':live?'local-results.json':'results.json'),JSON.stringify({success:true,checks},null,2));
})().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();if(host)host.kill();});
