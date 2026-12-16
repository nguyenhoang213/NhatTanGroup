// Isolated in-memory website only. Never connects to SQL Server.
const {chromium}=require(process.env.WEBSITE_PLAYWRIGHT_PACKAGE||'playwright');
const {spawn}=require('node:child_process');
const fs=require('node:fs');
const path=require('node:path');
const net=require('node:net');
const crypto=require('node:crypto');
const root=process.cwd(),out=path.join(root,'artifacts','hospitality-about');
fs.mkdirSync(out,{recursive:true});
let host,browser;
const checks=[];
function check(ok,name){if(!ok)throw Error(name);checks.push(name);console.log('PASS: '+name);}
(async()=>{
    if(process.argv.includes('--local-preview')){
        browser=await chromium.launch({channel:'msedge',headless:true});
        const context=await browser.newContext({reducedMotion:'reduce'});
        await context.route(/https:\/\//,r=>r.abort());
        const page=await context.newPage();
        for(const language of ['vi','en'])for(const width of [1440,390]){
            await page.setViewportSize({width,height:900});
            const response=await page.goto('http://127.0.0.1:5240/preview/hospitality-'+language+'.html');
            check(response.status()===200,'Existing local host serves preview '+language+'/'+width);
            check(await page.locator('.nta-property').count()===11,'Local preview contains 11 properties '+language+'/'+width);
            check(await page.locator('.nta-dining-grid article').count()===2,'Local preview includes cafe and restaurant '+language+'/'+width);
            check(await page.locator('#prepare-cms-draft').isVisible(),'Local preview Apply design button visible '+language+'/'+width);
            await page.evaluate(()=>document.fonts.ready);
            check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'Local preview no overflow '+language+'/'+width);
            check(await page.locator('.nt-about h1').evaluate(e=>getComputedStyle(e).fontFamily.includes('Noto Serif')),'Local preview styles loaded '+language+'/'+width);
            if(width===390){await page.locator('.menu-toggle').click();check(await page.locator('#primary-navigation').evaluate(e=>e.classList.contains('open')),'Local preview mobile navigation opens '+language);await page.keyboard.press('Escape');}
            await page.screenshot({path:path.join(out,'local-'+language+'-'+width+'.png'),fullPage:true});
        }
        fs.writeFileSync(path.join(out,'local-preview-results.json'),JSON.stringify({success:true,checks},null,2));
        return;
    }
    const port=await new Promise(resolve=>{const server=net.createServer();server.listen(0,'127.0.0.1',()=>{const port=server.address().port;server.close(()=>resolve(port));});});
    const base='http://127.0.0.1:'+port,password='Test!9aA'+crypto.randomBytes(20).toString('hex');
    const log=fs.openSync(path.join(out,'server.log'),'w');
    const env={...process.env,ASPNETCORE_ENVIRONMENT:'Testing',ASPNETCORE_URLS:base,Testing__Initialize:'true',Bootstrap__Email:'about@example.invalid',Bootstrap__Password:password,Website__DataRoot:path.join(out,'data'),Website__Origin:base,Logging__EventLog__LogLevel__Default:'None'};
    delete env.ConnectionStrings__Website;
    host=spawn('dotnet',[process.env.WEBSITE_TEST_ASSEMBLY],{cwd:path.join(root,'src','NhatTanWebsite.Web'),env,stdio:['ignore',log,log],windowsHide:true});
    for(let i=0;i<100;i++){try{await fetch(base+'/vi');break;}catch{await new Promise(r=>setTimeout(r,200));}}
    browser=await chromium.launch({channel:'msedge',headless:true});
    const context=await browser.newContext({viewport:{width:1440,height:1000},reducedMotion:'reduce'});
    const page=await context.newPage(),errors=[];
    await context.route(/https:\/\/fonts\.(googleapis|gstatic)\.com\//,r=>r.abort());
    page.on('pageerror',e=>errors.push(e.message));
    // Deterministically exercise remote-image failure handling. No third-party services in acceptance checks.
    await page.route(/https:\/\/(bizweb\.dktcdn\.net|lbcdn\.airpaz\.com|res\.klook\.com)\//,r=>r.abort());
    await page.goto(base+'/admin/account/login');
    await page.locator('#Email').fill('about@example.invalid');
    await page.locator('#Password').fill(password);
    await page.locator('button[type=submit],button.button').click();
    await page.waitForURL(base+'/admin');
    if(process.argv.includes('--cms-import')){
        await page.goto(base+'/preview/hospitality-vi.html');
        await page.locator('#prepare-cms-draft').click();
        await page.waitForURL(/\/admin\/designer\/preview\//);
        const id=new URL(page.url()).pathname.split('/').pop();
        check(await page.locator('#apply-draft').isVisible(),'Imported design opens real CMS Apply button');
        const draft=page.frameLocator('#draft-frame');
        await draft.locator('.nta-property').first().waitFor();
        await draft.locator('html').evaluate(async()=>{if(document.readyState!=='complete')await new Promise(resolve=>window.addEventListener('load',resolve,{once:true}));await document.fonts.ready;});
        check(await draft.locator('.nta-property').count()===11,'CMS preview retains all 11 properties');
        check(await draft.locator('.nt-about img').evaluateAll(items=>items.every(i=>i.getAttribute('src').startsWith('/images/properties/'))),'CMS design uses only local property photographs');
        check(await draft.locator('.nta-wrap').first().evaluate(e=>parseFloat(getComputedStyle(e).marginLeft)>=19),'CMS sanitizer preserves horizontal spacing');
        await page.locator('[data-device="Mobile"]').click();
        check(await draft.locator('html').evaluate(e=>e.scrollWidth<=innerWidth+1),'Imported CMS design fits mobile frame');
        await page.locator('#apply-draft').click();
        await page.locator('#confirm-apply').click();
        await page.locator('.preview-warning').filter({hasText:'đã được xuất bản thành công'}).waitFor();
        const published=await page.request.get(base+'/vi/pages/gioi-thieu');
        check(published.status()===200&&(await published.text()).includes('nta-hotels'),'Confirmed CMS Apply publishes the imported introduction');
        const before=(await (await page.request.get(base+'/admin/designer/'+id+'/data')).json()).version;
        const anonymous=await browser.newContext();
        await anonymous.route(/https:\/\//,r=>r.abort());
        const visitor=await anonymous.newPage();let mutations=0;
        visitor.on('request',r=>{if(r.method()==='POST')mutations++;});
        await visitor.goto(base+'/preview/hospitality-vi.html');
        await visitor.locator('#prepare-cms-draft').click();
        await visitor.waitForURL(/\/admin\/account\/login/);
        check(mutations===0,'Anonymous Apply requests login before any write');
        const after=(await (await page.request.get(base+'/admin/designer/'+id+'/data')).json()).version;
        check(before===after,'Anonymous Apply preserves the CMS document');
        await anonymous.close();
        check(errors.length===0,'CMS import and Apply have no JavaScript errors');
        fs.writeFileSync(path.join(out,'cms-import-results.json'),JSON.stringify({success:true,checks},null,2));
        return;
    }
    for(const language of ['vi','en']){
        await page.goto(base+'/admin/content?module=pages&language='+language);
        const links=await page.locator('a[href*="/admin/content/edit/"]').evaluateAll(items=>items.map(a=>a.getAttribute('href')));
        let about;
        for(const link of links){const id=link.split('/').pop();const data=await (await page.request.get(base+'/admin/designer/'+id+'/data')).json();if(data.slug==='gioi-thieu'){about=data;break;}}
        check(!!about,'About CMS document '+language);
        check(!about.showPageHeading&&!about.showFeaturedImage,'Studio conversion avoids duplicate heading '+language);
        check(about.html.includes('nta-property'),'Studio imports designed introduction '+language);
        await page.goto(base+'/admin/content/edit/'+about.id);
        const token=await page.locator('#content-form input[name=__RequestVerificationToken]').inputValue();
        const version=await page.locator('#Version').inputValue();
        const published=await page.request.post(base+'/admin/content/publish/'+about.id,{form:{__RequestVerificationToken:token,version}});
        check(published.ok(),'Isolated fixture published '+language);
        for(const width of [1440,768,390]){
            await page.setViewportSize({width,height:900});
            const response=await page.goto(base+'/'+language+'/pages/gioi-thieu');
            check(response.status()===200,'Public introduction HTTP '+language+'/'+width);
            if(width===1440)fs.writeFileSync(path.join(out,'rendered-'+language+'.html'),await response.text());
            await page.evaluate(async()=>{await document.fonts.ready;document.querySelectorAll('.nta-property img').forEach(i=>i.loading='eager');});
            check(await page.locator('h1').count()===1,'One heading '+language+'/'+width);
            check(await page.locator('.nta-property').count()===11,'11 listed hotels '+language+'/'+width);
            check(!await page.locator('main').innerText().then(s=>s.includes('Phương Đ')),'Renovating property excluded '+language+'/'+width);
            check(await page.locator('.nta-dining-grid article').count()===2,'Cafe and restaurant '+language+'/'+width);
            check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'No horizontal overflow '+language+'/'+width);
            check(await page.locator('.nta-property figure').count()>=7,'Sourced property images '+language+'/'+width);
            check(await page.locator('.nt-about a[target="_blank"]').evaluateAll(items=>items.every(a=>a.rel.includes('noopener')&&a.rel.includes('noreferrer'))),'Safe external links '+language+'/'+width);
            await page.screenshot({path:path.join(out,language+'-'+width+'.png'),fullPage:true});
        }
        check(await page.locator('a[href="https://www.facebook.com/nhattanlovehotel"]').count()===1,'Confirmed Love Hotel page '+language);
        check(await page.locator('a[href="https://www.facebook.com/cafenhattan"]').count()===1,'Confirmed cafe page '+language);
        check(await page.locator('a[href="https://www.facebook.com/nhahangnhattandonganh"]').count()===1,'Confirmed restaurant page '+language);
    }
    check(errors.length===0,'No browser JavaScript errors');
    fs.writeFileSync(path.join(out,'results.json'),JSON.stringify({success:true,checks,remoteImages:'External requests deliberately blocked to exercise unavailable-photo state'},null,2));
})().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();if(host)host.kill();});
