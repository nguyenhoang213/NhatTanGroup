"""Isolated browser acceptance. Never opens SQL Server. Test credentials exist only in memory."""
import base64
import json
import html
import os
from pathlib import Path
import re
import secrets
import socket
import struct
import subprocess
import sys
import time
import urllib.request
import zlib
from playwright.sync_api import sync_playwright
sys.stdout.reconfigure(encoding='utf-8')

ROOT = Path(__file__).resolve().parents[1]
WEB = ROOT / 'src' / 'NhatTanWebsite.Web'
ASSEMBLY = Path(os.environ.get('WEBSITE_TEST_ASSEMBLY', str(WEB / 'bin' / 'Release' / 'net10.0' / 'NhatTanWebsite.dll')))
OUT = ROOT / 'artifacts' / 'browser'
OUT.mkdir(parents=True, exist_ok=True)
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    PORT = sock.getsockname()[1]
BASE = f'http://127.0.0.1:{PORT}'
password = 'Test!9aA' + secrets.token_hex(16)
env = dict(os.environ, ASPNETCORE_ENVIRONMENT='Testing', ASPNETCORE_URLS=BASE,
           Testing__Initialize='true', Bootstrap__Email='acceptance@example.invalid',
           Bootstrap__Password=password, Website__DataRoot=str(OUT/'data'), Website__Origin=BASE)
env.pop('ConnectionStrings__Website', None)
checks = []
errors = []
log = open(OUT/'server.log', 'w', encoding='utf-8')
host = subprocess.Popen(['dotnet', str(ASSEMBLY)], cwd=WEB, env=env, stdout=log, stderr=log)

def check(condition, name):
    if not condition:
        raise AssertionError(name)
    checks.append(name)
    print('PASS:', name, flush=True)

def chunk(kind, value):
    return struct.pack('>I', len(value)) + kind + value + struct.pack('>I', zlib.crc32(kind+value) & 0xffffffff)

def fixture_png():
    width, height = 800, 600
    pixels = b''.join(b'\0'+bytes((187, 164, 130))*width for _ in range(height))
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR', struct.pack('>IIBBBBB',width,height,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(pixels))+chunk(b'IEND',b'')

def data_from_form(form):
    return form.evaluate('(form) => Object.fromEntries(new FormData(form).entries())')

try:
    for _ in range(120):
        if host.poll() is not None:
            raise RuntimeError((OUT/'server.log').read_text(encoding='utf-8'))
        try:
            urllib.request.urlopen(BASE+'/vi', timeout=1)
            break
        except Exception:
            time.sleep(.25)
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        context = browser.new_context(viewport={'width':1440, 'height':1000}, reduced_motion='reduce')
        page = context.new_page()
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('console',lambda message: errors.append(message.text) if message.type=='error' and ('Content Security Policy' in message.text or 'violates the following' in message.text) else None)
        response=page.goto(BASE+'/vi')
        check(response.status == 200 and 'Website đang được hoàn thiện' in page.inner_text('main'), 'Unpublished home stays private')
        response=page.goto(BASE+'/admin')
        check('/admin/account/login' in page.url, 'Anonymous admin redirected to login')
        page.locator('#Email').fill('acceptance@example.invalid')
        page.locator('#Password').fill(password)
        page.locator('button[type=submit],button.button').click()
        page.wait_for_url(BASE+'/admin')
        check(page.locator('h1').inner_text()=='Tổng quan','Identity login and dashboard')
        csrf_response=page.request.post(BASE+'/admin/content/hide/'+str(__import__('uuid').uuid4()),form={'version':'0'})
        check(csrf_response.status==400,f'CSRF required for mutations (HTTP {csrf_response.status})')

        # Upload image and edit metadata through the real media forms.
        page.goto(BASE+'/admin/media')
        page.locator('input[name=files]').set_input_files({'name':'acceptance-placeholder.png','mimeType':'image/png','buffer':fixture_png()})
        page.locator('.upload-zone button').click()
        check(page.locator('.media-card').count()==1,'Image upload creates reusable media')
        card=page.locator('.media-card').first
        image_id=card.locator('img').get_attribute('src').split('/')[2]
        card.locator('input[name=alt]').fill('Ảnh kiểm thử — không phải hình ảnh chính thức')
        card.locator('input[name=folder]').fill('Kiểm thử')
        card.locator('button',has_text='Lưu thông tin').click()
        check(page.locator('.media-card input[name=alt]').input_value().startswith('Ảnh kiểm thử'),'Media metadata saved')
        check(page.request.get(BASE+'/media/'+image_id).headers.get('content-type')=='image/webp','WebP generated')
        crop_form=page.locator('form[action*="/crop/"]').first
        page.request.post(BASE+crop_form.get_attribute('action'),form=data_from_form(crop_form));page.reload()
        check(page.locator('.media-card').count()==2,'Crop creates separate asset and preserves original')
        cropped=page.locator('.media-card').first
        cropped_id=cropped.locator('img').get_attribute('src').split('/')[2]
        token=page.locator('input[name=__RequestVerificationToken]').first.input_value()
        page.request.post(BASE+'/admin/media/delete/'+cropped_id,form={'__RequestVerificationToken':token});page.reload()
        check(page.locator('.media-card').count()==1,'Unreferenced cropped image can be deleted')

        # Publish all editable initialization drafts for screenshot fixtures only.
        home_id=None
        for lang in ['vi','en']:
            for module in ['home','pages','sectors','menus','settings']:
                page.goto(BASE+f'/admin/content?module={module}&language={lang}')
                links=page.locator('td a[href*="/admin/content/edit/"]').evaluate_all('(els)=>els.map(e=>e.getAttribute("href"))')
                for link in links:
                    page.goto(BASE+link)
                    if module=='home' and lang=='vi':
                        home_id=link.rsplit('/',1)[-1]
                        page.locator('#section-type').select_option('text')
                        page.locator('#add-section').click()
                        last=page.locator('.builder-block').last
                        last.locator('input').first.fill('Section kiểm thử')
                        before=page.locator('.builder-block').count()
                        last.locator('button',has_text='Nhân bản').click()
                        check(page.locator('.builder-block').count()==before+1,'Builder duplicates sections')
                        last=page.locator('.builder-block').last
                        last.locator('button[aria-label="Ẩn hoặc hiện section"]').click()
                        check(page.locator('.builder-block').last.get_attribute('class').endswith('section-hidden'),'Builder visibility toggle')
                        page.locator('.builder-block').last.locator('button[aria-label="Di chuyển lên"]').click()
                        check(json.loads(page.locator('#sections-json').input_value())[-2]['Visible'] is False,'Builder reorders sections')
                        first_id=page.locator('.builder-block').first.get_attribute('data-id')
                        page.locator('.builder-block').first.evaluate('(e)=>e.scrollIntoView({block:"center"})')
                        page.locator('.builder-block').first.locator('.drag-handle').drag_to(page.locator('.builder-block').nth(1).locator('summary'))
                        check(json.loads(page.locator('#sections-json').input_value())[1]['Id']==first_id,'Builder drag and drop changes order')
                        page.locator('.builder-block').nth(1).locator('.drag-handle').drag_to(page.locator('.builder-block').first.locator('summary'))
                        check(json.loads(page.locator('#sections-json').input_value())[0]['Id']==first_id,'Builder drag restores hero position')
                        page.locator('#Document_ImageId').select_option(image_id)
                        page.locator('#content-form .save-bar button').click()
                        check(page.locator('.alert-success').count()>0,'Builder draft saved')
                        check('Section kiểm thử' not in page.request.get(BASE+'/vi').text(),'Draft edits do not leak publicly')
                        preview=page.request.get(BASE+'/admin/preview/'+home_id)
                        check(preview.status==200 and preview.headers.get('x-robots-tag')=='noindex, nofollow','Draft preview requires authorization and excludes indexing')
                        page.locator('[data-preview-mobile]').click()
                        check(page.locator('#mobile-preview').evaluate('(e)=>e.open') and page.locator('#mobile-preview iframe').get_attribute('width')=='390','Builder mobile preview opens at 390px')
                        page.frame_locator('#mobile-preview iframe').locator('.preview-notice').wait_for(state='visible')
                        check(True,'Mobile preview renders authenticated draft inside iframe')
                        page.locator('[data-close-dialog]').click()
                    token=page.locator('#content-form input[name=__RequestVerificationToken]').input_value()
                    version=page.locator('#Version').input_value()
                    result=page.request.post(BASE+'/admin/content/publish/'+link.rsplit('/',1)[-1],form={'__RequestVerificationToken':token,'version':version})
                    check(result.status==200, f'Publish {lang}/{module}/{link.rsplit("/",1)[-1][:8]}')

        def create(module, slug, title, lang='vi', **extra):
            page.goto(BASE+f'/admin/content/edit?module={module}&language={lang}')
            form=data_from_form(page.locator('#content-form'))
            form.update({'Document.Title':title,'Slug':slug,'Document.Summary':'[Dữ liệu kiểm thử, không phải thông tin chính thức]','Document.Body':'<p>Nội dung kiểm thử có <strong>định dạng</strong>.</p>','Document.ImageId':image_id})
            form.update(extra)
            response=page.request.post(page.url,form=form)
            check(response.status==200 and '/edit/' in response.url,f'Create {module}/{slug}')
            page.goto(response.url)
            cid=page.locator('#Id').input_value()
            token=page.locator('#content-form input[name=__RequestVerificationToken]').input_value()
            version=page.locator('#Version').input_value()
            check(page.request.post(BASE+'/admin/content/publish/'+cid,form={'__RequestVerificationToken':token,'version':version}).status==200,f'Publish {module}/{slug}')
            return cid

        brand_id=create('brands','thuong-hieu-kiem-thu','[Mẫu kiểm thử] Thương hiệu',**{'Document.Location':'Địa điểm kiểm thử','Document.Address':'[Chờ địa chỉ]','Document.Website':'https://example.com'})
        news_id=create('news','tin-kiem-thu','[Mẫu kiểm thử] Tin tức',**{'Document.Category':'Hoạt động'})
        job_id=create('jobs','vi-tri-kiem-thu','[Mẫu kiểm thử] Vị trí tuyển dụng',**{'Document.Location':'Địa điểm kiểm thử','Document.Department':'Vận hành','Document.BrandId':brand_id})
        for n in range(9):
            create('news',f'tin-phan-trang-{n}',f'[Mẫu kiểm thử] Phân trang {n}',**{'Document.Category':'Hoạt động' if n==0 else 'Danh mục khác'})
        page.goto(BASE+'/vi/news?page=2')
        check(page.locator('.content-card').count()==1,'News pagination returns final page')
        page.goto(BASE+'/vi/news?category='+urllib.parse.quote('Hoạt động'))
        check(page.locator('.content-card').count()==2,'News category filter')
        page.goto(BASE+'/vi/brands?location='+urllib.parse.quote('Không tồn tại'))
        check(page.locator('.content-card').count()==0,'Brand location filter')
        page.goto(BASE+'/vi/jobs?department='+urllib.parse.quote('Không tồn tại'))
        check(page.locator('.content-card').count()==0,'Job department filter')
        template_types=['hero','text','image','split','video','stats','sectors','brands','gallery','timeline','news','jobs','cta','map','spacer']
        template_sections=[{'Id':str(__import__('uuid').uuid4()),'Type':kind,'Title':'[Kiểm thử] '+kind,'ImageId':image_id,'Images':[image_id],
                            'Entries':[{'Value':'2026','Label':'[Mục kiểm thử]','Text':'[Placeholder]'}]} for kind in template_types]
        template_id=create('pages','kiem-thu-template','[Mẫu kiểm thử] Tất cả section',**{'SectionsJson':json.dumps(template_sections)})
        page.goto(BASE+'/vi/pages/kiem-thu-template')
        check(all(page.locator('.block-'+kind).count()==1 for kind in template_types),'All 15 section templates render')
        check(page.request.get(BASE+'/vi/news?q=khongtontai').status==200,'Public search handles zero results')
        page.goto(BASE+'/vi/contact')
        page.locator('[name=Name]').fill('Ứng viên kiểm thử')
        page.locator('[name=Email]').fill('candidate@example.invalid')
        page.locator('[name=Message]').fill('Liên hệ kiểm thử')
        page.locator('[name=Consent]').check()
        page.locator('.public-form button').click()
        check(page.locator('[role=status]').count()>0,'Contact form persisted')
        page.goto(BASE+'/vi/jobs/vi-tri-kiem-thu')
        page.locator('[name=Name]').fill('Ứng viên kiểm thử')
        page.locator('[name=Email]').fill('candidate@example.invalid')
        page.locator('[name=Message]').fill('Hồ sơ kiểm thử')
        page.locator('[name=Consent]').check()
        page.locator('[name=Cv]').set_input_files({'name':'cv.pdf','mimeType':'application/pdf','buffer':b'%PDF-1.4\n%Isolated acceptance fixture\n%%EOF'})
        page.locator('.public-form button').click()
        check(page.locator('[role=status]').count()>0,'Application form and private CV persisted')
        page.goto(BASE+'/admin/inbox?kind=application')
        cv_link=page.locator('a[href*="/cv/"]').first.get_attribute('href')
        check(page.request.get(BASE+cv_link).status==200,'Authorized CV download')
        anonymous=browser.new_context()
        denied=anonymous.request.get(BASE+cv_link,max_redirects=0)
        check(denied.status==302,'Anonymous cannot download CV')
        anonymous.close()
        page.goto(BASE+'/admin/media')
        token=page.locator('input[name=__RequestVerificationToken]').first.input_value()
        page.request.post(BASE+'/admin/media/delete/'+image_id,form={'__RequestVerificationToken':token})
        page.reload()
        check(page.locator('.media-card').count()==1,'Referenced media deletion rejected')
        # Duplicate slug and malicious rich HTML through normal content actions.
        page.goto(BASE+'/admin/content/edit?module=news&language=vi')
        form=data_from_form(page.locator('#content-form'));form.update({'Document.Title':'Duplicate','Slug':'tin-kiem-thu'})
        duplicate=page.request.post(page.url,form=form)
        check('Slug đã được sử dụng' in html.unescape(duplicate.text()),'Duplicate slug rejected')
        page.goto(BASE+'/admin/content/edit/'+news_id)
        form=data_from_form(page.locator('#content-form'));form['Document.Body']='<p onclick="evil()">Safe</p><script>alert(1)</script>'
        page.request.post(page.url,form=form);page.reload()
        check('onclick' not in page.locator('#Document_Body').input_value() and '<script>' not in page.locator('#Document_Body').input_value(),'Server sanitizes editor HTML')

        # Editor must have explicit permissions; roles and claims are assigned through account UI.
        page.goto(BASE+'/admin/users/edit')
        token=page.locator('input[name=__RequestVerificationToken]').first.input_value()
        editor_password='Editor!9aA'+secrets.token_hex(12)
        response=page.request.post(page.url,form={'__RequestVerificationToken':token,'email':'editor@example.invalid','password':editor_password,'role':'Editor','active':'true'})
        check(response.status==200,'Create Editor through CMS')
        editor_id=response.url.rsplit('/',1)[-1]
        editor=browser.new_context();ep=editor.new_page();ep.goto(BASE+'/admin/account/login');ep.locator('#Email').fill('editor@example.invalid');ep.locator('#Password').fill(editor_password);ep.locator('button.button').click();ep.wait_for_url(BASE+'/admin')
        check(editor.request.get(BASE+'/admin/content?module=news',max_redirects=0).status==302,'Editor without grants denied content access')
        check(editor.request.get(BASE+'/admin/users',max_redirects=0).status==302,'Editor denied account administration')
        editor.close()
        page.goto(BASE+'/admin/users/edit/'+editor_id)
        page.locator('input[name=permissions][value="news.view"]').check()
        page.locator('input[name=permissions][value="news.edit"]').check()
        page.locator('button',has_text='Lưu tài khoản').click()
        granted=browser.new_context();gp=granted.new_page();gp.goto(BASE+'/admin/account/login');gp.locator('#Email').fill('editor@example.invalid');gp.locator('#Password').fill(editor_password);gp.locator('button.button').click();gp.wait_for_url(BASE+'/admin')
        check(granted.request.get(BASE+'/admin/content?module=news').status==200,'Explicit view grant allows Editor listing')
        gp.goto(BASE+'/admin/content/edit/'+news_id)
        token=gp.locator('#content-form input[name=__RequestVerificationToken]').input_value()
        version=gp.locator('#Version').input_value()
        check(granted.request.post(BASE+'/admin/content/publish/'+news_id,form={'__RequestVerificationToken':token,'version':version}).status==403,'Edit grant cannot publish')
        check(granted.request.get(BASE+'/admin/media',max_redirects=0).status==302,'Grant does not cross module boundary')
        granted.close()
        page.goto(BASE+'/en/contact')
        check(page.locator('label').first.inner_text().startswith('Full name'),'English contact form labels')
        page.goto(BASE+'/vi/pages/gioi-thieu')
        check(page.locator('.language-switch a').get_attribute('href')=='/en/pages/gioi-thieu','Language switch preserves corresponding page')
        # Restore a saved revision, hide, then archive a disposable content item.
        disposable=create('pages','kiem-thu-xoa','[Mẫu kiểm thử] Nội dung tạm')
        page.goto(BASE+'/admin/content/edit/'+disposable)
        editform=data_from_form(page.locator('#content-form'));editform['Document.Title']='[Mẫu kiểm thử] Đã sửa';editform['Slug']='kiem-thu-xoa-da-sua'
        page.request.post(page.url,form=editform);page.reload()
        restore=page.locator('form[action*="/restore/"]').last
        restore_data=data_from_form(restore)
        page.request.post(BASE+restore.get_attribute('action'),form=restore_data);page.reload()
        check(page.locator('#Document_Title').input_value()=='[Mẫu kiểm thử] Nội dung tạm','CMS restores historical draft')
        check(page.locator('#Slug').input_value()=='kiem-thu-xoa','CMS restores historical slug into draft')
        for operation in ['hide','delete']:
            page.goto(BASE+'/admin/content/edit/'+disposable)
            token=page.locator('#content-form input[name=__RequestVerificationToken]').input_value();version=page.locator('#Version').input_value()
            result=page.request.post(BASE+f'/admin/content/{operation}/'+disposable,form={'__RequestVerificationToken':token,'version':version})
            check(result.status==200,f'CMS {operation} mutation')
        check(page.request.get(BASE+'/vi/pages/kiem-thu-xoa').status==404,'Archived content no longer public')

        page.goto(BASE+'/admin/seo')
        token=page.locator('#admin-main input[name=__RequestVerificationToken]').first.input_value()
        page.request.post(BASE+'/admin/seo/save',form={'__RequestVerificationToken':token,'source':'/old-news-test','destination':'/vi/news/tin-kiem-thu'})
        redirect=page.request.get(BASE+'/old-news-test',max_redirects=0)
        check(redirect.status==301 and redirect.headers.get('location')=='/vi/news/tin-kiem-thu','Managed redirect 301 works for legacy URL')
        page.goto(BASE+'/admin/inbox?kind=contact')
        update=page.locator('form[action*="/edit/"]').first
        update_data=data_from_form(update);update_data.update({'status':'Hoàn tất','notes':'Ghi chú kiểm thử'})
        page.request.post(BASE+update.get_attribute('action'),form=update_data);page.reload()
        check(page.locator('textarea[name=notes]').first.input_value()=='Ghi chú kiểm thử','Inbox status and internal notes saved')

        routes={
            'home':'/vi','home-en':'/en','about':'/vi/pages/gioi-thieu','sectors':'/vi/sectors','sector-detail':'/vi/sectors/khach-san',
            'brands':'/vi/brands','brand-detail':'/vi/brands/thuong-hieu-kiem-thu','news':'/vi/news','news-detail':'/vi/news/tin-kiem-thu',
            'jobs':'/vi/jobs','job-detail':'/vi/jobs/vi-tri-kiem-thu','contact':'/vi/contact','privacy':'/vi/pages/chinh-sach-bao-mat',
            '404':'/vi/pages/not-found','login':'/admin/account/login','dashboard':'/admin','content':'/admin/content?module=news',
            'builder':'/admin/content/edit/'+home_id,'media':'/admin/media','applications':'/admin/inbox?kind=application','contacts':'/admin/inbox',
            'users':'/admin/users','user-edit':'/admin/users/edit','seo':'/admin/seo','audit':'/admin/audit','languages':'/admin/languages',
            'brands-en':'/en/brands','news-en':'/en/news','jobs-en':'/en/jobs','contact-en':'/en/contact',
            'all-sections':'/vi/pages/kiem-thu-template',
        }
        for width,height in [(1440,1000),(768,1024),(390,844)]:
            page.set_viewport_size({'width':width,'height':height})
            for name,route in routes.items():
                response=page.goto(BASE+route,wait_until='networkidle')
                check(response.status==(404 if name=='404' else 200),f'HTTP {name} {width}')
                overflow=page.evaluate('document.documentElement.scrollWidth > innerWidth + 1')
                check(not overflow,f'No horizontal overflow {name} {width}')
                page.screenshot(path=str(OUT/f'{name}-{width}.png'),full_page=True)
            if width==390:
                page.goto(BASE+'/vi');page.locator('.menu-toggle').click()
                check(page.locator('#primary-navigation').evaluate('(e)=>e.getBoundingClientRect().left>=0'),'Mobile drawer opens')
                page.screenshot(path=str(OUT/'mobile-drawer-390.png'),full_page=True)
        check('WEBSITE_DB' not in (OUT/'server.log').read_text(encoding='utf-8'),'Browser tests never accessed SQL database')
        check(not errors,'No browser JavaScript errors: '+str(errors))
        check(page.request.get(BASE+'/sitemap.xml').status==200,'Dynamic sitemap')
        check('Disallow: /admin' in page.request.get(BASE+'/robots.txt').text(),'Robots excludes CMS')
        page.goto(BASE+'/vi/contact')
        token=page.locator('.public-form input[name=__RequestVerificationToken]').input_value()
        for _ in range(4):
            limited=page.request.post(BASE+'/vi/contact',form={'__RequestVerificationToken':token,'Name':'Test','Email':'rate@example.invalid','Message':'Test','Consent':'true','Website':'spam'})
        check(limited.status==429,'Public submission rate limit enforced')
        page.goto(BASE+'/admin/account/login')
        token=page.locator('input[name=__RequestVerificationToken]').input_value()
        for _ in range(12):
            login_limit=page.request.post(BASE+'/admin/account/login',form={'__RequestVerificationToken':token,'Email':'unknown@example.invalid','Password':'Invalid!9aA'})
            if login_limit.status==429:break
        check(login_limit.status==429,'Login rate limit enforced')
        browser.close()
finally:
    host.terminate()
    try:host.wait(timeout=10)
    except subprocess.TimeoutExpired:host.kill()
    log.close()
    (OUT/'results.json').write_text(json.dumps({'passed':len(checks),'checks':checks,'javascriptErrors':errors},ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Completed {len(checks)} browser checks. Screenshots: {OUT}',flush=True)



