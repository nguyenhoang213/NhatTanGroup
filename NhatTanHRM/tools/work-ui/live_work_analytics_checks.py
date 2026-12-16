"""Read-only localhost checks using the existing administrator; no business POSTs."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
secrets = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))
account = secrets['AdminAccount']
output = Path('artifacts/work-ui/analytics-live')
output.mkdir(parents=True, exist_ok=True)
checks = []

def check(name, condition):
    if not condition:
        raise AssertionError(name)
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width': 1440, 'height': 1000})
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto('http://localhost:5058/Account/Login')
    page.locator('[name="UserName"], [name="userName"]').fill(account['UserName'])
    page.locator('[name="Password"], [name="password"]').fill(account['Password'])
    page.locator('button[type="submit"]').click()
    page.wait_for_url(lambda url: '/Account/Login' not in url)
    for tab in ['overview', 'all', 'groups', 'employees']:
        response = page.goto('http://localhost:5058/WorkManagement?tab=' + tab + '&datePreset=all')
        check('Admin may read ' + tab, response.status == 200 and '/Account/AccessDenied' not in page.url)
        check('Observer scope explained ' + tab, page.locator('[data-work-management-observer]').count() == 1)
        check('Private response ' + tab, 'no-store' in response.headers.get('cache-control', ''))
        check('Observer has no export link ' + tab, page.locator('a[href*="/WorkManagement/Export"]').count() == 0)
        check('Four tabs retained ' + tab, page.locator('[data-wa-tab]').count() == 4)
    for route in ['/AuthorizationV2/Roles', '/AuthorizationV2/Accounts', '/AuthorizationV2/Defaults', '/AuthorizationV2/CreateRole', '/AuthorizationV2/Sidebar']:
        response = page.goto('http://localhost:5058' + route)
        check('Authorization page readable ' + route, response.status == 200 and '/Account/AccessDenied' not in page.url)
        check('Visible authorization labels omit V2 ' + route, ' V2' not in page.locator('body').inner_text())
    page.goto('http://localhost:5058/WorkManagement')
    page.screenshot(path=str(output / 'admin-desktop.png'), full_page=True)
    page.set_viewport_size({'width': 390, 'height': 844})
    page.screenshot(path=str(output / 'admin-mobile.png'), full_page=True)
    check('Mobile observer dashboard has no document overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
    check('No live JavaScript errors', not errors)
    (output / 'checks.json').write_text(json.dumps({'checks': checks, 'errors': errors}, indent=2), encoding='utf-8')
    browser.close()
print(f'PASS {len(checks)} live Dashboard/authorization checks; no business POSTs.')
