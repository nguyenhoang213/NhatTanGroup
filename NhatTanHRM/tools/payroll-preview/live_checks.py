"""Read-only checks of the actual localhost MVC app; never creates payroll fixtures in HRM_DB."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
secrets = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))
account = secrets['AdminAccount']
base = 'http://localhost:5058'
output = Path('artifacts/payroll-live')
output.mkdir(parents=True, exist_ok=True)
checks = []

def check(name, condition):
    if not condition:
        raise AssertionError(name)
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context(viewport={'width': 1440, 'height': 1000}, ignore_https_errors=True)
    page = context.new_page()
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(base + '/Account/Login')
    page.locator('[name="UserName"], [name="userName"]').fill(account['UserName'])
    page.locator('[name="Password"], [name="password"]').fill(account['Password'])
    page.locator('button[type="submit"]').click()
    page.wait_for_url(lambda url: '/Account/Login' not in url)
    check('existing account authenticated', '/Account/Login' not in page.url)
    routes = ['/PayrollOverview', '/Payroll', '/SalarySettings', '/PayrollTemplates', '/PayrollComponents', '/PayrollPayments', '/PayrollReports']
    for route in routes + ['/PayrollTemplates/Edit']:
        response = page.goto(base + route)
        check('actual MVC page ' + route, response.status == 200 and '/Account/AccessDenied' not in page.url and '/Home/Error' not in page.url)
        check('private cache policy ' + route, 'no-store' in response.headers.get('cache-control', ''))
        page.screenshot(path=str(output / (route.strip('/').replace('/', '-') + '-desktop.png')), full_page=True)
    for route in routes:
        check('sidebar link ' + route, page.locator('#sidebar a').evaluate_all('(links, route) => links.some(a => new URL(a.href).pathname.toLowerCase() === route.toLowerCase())', route))
    page.goto(base + '/SalarySettings')
    details = page.locator('.salary-detail')
    if details.count():
        details.first.click()
        page.locator('#salary-form').wait_for()
        check('salary modal loaded from SQL', page.locator('#salary-form').is_visible())
    for route in routes:
        page.set_viewport_size({'width': 390, 'height': 844})
        response = page.goto(base + route)
        check('mobile MVC page ' + route, response.status == 200 and '/Account/AccessDenied' not in page.url)
        check('mobile document width ' + route, page.evaluate('document.documentElement.scrollWidth <= innerWidth + 2'))
        page.screenshot(path=str(output / (route.strip('/') + '-mobile.png')), full_page=True)
    response = context.request.post(base + '/PayrollComponents/Save', data={})
    check('mutation rejects missing CSRF', response.status == 400)
    page.goto(base + '/MyPayslips')
    check('unlinked account cannot impersonate an employee payslip', '/Account/AccessDenied' in page.url)
    check('no browser JavaScript exceptions', not errors)
    anonymous = browser.new_context()
    for route in routes + ['/MyPayslips']:
        response = anonymous.request.get(base + route)
        check('anonymous login boundary ' + route, '/Account/Login' in response.url)
    browser.close()

(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(str(len(checks)) + ' live checks passed; no payroll business POST accepted.')
