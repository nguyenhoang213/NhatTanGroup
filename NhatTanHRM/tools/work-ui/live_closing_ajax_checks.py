"""Read-only Development browser checks for every attendance-closing filter."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
output = Path('artifacts/work-ui/closing-ajax-live')
output.mkdir(parents=True, exist_ok=True)
checks = []


def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width': 1440, 'height': 1000})
    errors, navigations = [], []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto('http://localhost:5058/Account/Login')
    page.locator('[name="UserName"], [name="userName"]').fill(account['UserName'])
    page.locator('[name="Password"], [name="password"]').fill(account['Password'])
    page.locator('button[type=submit]').click()
    page.wait_for_url(lambda url: '/Account/Login' not in url)
    page.goto('http://localhost:5058/AttendanceClosing')
    page.on('request', lambda request: navigations.append(request.url) if request.is_navigation_request() else None)
    page.evaluate("window.closingAjaxMarker='same-page';window.originalClosingModal=document.querySelector('#paDetailModal')")

    def change(name, value=None):
        control = page.locator('[data-closing-filter] [name="' + name + '"]')
        with page.expect_response(lambda response: '/AttendanceClosing?' in response.url and response.request.resource_type == 'fetch', timeout=30000) as waiting:
            if control.evaluate('element=>element.tagName') == 'SELECT':
                control.select_option(control.input_value() if value is None else value)
            elif value is None:
                control.dispatch_event('change')
            else:
                control.fill(value)
                if control.get_attribute('type') == 'number':
                    control.dispatch_event('change')
        page.wait_for_function("!document.querySelector('#attendanceClosing[aria-busy]')")
        check(name + ' sends AJAX without Apply or navigation', waiting.value.status == 200 and page.evaluate("window.closingAjaxMarker==='same-page'") and page.locator('[data-ajax-list-error]').count() == 0)

    original_month = page.locator('[name=month]').input_value()
    other_month = '11' if original_month != '11' else '12'
    change('month', other_month)
    check('Month response updates displayed period', page.locator('#attendanceClosing').get_attribute('data-month') == other_month)
    change('year')
    change('branchId')
    change('keyword', 'closing-ajax-no-matching-person')
    check('Keyword shows matching rows only and keeps focus', page.locator('[data-ac-person]:visible').count() == 0 and page.locator('[data-ac-keyword]').evaluate('input=>document.activeElement===input'))
    check('Keyword persists in URL', 'keyword=closing-ajax-no-matching-person' in page.url)
    change('anomaly', 'warning')
    change('departmentId')
    change('status', 'open')
    check('Other filters keep keyword and anomaly', page.locator('[data-ac-keyword]').input_value() == 'closing-ajax-no-matching-person' and page.locator('[data-ac-anomaly]').input_value() == 'warning')
    page.go_back()
    page.wait_for_function("!document.querySelector('#attendanceClosing[aria-busy]') && document.querySelector('[name=status]').value===''")
    check('Back restores filters with AJAX', page.locator('[data-ac-keyword]').input_value() == 'closing-ajax-no-matching-person' and page.evaluate("window.closingAjaxMarker==='same-page'"))
    change('keyword', '')
    change('anomaly', '')
    change('month', original_month)
    check('Modal instance stays available after filtering', page.evaluate("window.originalClosingModal===document.querySelector('#paDetailModal')"))
    check('No form search causes document navigation', not navigations)
    check('No summary-extra columns return', page.locator('[data-ac-totals],.ac-extra').count() == 0)
    page.screenshot(path=str(output / 'desktop.png'), full_page=True)
    before = page.locator('[data-ac-person]').count()
    page.route('**/AttendanceClosing?*', lambda route: route.fulfill(status=403, body='Denied'))
    with page.expect_response(lambda response: response.status == 403):
        page.locator('[data-closing-filter] button[type=submit]').click()
    page.wait_for_function("!document.querySelector('#attendanceClosing[aria-busy]')")
    check('403 keeps rows and reports authorization error', page.locator('[data-ac-person]').count() == before and page.locator('[data-ac-error]:visible').count() == 1)
    page.unroute('**/AttendanceClosing?*')
    response_html = page.request.get(page.url).text()
    held = []
    page.route('**/AttendanceClosing?*', lambda route: held.append(route))
    page.locator('[data-ac-keyword]').fill('slow-filter')
    page.wait_for_timeout(450)
    check('First search request is in flight', len(held) == 1)
    page.locator('[data-ac-keyword]').fill('newest-filter')
    page.wait_for_timeout(450)
    check('New search cancels and replaces the older request', len(held) == 2)
    held[1].fulfill(status=200, content_type='text/html', body=response_html)
    page.wait_for_function("!document.querySelector('#attendanceClosing[aria-busy]') && document.querySelector('[data-ac-keyword]').value==='newest-filter'")
    try:
        held[0].fulfill(status=200, content_type='text/html', body=response_html)
    except Exception:
        pass  # The browser may already have discarded the aborted request.
    check('Older response cannot overwrite latest search', page.locator('[data-ac-keyword]').input_value() == 'newest-filter' and 'keyword=newest-filter' in page.url)
    page.unroute('**/AttendanceClosing?*')
    page.set_viewport_size({'width': 390, 'height': 844})
    change('keyword', 'mobile-no-match')
    check('Mobile keeps page within viewport', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
    page.screenshot(path=str(output / 'mobile.png'), full_page=True)
    check('No JavaScript errors', not errors)
    browser.close()

(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'PASS {len(checks)} attendance-closing AJAX checks; no business POSTs')
