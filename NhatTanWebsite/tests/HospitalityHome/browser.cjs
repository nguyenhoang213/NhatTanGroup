// All mutations run in memory. --live only reads the existing local preview.
const {chromium}=require(process.env.WEBSITE_PLAYWRIGHT_PACKAGE||'playwright');
const {spawn}=require('node:child_process');
const fs=require('node:fs'),path=require('node:path'),net=require('node:net'),crypto=require('node:crypto');
const root=process.cwd(),out=path.join(root,'artifacts/hospitality-home');
fs.mkdirSync(out,{recursive:true});
const checks=[];let host,browser;
function check(ok,name){if(!ok)throw Error(name);checks.push(name);console.log('PASS: '+name);}
(async()=>{
    const live=process.argv.includes('--live'),importing=process.argv.includes('--import');
    let base='http://127.0.0.1:5240',password;
    if(!live){
        const port=await new Promise(resolve=>{const s=net.createServer();s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p));});});
        base='http://127.0.0.1:'+port;password='Test!9aA'+crypto.randomBytes(20).toString('hex');
        const env={...process.env,ASPNETCORE_ENVIRONMENT:'Testing',ASPNETCORE_URLS:base,Testing__Initialize:'true',Bootstrap__Email:'home@example.invalid',Bootstrap__Password:password,Website__DataRoot:path.join(out,'data'),Website__Origin:base,Logging__EventLog__LogLevel__Default:'None'};
        delete env.ConnectionStrings__Website;
        const log=fs.openSync(path.join(out,'server.log'),'w');
        host=spawn('dotnet',[process.env.WEBSITE_TEST_ASSEMBLY],{cwd:path.join(root,'src/NhatTanWebsite.Web'),env,stdio:['ignore',log,log],windowsHide:true});
        for(let i=0;i<100;i++){try{await fetch(base+'/vi');break;}catch{await new Promise(r=>setTimeout(r,200));}}
    }
    browser=await chromium.launch({channel:'msedge',headless:true});
    const context=await browser.newContext({viewport:{width:1440,height:1000},reducedMotion:'reduce'});
    await context.route(/https:\/\//,r=>r.abort());
    const page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
    async function documentFor(module,language){
        await page.goto(base+'/admin/content?module='+module+'&language='+language);
        const ids=await page.locator('a[href*="/admin/content/edit/"]').evaluateAll(items=>[...new Set(items.map(a=>a.getAttribute('href').split('/').pop()))]);
        for(const id of ids){const data=await (await page.request.get(base+'/admin/designer/'+id+'/data')).json();if(data.slug===(module==='home'?'home':'gioi-thieu'))return data;}
        throw Error('Fixture document not found');
    }
    if(!live){
        await page.goto(base+'/admin/account/login');await page.locator('#Email').fill('home@example.invalid');await page.locator('#Password').fill(password);await page.locator('button[type=submit],button.button').click();await page.waitForURL(base+'/admin');
    }
    if(importing){
        const introduction=await documentFor('pages','vi');
        // The old running layout has no homepage stylesheet. Verify the imported CSS independently.
        await context.route('**/css/hospitality-home.css*',r=>r.abort());
        await page.goto(base+'/preview/home-vi.html');await page.locator('#prepare-cms-draft').click();await page.waitForURL(/\/admin\/designer\/preview\//);
        const id=new URL(page.url()).pathname.split('/').pop();
        const data=await (await page.request.get(base+'/admin/designer/'+id+'/data')).json();
        check(data.module==='home'&&data.slug==='home','Apply design targets the homepage module');
        const frame=page.frameLocator('#draft-frame');await frame.locator('.nth-property-link').first().waitFor();
        check(await frame.locator('.nth-property-link').count()===11,'CMS draft keeps 11 properties');
        check(await frame.locator('.nth-facts strong').first().evaluate(e=>parseFloat(getComputedStyle(e).fontSize)>=40),'Imported CSS keeps homepage typography without external stylesheet');
        await page.locator('[data-device="Mobile"]').click();
        check(await frame.locator('html').evaluate(e=>e.scrollWidth<=innerWidth+1),'Imported homepage fits mobile');
        await page.locator('#apply-draft').click();await page.locator('#confirm-apply').click();await page.locator('.preview-warning').filter({hasText:'đã được xuất bản thành công'}).waitFor();
        const publicResponse=await page.request.get(base+'/vi'),html=await publicResponse.text();
        check(publicResponse.status()===200&&html.includes('nt-home')&&html.includes('data-nt-page='),'CMS confirmation publishes the homepage visual design');
        const after=await (await page.request.get(base+'/admin/designer/'+introduction.id+'/data')).json();
        check(after.version===introduction.version,'Homepage Apply leaves the introduction unchanged');
        await page.goto(base+'/vi');await page.screenshot({path:path.join(out,'cms-applied.png'),fullPage:true});
    }else{
        for(const language of ['vi','en']){
            if(!live){
                const home=await documentFor('home',language);await page.goto(base+'/admin/content/edit/'+home.id);
                const token=await page.locator('#content-form input[name=__RequestVerificationToken]').inputValue(),version=await page.locator('#Version').inputValue();
                const response=await page.request.post(base+'/admin/content/publish/'+home.id,{form:{__RequestVerificationToken:token,version}});check(response.ok(),'Isolated homepage fixture published '+language);
            }
            for(const width of [1440,768,390]){
                await page.setViewportSize({width,height:1000});
                const response=await page.goto(base+(live?'/preview/home-'+language+'.html':'/'+language));
                check(response.status()===200,'Homepage HTTP '+language+'/'+width);
                if(!live&&width===1440)fs.writeFileSync(path.join(out,'rendered-'+language+'.html'),await response.text());
                await page.evaluate(async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>{i.loading='eager';return i.decode().catch(()=>{});}));});
                check(await page.locator('h1').count()===1,'Single homepage title '+language+'/'+width);
                check(await page.locator('.nth-property-link').count()===11,'All 11 properties listed '+language+'/'+width);
                check(await page.locator('.nth-stay-card').count()===3,'Three featured properties '+language+'/'+width);
                check(await page.locator('.nth-lifestyle-grid article').count()===2,'Cafe and restaurant included '+language+'/'+width);
                check(await page.locator('.nt-home img').evaluateAll(items=>items.every(i=>i.naturalWidth>0&&i.getAttribute('src').startsWith('/images/properties/'))),'Real local photographs loaded '+language+'/'+width);
                check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'No horizontal overflow '+language+'/'+width);
                check(await page.locator('.site-header').count()===1&&await page.locator('.site-footer').count()===1,'One shared header and footer '+language+'/'+width);
                check(!await page.locator('main').innerText().then(text=>/Phương Đ|Nguồn ảnh|Photo source|Chăm chút từng điểm chạm/.test(text)),'No excluded property or source labels '+language+'/'+width);
                await page.locator('.nth-actions a[href="#nth-stays"]').click();check(new URL(page.url()).hash==='#nth-stays','Stay CTA navigates to property collection '+language+'/'+width);
                await page.evaluate(()=>scrollTo(0,0));
                if(live)check(await page.locator('#prepare-cms-draft').isVisible(),'Homepage Apply button visible '+language+'/'+width);
                if(width===390){await page.locator('.menu-toggle').click();check(await page.locator('#primary-navigation').evaluate(e=>e.classList.contains('open')),'Mobile navigation opens '+language);await page.keyboard.press('Escape');}
                await page.screenshot({path:path.join(out,(live?'local-':'')+language+'-'+width+'.png'),fullPage:true});
                await page.screenshot({path:path.join(out,(live?'local-':'')+language+'-'+width+'-first-fold.png')});
            }
        }
    }
    check(errors.length===0,'No homepage JavaScript errors');
    fs.writeFileSync(path.join(out,importing?'cms-import-results.json':live?'local-results.json':'results.json'),JSON.stringify({success:true,checks},null,2));
})().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();if(host)host.kill();});
