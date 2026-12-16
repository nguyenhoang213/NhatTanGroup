"""Verify progressive AJAX lists with real MVC/Identity on the authorized test SQL database."""
import json, os
from pathlib import Path
from playwright.sync_api import sync_playwright, expect
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ['WORK_ACCEPTANCE_URL'].rstrip('/');out=Path('artifacts/work-acceptance');checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS:',name,flush=True)
    (out/'ajax-browser.json').write_text(json.dumps({'checks':checks,'count':len(checks)},ensure_ascii=False,indent=2),encoding='utf-8')
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page(viewport={'width':1440,'height':1000});page.set_default_timeout(30000);errors=[]
    page.on('pageerror',lambda e:errors.append(str(e)));page.on('dialog',lambda d:d.accept())
    token=page.request.get(base+'/__fixture/token').json();page.request.post(base+'/Account/Login',form={'userName':'manager','password':os.environ['WORK_ACCEPTANCE_PASSWORD']},headers={'RequestVerificationToken':token})
    for route in ['CandidateApplicants','WorkRequests','AttendanceExplanation','AttendanceExplanation/Review','ApprovalInbox','ManagedAttendance','Notifications','WorkShift','CompanyHolidays','WorkManagement','WorkReports','MySchedule']:
        response=page.goto(base+'/'+route,wait_until='networkidle');check(route+' page and authorized AJAX region render',response.status==200 and page.locator('[data-ajax-region]').count()==1)
        region=page.locator('[data-ajax-region]');page.evaluate('window.__ajaxDocument=1')
        form=region.locator('form[method=get]').first
        if form.count():
            # Dispatch through normal form submission, preserving the page's validation and existing handlers.
            with page.expect_response(lambda r:r.request.method=='GET' and r.request.headers.get('x-list-refresh')=='1'):
                form.evaluate('(f)=>f.requestSubmit()')
            expect(region).not_to_have_attribute('aria-busy','true');check(route+' filter refresh keeps the document',page.evaluate('window.__ajaxDocument')==1 and region.locator('[data-ajax-list-error]').count()==0)
        if route=='MySchedule':
            previous=region.get_by_role('link',name='Kỳ trước',exact=True)
            with page.expect_response(lambda r:r.request.headers.get('x-list-refresh')=='1'):previous.click()
            expect(region).not_to_have_attribute('aria-busy','true');check('Personal calendar period changes via AJAX',page.evaluate('window.__ajaxDocument')==1)
    page.goto(base+'/ManagedAttendance',wait_until='networkidle');page.evaluate('window.__ajaxDocument=1');original=page.url
    region=page.locator('[data-ajax-region]');field=region.locator('[name=keyword]');field.fill('AJAX no match')
    with page.expect_response(lambda r:r.request.headers.get('x-list-refresh')=='1'):region.locator('form[method=get]').evaluate('(f)=>f.requestSubmit()')
    expect(region).not_to_have_attribute('aria-busy','true');expect(field).to_have_value('AJAX no match');check('Filter preserves focused input and empty result rendering',region.locator('tbody').inner_text().find('Không có')>=0)
    with page.expect_response(lambda r:r.request.headers.get('x-list-refresh')=='1'):page.go_back()
    expect(region).not_to_have_attribute('aria-busy','true');expect(field).to_have_value('');check('Back restores filters and data without full navigation',page.evaluate('window.__ajaxDocument')==1 and page.url==original)
    page.goto(base+'/Notifications?keyword=AJAX+notification+fixture',wait_until='networkidle');page.evaluate('window.__ajaxDocument=1');page.locator('details.notification-group').evaluate_all('(xs)=>xs.forEach(e=>e.open=true)');item=page.locator('.notification-list-item').filter(has_text='AJAX notification fixture').filter(has=page.get_by_role('button',name='Ghim',exact=True)).first
    (out/'ajax-notifications-debug.html').write_text(page.locator('[data-ajax-region]').inner_html(),encoding='utf-8')
    with page.expect_response(lambda r:r.request.method=='POST' and '/Notifications/Update' in r.url):item.get_by_role('button',name='Ghim',exact=True).click()
    expect(page.locator('[data-ajax-region]')).not_to_have_attribute('aria-busy','true');expect(page.locator('.notification-list-item').filter(has_text='AJAX notification fixture').first.get_by_role('button',name='Bỏ ghim',exact=True)).to_be_visible()
    check('Notification action sends submitter value and updates via AJAX',page.evaluate('window.__ajaxDocument')==1)
    page.set_viewport_size({'width':390,'height':844});page.screenshot(path=str(out/'ajax-notifications-mobile.png'));check('AJAX notifications do not overflow mobile viewport',page.evaluate('document.documentElement.scrollWidth<=window.innerWidth'))
    page.goto(base+'/ContractType',wait_until='networkidle');search=page.locator('#searchContractType');search.fill('AJAX-no-match');check('Contract type search uses its correct feature script',page.locator('#contractTypeTable tr:visible').count()==0)
    check('AJAX list flows have no JavaScript exceptions',not errors);browser.close()
