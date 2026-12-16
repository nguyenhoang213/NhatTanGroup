"""Real Razor/JS with RAM-only workspace mutations; no HRM_DB or Production login."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
out=root/'artifacts/workspace-ajax'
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
        errors=[];posts=[]
        page.on('pageerror',lambda e:errors.append(str(e)))
        page.on('request',lambda r: posts.append(r) if r.method=='POST' and '/Workspaces/' in r.url else None)
        page.goto('http://localhost:5076/MyWork')
        page.evaluate('window.workspaceDocumentMarker=123')
        page.locator('[aria-label="Tạo không gian chung"]').click()
        page.locator('#workspaceModal input[name="Name"]').fill('FAIL')
        page.locator('#workspaceModal button[type="submit"]').click()
        page.wait_for_function('document.querySelector("#workspaceModal .ws-error")?.textContent.includes("Không thể tạo")')
        check(f'{width}: create failure preserves values',page.locator('#workspaceModal input[name="Name"]').input_value()=='FAIL')
        name=f'Không gian AJAX {width}'
        page.locator('#workspaceModal input[name="Name"]').fill(name)
        page.locator('#workspaceModal form').evaluate('(f)=>{f.requestSubmit();f.requestSubmit()}')
        page.wait_for_selector('#workspaceModal .ws-settings-shell')
        workspace_id=page.locator('#workspaceModal .ws-settings-shell').get_attribute('data-workspace-id')
        tab=page.locator(f'.ws-tab[data-workspace-id="{workspace_id}"]')
        check(f'{width}: created workspace tab appears without navigation',tab.count()==1 and name in tab.inner_text() and page.evaluate('workspaceDocumentMarker===123'))
        creates=[r for r in posts if r.url.endswith('/Workspaces/Create')]
        check(f'{width}: repeated submit sends only one successful create',len(creates)==2)
        check(f'{width}: create retains CSRF and RequestId',all('__RequestVerificationToken' in (r.post_data or '') and 'name="RequestId"' in (r.post_data or '') for r in creates))
        page.locator('#workspaceModal .btn-close').click()
        page.wait_for_timeout(350)
        before=len([r for r in posts if r.url.endswith('/Workspaces/SaveTabs')])
        tab.drag_to(page.locator('.ws-tab').first)
        page.wait_for_function('!document.querySelector("#workspaceModal").classList.contains("show")')
        page.wait_for_timeout(200)
        check(f'{width}: tab drag still saves after AJAX replacement',len([r for r in posts if r.url.endswith('/Workspaces/SaveTabs')])==before+1)
        page.goto(f'http://localhost:5076/MyWork?space=shared&workspaceId={workspace_id}')
        page.evaluate('window.workspaceDocumentMarker=456')
        page.locator('.ws-heading .ws-modal-open').click()
        page.wait_for_selector('#ws-settings-archive')
        page.once('dialog',lambda d:d.accept())
        page.route('**/Workspaces/Archive',lambda route:route.fulfill(status=409,content_type='text/plain',body='Dữ liệu đã thay đổi.'))
        page.locator('#ws-settings-archive button').click()
        page.wait_for_function('document.querySelector("#workspaceModal .ws-error")?.textContent.includes("Dữ liệu đã thay đổi")')
        check(f'{width}: stale archive leaves tab and actions intact',page.locator(f'.ws-tab[data-workspace-id="{workspace_id}"]').count()==1 and page.locator('.wm-heading .wm-create-open').count()==1)
        page.unroute('**/Workspaces/Archive')
        page.once('dialog',lambda d:d.accept())
        page.locator('#ws-settings-archive button').click()
        page.wait_for_function('(id)=>!document.querySelector(`.ws-tab[data-workspace-id="${id}"]`)',arg=workspace_id)
        check(f'{width}: archive refreshes heading and removes create action', 'Đã lưu trữ' in page.locator('.ws-heading').inner_text() and page.locator('.wm-heading .wm-create-open').count()==0)
        check(f'{width}: archive stays in current document',page.evaluate('workspaceDocumentMarker===456'))
        version=page.locator('.ws-settings-shell').get_attribute('data-version')
        check(f'{width}: aggregate versions agree after archive',page.locator('.wm-page').get_attribute('data-workspace-version')==version and page.locator('#ws-settings-archive input[name="rowVersion"]').input_value()==version)
        check(f'{width}: archive POST includes CSRF',all('__RequestVerificationToken' in (r.post_data or '') for r in posts if r.url.endswith('/Workspaces/Archive')))
        page.once('dialog',lambda d:d.accept())
        page.locator('#ws-settings-archive button').click()
        page.wait_for_selector(f'.ws-tab[data-workspace-id="{workspace_id}"]')
        check(f'{width}: restore reintroduces tab and create action',page.locator('.wm-heading .wm-create-open').count()==1 and 'Đã lưu trữ' not in page.locator('.ws-heading').inner_text())
        check(f'{width}: no JavaScript errors',not errors)
        page.screenshot(path=str(out/f'workspace-{width}.png'))
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; mutations were confined to the RAM-only UI fixture.')
