"""Read-only localhost dashboard checks. No business records or grants are written."""
import json
import os
import time
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
base = os.environ.get('EXECUTIVE_BASE_URL', 'http://localhost:5062')
output = Path('artifacts/work-ui/executive-dashboard')
output.mkdir(parents=True, exist_ok=True)
checks, timings = [], {}
def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context(viewport={'width':1440,'height':1000})
    page = context.new_page()
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    response = page.goto(base + '/ExecutiveDashboard')
    check('Anonymous dashboard redirects to login', '/Account/Login' in page.url)
    page.locator('[name=UserName],[name=userName]').fill(account['UserName'])
    page.locator('[name=Password],[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click()
    page.wait_for_url(lambda url:'/Account/Login' not in url)
    response = page.goto(base + '/ExecutiveDashboard')
    check('Executive dashboard renders real MVC view', response.status == 200 and page.locator('#executiveDashboard').count() == 1)
    state = page.locator('#edBootstrap').text_content()
    bootstrap = json.loads(state)
    check('Nine executive KPI cards', page.locator('[data-ed-metric]').count() == 9)
    blocks = {}
    for group in bootstrap['groups']:
        start = time.perf_counter()
        response = context.request.get(base + '/ExecutiveDashboard/Block', params={'group':group}, timeout=120000)
        timings[group] = round(time.perf_counter()-start,3)
        if response.status != 200:
            (output / (group+'-error.html')).write_text(response.text(), encoding='utf-8')
            print('BLOCK ERROR', group, response.status, flush=True)
        check(group + ' source queries execute successfully', response.status == 200)
        blocks[group] = response.json()
        check(group + ' response contains independently scoped data', blocks[group]['group'] == group)
    totals_path=Path('artifacts/executive-source-totals.json')
    if totals_path.exists():
        totals=json.loads(totals_path.read_text(encoding='utf-16'))
        actual={metric['key']:metric['value'] for block in blocks.values() for metric in block['metrics']}
        for key,value in totals.items():
            check(key+' KPI matches independent read-only SQL aggregate',int(actual[key])==value)
    missing=sum(int(item.get('value') or 0) for item in blocks['attendance']['items'])
    missing_alerts=sum(int(item.get('value') or 0) for item in blocks['alerts']['items'] if 'missingPunch' in (item.get('url') or ''))
    check('Monthly attendance and alert cohorts match across month boundary',missing==missing_alerts)
    years=context.request.get(base+'/ExecutiveDashboard/Block',params={'group':'attendance','from':'2026-01-01','to':'2026-12-31'},timeout=120000)
    check('Full year attendance query executes without duplicate-day SQL issues',years.status==200)
    page.wait_for_function("[...document.querySelectorAll('[data-ed-owner]')].every(x=>x.getAttribute('aria-busy')!=='true')", timeout=120000)
    check('All visible blocks finish loading', page.locator('.ed-failure').count() == 0)
    metrics=['employees','present','attendance','inProgress','overdue','onTime','payroll','requests','reports','expiring','dueSoon','overdueAll','pendingOld','devices','closing','payrollOpen','reportsOverdue','missingPunch']
    for metric in metrics:
        response=context.request.get(base+'/ExecutiveDashboard/Details',params={'metric':metric},timeout=120000)
        if response.status != 200:
            (output/(metric+'-detail-error.html')).write_text(response.text(),encoding='utf-8')
        check(metric+' drilldown executes without SQL errors',response.status==200)
    response=context.request.get(base+'/ExecutiveDashboard/Block',params={'group':'untrusted'},max_redirects=0)
    check('Unknown group denied',response.status in (400,403) or response.status==302 and '/Account/AccessDenied' in response.headers.get('location',''))
    response=context.request.get(base+'/ExecutiveDashboard/Block',params={'group':'payroll','branchId':-1})
    check('Invalid scope filter rejected',response.status==400)
    response=context.request.post(base+'/ExecutiveDashboard/SavePreference',form={'RowVersion':''})
    check('Preference save without CSRF rejected',response.status==400)
    page.evaluate("window.executiveMarker='same-document'")
    branches=bootstrap['branches']
    if branches:
        with page.expect_response(lambda r:'/ExecutiveDashboard/Block' in r.url and 'branchId=' in r.url,timeout=120000):
            page.locator('#edBranch').select_option(str(branches[0]['id']))
            page.locator('#edFilters button[type=submit]').click()
        page.wait_for_function("[...document.querySelectorAll('[data-ed-owner]')].every(x=>x.getAttribute('aria-busy')!=='true')",timeout=120000)
        check('Branch filtering uses AJAX without document reload',page.evaluate("window.executiveMarker==='same-document'") and 'branchId=' in page.url)
    page.locator('[data-ed-sort=employees]').click()
    check('Branch table supports accessible sorting',page.locator('[data-ed-sort=employees]').locator('..').get_attribute('aria-sort') in ('ascending','descending'))
    page.locator('[data-ed-metric=employees]').click()
    page.locator('#recordModal').wait_for(state='visible')
    check('KPI opens shared details modal',page.locator('#recordModal .modal-title').inner_text().strip()!='')
    page.locator('#recordModal .btn-close').click()
    page.locator('#recordModal').wait_for(state='hidden')
    page.locator('.modal-backdrop').wait_for(state='hidden')
    page.screenshot(path=str(output/'desktop.png'),full_page=True)
    for width in [390,768]:
        page.set_viewport_size({'width':width,'height':844})
        page.screenshot(path=str(output/(str(width)+'-mobile.png')),full_page=True)
        if page.evaluate('document.documentElement.scrollWidth>innerWidth+1'):
            print('OVERFLOW',page.evaluate("[...document.querySelectorAll('body *')].filter(e=>e.getBoundingClientRect().right>innerWidth+1).slice(0,20).map(e=>({tag:e.tagName,id:e.id,cls:e.className,right:e.getBoundingClientRect().right}))"),flush=True)
        check(str(width)+'px has no horizontal document overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    check('No JavaScript errors',not errors)
    browser.close()
(output/'results.json').write_text(json.dumps({'checks':checks,'seconds':timings},ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS',len(checks),'read-only executive checks; seconds:',timings)
