"""Schedule Razor/JS on the existing RAM-only HTTP fixture; no HRM_DB writes."""
import json, os, re
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
log=(root/'artifacts/schedule-copy-search-preview.txt').read_bytes()
base=re.search(r'SYNTHETIC_SCHEDULE_UI=(\S+)',log.decode('utf-16' if log.startswith(b'\xff\xfe') else 'utf-8-sig')).group(1)
out=root/'artifacts/schedule-copy-search';out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)

people=[dict(id=19,code='NV000019',name='Lê Trung Hiếu',branch='Văn phòng'),dict(id=20,code='NV000020',name='Vương Thị Toan',branch='Văn phòng'),dict(id=21,code='NV000021',name='Nguyễn Thị Huệ',branch='Nhà hàng')]
reviews=[dict(id=1,branchName='Văn phòng',status=1,count=1,actions=['submit','confirmDirect'],rowVersion='AQ==',changes=[]),
         dict(id=2,branchName='Văn phòng',status=2,count=1,step=1,actions=['approve'],rowVersion='AQ==',changes=[]),
         dict(id=3,branchName='Văn phòng',status=2,count=1,step=2,actions=['approve'],rowVersion='AQ==',changes=[])]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900})
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.add_init_script("sessionStorage.setItem('hrm-push-prompt-deferred','true')")
        page.route('**/WorkSchedule/CopyPeople',lambda r:r.fulfill(json=people))
        page.route(re.compile(r'/WorkSchedule/Grid(?:\?|$)'),lambda r:r.fulfill(json={'people':[dict(id=x['id'],code=x['code'],name=x['name'],branchId=1,branchName=x['branch'],isProbation=False) for x in people],'shifts':[],'schedules':[],'leaves':[],'overtime':[]}))
        page.route(re.compile(r'/WorkSchedule/Reviews(?:\?|$)'),lambda r:r.fulfill(json=reviews))
        page.route('**/WorkSchedule/ReviewAction',lambda r:r.fulfill(json={'message':'Đã kiểm tra nhãn trong RAM'}))
        page.goto(base+'/Account/Login')
        page.locator('[name="UserName" i]').fill('super');page.locator('[name="Password" i]').fill('SyntheticSystem123')
        page.locator('button[type=submit]').click();page.wait_for_url(lambda u:'/Account/Login' not in str(u))
        page.goto(base+'/WorkSchedule',wait_until='networkidle')
        rows=page.locator('.schedule-review-row')
        try: rows.first.wait_for(timeout=10000)
        except Exception:
            print('UI_ERRORS',errors,flush=True)
            print('STATUS',page.locator('#scheduleStatus').inner_text(),flush=True)
            raise
        check(f'{width}: draft has both requested approval labels',rows.nth(0).get_by_role('button',name='Duyệt cấp 1',exact=True).count()==1 and rows.nth(0).get_by_role('button',name='Duyệt cấp 2',exact=True).count()==1)
        check(f'{width}: pending approval reflects actual step',rows.nth(1).get_by_role('button',name='Duyệt cấp 1',exact=True).count()==1 and rows.nth(2).get_by_role('button',name='Duyệt cấp 2',exact=True).count()==1)
        with page.expect_request(lambda r:r.method=='POST' and '/ReviewAction' in r.url) as request:
            rows.nth(1).get_by_role('button',name='Duyệt cấp 1',exact=True).click()
        check(f'{width}: renamed approval retains action and CSRF',json.loads(request.value.post_data)['action']=='approve' and bool(request.value.headers.get('requestverificationtoken')))
        page.get_by_role('button',name='Thao tác khác',exact=True).click()
        page.locator('[data-operation="copy"]').click()
        form=page.locator('#scheduleForm');form.wait_for(state='visible')
        source=form.locator('[name=sourceEmployeeId]').locator('..')
        source.locator('.wm-people-trigger').click()
        source.locator('.wm-people-search').fill('le trung hieu')
        check(f'{width}: source supports accentless name search',source.locator('.wm-people-option').count()==1 and 'NV000019' in source.locator('.wm-people-option').inner_text())
        source.locator('.wm-people-option').click()
        check(f'{width}: source keeps original bound employee ID',form.locator('[name=sourceEmployeeId]').input_value()=='19')
        form.locator('[name=copyTarget]').select_option('person')
        target=form.locator('[name=targetEmployeeId]').locator('..')
        target.locator('.wm-people-trigger').click();target.locator('.wm-people-search').fill('NV000020')
        check(f'{width}: recipient supports employee code search',target.locator('.wm-people-option').count()==1 and 'Toan' in target.locator('.wm-people-option').inner_text())
        target.locator('.wm-people-option').click()
        check(f'{width}: recipient and source selections stay independent',form.evaluate('(f)=>[f.elements.sourceEmployeeId.value,f.elements.targetEmployeeId.value]')==['19','20'])
        target.locator('.wm-people-trigger').click();target.locator('.wm-people-search').fill('nha hang')
        check(f'{width}: branch is searchable without accents','Huệ' in target.locator('.wm-people-option').inner_text())
        target.locator('.wm-people-search').press('Escape')
        check(f'{width}: Escape closes search and retains choice',not target.locator('.wm-people-menu').is_visible() and form.locator('[name=targetEmployeeId]').input_value()=='20')
        form.locator('[name=copyTarget]').select_option('all')
        check(f'{width}: hidden recipient is disabled in all-employee mode',form.locator('[name=targetEmployeeId]').is_disabled() and not target.locator('.wm-people-trigger').is_visible())
        page.locator('#scheduleModal').get_by_role('button',name='Hủy',exact=True).click()
        page.get_by_role('button',name='Thao tác khác',exact=True).click()
        page.locator('[data-operation="copy"]').click()
        source.locator('.wm-people-trigger').click()
        check(f'{width}: reopening resets previous search and selection',source.locator('.wm-people-search').input_value()=='' and form.locator('[name=sourceEmployeeId]').input_value()=='')
        source.locator('.wm-people-search').fill('le trung hieu')
        page.screenshot(path=str(out/f'copy-{width}.png'),full_page=True)
        check(f'{width}: no horizontal overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        check(f'{width}: no JavaScript errors',not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; only RAM fixture and mocked lookups used.')
