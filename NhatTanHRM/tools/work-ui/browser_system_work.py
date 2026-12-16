"""Real Razor/static JS with RAM fixture only; never opens HRM_DB."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
out=root/'artifacts/system-work-ui'
out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name)
    print('PASS '+name,flush=True)

with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900})
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto('http://localhost:5076/SystemWork/Index')
        check(f'{width}: no Personal workspace or personal role tabs',not page.locator('.wm-space-tabs').get_by_text('Cá nhân',exact=True).count() and not page.locator('.wm-role-tabs').count())
        check(f'{width}: projects outside membership are listed',page.locator('.wm-space-tabs').get_by_text('Nhà hàng',exact=True).count()==1)
        check(f'{width}: system issuer rendered in task table',page.locator('[data-column="creator"]').get_by_text('Hệ thống',exact=True).count()==1)
        page.goto('http://localhost:5076/SystemWork/Index?workspaceId=1')
        page.locator('.wm-create-open').click()
        form=page.locator('#workCreateForm')
        form.wait_for(state='visible')
        check(f'{width}: create uses the dedicated controller',form.get_attribute('action').startswith('/SystemWork/Create'))
        check(f'{width}: no duplicate employee search box',not form.locator('#employeeSearch').is_visible())
        issuer=form.locator('[name="IssuerEmployeeId"]').locator('..')
        check(f'{width}: issuer defaults to System',issuer.locator('.wm-people-value').inner_text().strip()=='Hệ thống')
        issuer.locator('.wm-people-trigger').click()
        issuer.locator('.wm-people-option').get_by_text('Đỗ Ngọc Anh (NV002)',exact=True).click()
        check(f'{width}: selected delegate remains real form data',form.evaluate('(f)=>new FormData(f).get("IssuerEmployeeId")')=='2')
        issuer.locator('.wm-people-trigger').click()
        issuer.locator('.wm-people-option').get_by_text('Hệ thống',exact=True).click()
        check(f'{width}: System submits empty employee instead of fake ID',form.evaluate('(f)=>new FormData(f).get("IssuerEmployeeId")')=='')
        check(f'{width}: recipients use shared-workspace endpoint','SystemWork/SearchEmployees' in form.locator('#employeeSearch').get_attribute('data-url'))
        assignee=form.locator('[name="AssignedToEmployeeId"]').locator('..')
        assignee.locator('.wm-people-trigger').click()
        lookup=assignee.locator('.wm-people-search')
        with page.expect_response(lambda r:'SearchEmployees' in r.url and 'q=unique' in r.url) as response:
            lookup.fill('unique')
        check(f'{width}: one search calls server with workspace',response.value.status==200 and 'workspaceId=1' in response.value.url)
        lookup.fill('');lookup.press('Escape')
        form.locator('[name="Title"]').fill('Phân công thử')
        form.locator('[name="AssignedToEmployeeId"]').select_option('1',force=True)
        page.evaluate('window.workPeoplePicker.refresh(document.querySelector("#workCreateForm"))')
        form.screenshot(path=str(out/f'create-{width}.png'))
        with page.expect_request(lambda r:r.method=='POST' and '/SystemWork/Create' in r.url) as request:
            form.locator('button[type="submit"]').click()
        check(f'{width}: AJAX sends CSRF and account-independent issuer','__RequestVerificationToken' in request.value.post_data and 'IssuerEmployeeId' in request.value.post_data and request.value.headers.get('x-work-ajax')=='1')
        page.wait_for_timeout(500)
        check(f'{width}: save closes modal after AJAX',not page.locator('#wmCreateModal').is_visible())
        page.goto('http://localhost:5076/SystemWork/Index?view=kanban')
        check(f'{width}: Kanban uses original work cards',page.locator('.wm-kanban-column').count()==7 and page.locator('.wm-kanban-card').count()>0)
        check(f'{width}: admin Kanban cannot submit ordinary employee status changes',page.locator('.wm-kanban-card[data-read-only="true"]').count()==page.locator('.wm-kanban-card').count())
        page.goto('http://localhost:5076/SystemWork/Index?view=calendar')
        check(f'{width}: original calendar view is available',page.locator('.wm-calendar-cell:not(.muted)').count()==31)
        page.goto('http://localhost:5076/SystemWork/Index?workspaceId=1')
        page.locator('.wm-open-detail').first.click()
        page.locator('#wmDetailBody .wm-detail-facts').wait_for(state='visible')
        check(f'{width}: System details do not require an employee navigation',page.locator('#wmDetailBody .wm-detail-facts').get_by_text('Hệ thống',exact=True).count()==1)
        page.screenshot(path=str(out/f'details-{width}.png'),full_page=True)
        check(f'{width}: no JavaScript exceptions',not errors)
        check(f'{width}: page fits viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; no HRM_DB opened.')
