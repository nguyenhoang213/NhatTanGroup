"""Read-only UI checks against Development; never save passwords or business data."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
output = Path('artifacts/work-ui/account-ajax-live')
output.mkdir(parents=True, exist_ok=True)
checks = []


def check(name, result):
    assert result, name
    checks.append(name)
    print('PASS ' + name, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width': 1440, 'height': 1000})
    errors = []
    page.on('pageerror', lambda error: errors.append({'url': page.url, 'error': str(error), 'stack': error.stack}))
    page.goto('http://localhost:5058/Account/Login')
    page.locator('[name="UserName"], [name="userName"]').fill(account['UserName'])
    page.locator('[name="Password"], [name="password"]').fill(account['Password'])
    page.locator('button[type=submit]').click()
    page.wait_for_url(lambda url: '/Account/Login' not in url)
    for route, field in [('CandidateApplicants/Create', '[name=FullName]'), ('EmployeeContract/Create', '[name="Contract.EmployeeID"]')]:
        response = page.goto('http://localhost:5058/' + route)
        check(route + ' form is visible', response.status == 200 and page.locator(field).is_visible())
        form = page.locator(field).locator('xpath=ancestor::form')
        check(route + ' retains POST, CSRF, upload', form.get_attribute('method') == 'post' and form.get_attribute('enctype') == 'multipart/form-data' and form.locator('[name=__RequestVerificationToken]').count() > 0)
        page.screenshot(path=str(output / (route.replace('/', '-') + '.png')), full_page=True)
    page.goto('http://localhost:5058/AuthorizationV2/Roles')
    rows = page.locator('tbody tr')
    check('Role information next to matrix on every row', rows.count() > 0 and all(row.locator('a[href*="/RoleDetails/"]').count() == 1 and row.locator('a[href*="/Role/"]').count() == 1 for row in rows.all()))
    for route in ['Branch', 'Department', 'Position', 'ContractType', 'AccountManagement', 'Employee', 'EmployeeContract', 'CandidateApplicants', 'AuthorizationV2/Roles', 'Attendance/Events', 'Attendance/Mappings', 'EmployeeAddress', 'LeaveManagement/Balances', 'MyPayslips', 'PayrollOverview', 'PayrollReports', 'PayrollPayments', 'SalarySettings', 'WorkRequests/OvertimeReport']:
        response = page.goto('http://localhost:5058/' + route)
        if route == 'MyPayslips':
            check('Unlinked administrator cannot access employee payslips', response.status == 403 or '/Account/AccessDenied' in page.url)
            continue
        check(route + ' opens', response.status == 200 and '/Account/AccessDenied' not in page.url)
        region = page.locator('[data-ajax-region]').first
        form = region.locator('form[method=get][data-ajax-auto]').first
        check(route + ' has AJAX filter', form.count() == 1)
        page.evaluate("window.ajaxPageMarker='unchanged'")
        text = form.locator('input:not([type]),input[type=text],input[type=search]').first
        with page.expect_response(lambda response: response.request.headers.get('x-list-refresh') == '1', timeout=20000) as waiting:
            if text.count():
                text.fill('ajax-check-no-matching-record')
            else:
                control = form.locator('select,input[type=date],input[type=number],input[type=month]').first
                control.dispatch_event('change')
        fetched = waiting.value
        page.wait_for_function("!document.querySelector('[data-ajax-region][aria-busy]')")
        if page.locator('[data-ajax-list-error]').count():
            print('AJAX diagnostic:', route, fetched.status, page.locator('[data-ajax-list-error]').inner_text(), flush=True)
        check(route + ' filters without navigation', fetched.status == 200 and fetched.request.resource_type == 'fetch' and page.evaluate("window.ajaxPageMarker==='unchanged'") and page.locator('[data-ajax-list-error]').count() == 0)
    page.goto('http://localhost:5058/Payroll')
    page.evaluate("window.ajaxPageMarker='payroll'")
    with page.expect_response(lambda response: response.request.headers.get('x-list-refresh') == '1', timeout=20000) as waiting:
        page.locator('#payroll-search').fill('ajax-check-no-matching-record')
    page.wait_for_function("!document.querySelector('[data-ajax-region][aria-busy]')")
    check('Payroll external employee search uses AJAX and keeps page', waiting.value.status == 200 and 'search=ajax-check' in page.url and page.evaluate("window.ajaxPageMarker==='payroll'"))
    page.goto('http://localhost:5058/Notifications')
    check('Notifications show individual articles or the valid empty state with no dropdown groups', page.locator('.notification-center .notification-group,.notification-center details').count() == 0 and (page.locator('.notification-list-item').count() > 0 or 'Không tìm thấy thông báo phù hợp.' in page.locator('.notification-center').last.inner_text()))
    page.screenshot(path=str(output / 'notifications-desktop.png'), full_page=True)
    page.goto('http://localhost:5058/AttendanceClosing')
    check('Closing removes extra summary columns and toggle', page.locator('[data-ac-totals],.ac-extra').count() == 0 and page.locator('#attendanceClosing').count() == 1)
    page.goto('http://localhost:5058/Account/ChangePassword')
    check('SuperAdmin can change own password', page.locator('[name=CurrentPassword]').is_visible())
    page.goto('http://localhost:5058/AccountManagement')
    check('Account list has no standalone reset action', page.locator('a[href*="ResetPassword"]').count() == 0)
    target = next((row.locator('a[href*="/Edit/"]').first.get_attribute('href') for row in page.locator('tbody tr').all() if 'SuperAdmin' not in row.inner_text() and row.locator('a[href*="/Edit/"]').count()), None)
    check('Existing non-protected account available for read-only form check', target is not None)
    page.goto('http://localhost:5058' + target)
    reset = page.locator('a[href*="ResetPassword"]')
    check('Reset action inside Edit account', reset.is_visible())
    reset.click()
    page.locator('#recordModal [name=Reason]').wait_for(state='visible')
    check('Reset form requires reason and concurrency token', page.locator('[name=Reason]').is_visible() and bool(page.locator('[name=ConcurrencyStamp]').input_value()) and page.locator('[name=NewPassword]').get_attribute('type') == 'password')
    check('Reset form does not expose a reset token or password hash', page.locator('[name=token],[name=PasswordHash]').count() == 0)
    page.screenshot(path=str(output / 'reset-password-desktop.png'), full_page=True)
    page.set_viewport_size({'width': 390, 'height': 844})
    for route in ['Notifications', 'AuthorizationV2/Roles', 'SalarySettings', 'Account/ChangePassword']:
        page.goto('http://localhost:5058/' + route)
        check(route + ' mobile has no horizontal page overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        page.screenshot(path=str(output / (route.replace('/', '-') + '-mobile.png')), full_page=True)
    if errors:
        print(json.dumps(errors, ensure_ascii=False, indent=2), flush=True)
    check('No JavaScript errors', not errors)
    browser.close()

(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'PASS {len(checks)} read-only localhost checks')
