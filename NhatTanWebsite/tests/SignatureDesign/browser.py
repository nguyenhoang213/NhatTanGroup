"""Local Signature visual acceptance; never publishes or submits business forms."""
import json,os,sys
from pathlib import Path
from playwright.sync_api import sync_playwright
sys.stdout.reconfigure(encoding='utf-8')
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'artifacts/signature-design'
BASE='https://localhost:7240'
HOME='a9925ac8-595b-4e6d-9fc3-8966f07d448b'
checks=[];errors=[]
def check(ok,name):
    if not ok:raise AssertionError(name)
    checks.append(name)
with sync_playwright() as p:
    browser=p.chromium.launch(headless=True,channel='msedge')
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000},reduced_motion='reduce')
    page=context.new_page();page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto(BASE+'/admin/account/login')
    page.locator('#Email').fill(os.environ['CMS_VERIFY_USERNAME']);page.locator('#Password').fill(os.environ['CMS_VERIFY_PASSWORD'])
    with page.expect_navigation():page.locator('button[type=submit],button.button').click()
    check(page.url==BASE+'/admin','Authenticated CMS')
    data=page.request.get(BASE+f'/admin/designer/{HOME}/data').json()
    check(data['useSiteLayout']==False,'Standalone draft setting retained')
    check('Kiến tạo giá trị' in data['html'],'Signature content retained')
    render=f'/admin/designer/render/{HOME}?version={data["version"]}&mode=draft'
    for width,height in [(1440,1000),(768,1024),(390,844)]:
        page.set_viewport_size({'width':width,'height':height})
        response=page.goto(BASE+render)
        check(response.status==200,f'Draft HTTP {width}')
        page.locator('.sg-hero h1').wait_for()
        page.evaluate('async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>{i.loading="eager";return i.decode().catch(()=>{})}))}')
        check(page.locator('.sg-header').count()==1 and page.locator('.site-header').count()==0,f'Exactly one designed header {width}')
        check(page.locator('.sg-footer').count()==1 and page.locator('.site-footer').count()==0,f'Exactly one designed footer {width}')
        check(page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),f'Draft no horizontal overflow {width}')
        check(page.locator('img').evaluate_all('(items)=>items.every(i=>i.complete&&i.naturalWidth>0)'),f'Draft all images loaded {width}')
        check(page.locator('.sg-hero h1').evaluate('(e)=>getComputedStyle(e).fontFamily.includes("Noto Serif")') and page.evaluate('document.fonts.check("400 40px \\\"Noto Serif\\\"", "Trải nghiệm Nhật Tân")'),f'Vietnamese serif font loaded {width}')
        check(page.locator('meta[name=robots]').get_attribute('content')=='noindex,nofollow',f'Draft noindex {width}')
        check('no-store' in response.headers.get('cache-control',''),f'Draft cache private {width}')
        page.screenshot(path=str(OUT/f'home-{width}.png'),full_page=True)
        page.screenshot(path=str(OUT/f'home-{width}-first-fold.png'))
        if width==390:
            page.locator('.sg-mobile-menu summary').click()
            check(page.locator('.sg-mobile-menu').get_attribute('open') is not None,'Home native mobile menu opens')
            page.locator('.sg-mobile-menu nav a').first.click()
    english=json.loads((OUT/'saved-en.json').read_text(encoding='utf-8'))
    for width,height in [(1440,1000),(768,1024),(390,844)]:
        page.set_viewport_size({'width':width,'height':height})
        response=page.goto(BASE+f'/admin/designer/render/{english["id"]}?version={english["version"]}&mode=draft')
        check(response.status==200,f'English home HTTP {width}')
        page.evaluate('async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>{i.loading="eager";return i.decode().catch(()=>{})}))}')
        check('Creating value.' in page.locator('.sg-hero h1').inner_text(),f'English copy rendered {width}')
        check(page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),f'English home no overflow {width}')
        check(page.locator('.sg-experience-card').evaluate_all('(items)=>items.every(i=>i.getAttribute("href").startsWith("/en/"))'),f'English home localized links {width}')
        page.screenshot(path=str(OUT/f'home-en-{width}.png'),full_page=True)
    for language in ['vi','en']:
        for module in ['sectors','brands','news','jobs','contact']:
            for width,height in [(1440,1000),(768,1024),(390,844)]:
                page.set_viewport_size({'width':width,'height':height})
                response=page.goto(BASE+f'/{language}/{module}')
                check(response.status==200,f'Public {language}/{module} HTTP {width}')
                page.evaluate('async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>{i.loading="eager";return i.decode().catch(()=>{})}))}')
                check(page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),f'Public {language}/{module} no overflow {width}')
                check(page.locator('.signature-heading-photo img').evaluate('(i)=>i.complete&&i.naturalWidth>0'),f'Public {language}/{module} image {width}')
                check(page.locator('.site-header').count()==1 and page.locator('.site-footer').count()==1,f'Public {language}/{module} shared layout {width}')
                page.screenshot(path=str(OUT/f'{language}-{module}-{width}.png'),full_page=True)
                if width==390:
                    page.locator('.menu-toggle').click()
                    check(page.locator('#primary-navigation').evaluate('(e)=>e.classList.contains("open")'),f'Public {language}/{module} mobile menu opens')
                    page.keyboard.press('Escape')
                    check(page.locator('.menu-toggle').get_attribute('aria-expanded')=='false',f'Public {language}/{module} mobile menu closes')
    page.set_viewport_size({'width':1440,'height':1000})
    page.goto(BASE+'/vi')
    check(page.locator('.nt-signature-home').count()==0,'Draft has not replaced published homepage')
    check(page.locator('script[src*="grapes"]').count()==0,'Public does not load GrapesJS')
    # Open the real editor, verify full project rehydrates and the layout flag is exposed.
    page.goto(BASE+'/admin/designer/'+HOME)
    page.locator('#use-site-layout').wait_for()
    page.frame_locator('.gjs-frame').locator('.sg-hero h1').wait_for(timeout=30000)
    check(not page.locator('#use-site-layout').is_checked(),'Studio standalone checkbox retained')
    check(page.frame_locator('.gjs-frame').locator('.sg-hero h1').count()==1,'Studio restores Signature project')
    page.screenshot(path=str(OUT/'studio-desktop.png'))
    check(not errors,'No browser JavaScript errors')
    (OUT/'results.json').write_text(json.dumps({'success':True,'checks':checks,'errors':errors,'previewUrl':BASE+f'/admin/designer/preview/{HOME}?version={data["version"]}'},ensure_ascii=False,indent=2),encoding='utf-8')
    print(f'{len(checks)} Signature checks passed',flush=True)
    browser.close()
