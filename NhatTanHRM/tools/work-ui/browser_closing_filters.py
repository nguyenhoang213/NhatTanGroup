"""Real Razor/JS interactions on the RAM-only localhost preview; never uses SQL."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
out = Path('artifacts/work-acceptance')
out.mkdir(parents=True, exist_ok=True)
checks = []

def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS', name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width, height in [(1366, 900), (390, 844)]:
        page = browser.new_page(viewport={'width': width, 'height': height})
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.goto('http://localhost:5076/AttendanceClosing')
        rows = page.locator('#attendanceClosing [data-ac-person]')
        visible = page.locator('#attendanceClosing [data-ac-person]:visible')
        keyword = page.locator('[data-ac-keyword]')
        department = page.locator('[data-ac-department]')
        anomaly = page.locator('[data-ac-anomaly]')
        def update_filter(control, value):
            with page.expect_response(lambda response: '/AttendanceClosing?' in response.url and response.request.resource_type == 'fetch'):
                if control.evaluate('node => node.tagName') == 'SELECT':
                    control.select_option(value)
                else:
                    control.fill(value)
            page.wait_for_function("!document.querySelector('#attendanceClosing[aria-busy]')")
        check(f'{width}: real Razor contains four fixture employees', rows.count() == 4)
        update_filter(keyword, 'dang anh')
        check(f'{width}: unaccented name matches Vietnamese Đ and accents', visible.count() == 1 and 'Đặng Ánh' in visible.inner_text())
        update_filter(keyword, 'nv002')
        check(f'{width}: employee code is case insensitive', visible.count() == 1 and 'Nguyễn Bình' in visible.inner_text())
        update_filter(keyword, '')
        update_filter(department, '10')
        check(f'{width}: department uses snapshot metadata', visible.count() == 2)
        update_filter(anomaly, 'blocking')
        check(f'{width}: department and anomaly combine', visible.count() == 1 and 'Đặng Ánh' in visible.inner_text())
        page.locator('[data-ac-select-all]').check()
        check(f'{width}: select all selects only visible employees', page.locator('[data-ac-employee]:checked').count() == 1)
        update_filter(keyword, 'absent')
        check(f'{width}: hidden selection is cleared', visible.count() == 0 and page.locator('[data-ac-employee]:checked').count() == 0)
        check(f'{width}: empty result count is announced', page.locator('[data-ac-visible]').inner_text() == 'Hiển thị 0/4 nhân viên')
        update_filter(keyword, '')
        update_filter(department, '')
        update_filter(anomaly, 'warning')
        check(f'{width}: warnings distinguished from blocking issues', visible.count() == 1 and 'Nguyễn Bình' in visible.inner_text())
        update_filter(anomaly, 'clear')
        check(f'{width}: clear filter excludes warnings and blocking issues', visible.count() == 2)
        update_filter(anomaly, '')
        update_filter(department, 'unknown')
        check(f'{width}: older snapshot without department remains filterable', visible.count() == 1 and 'Lê Dũng' in visible.inner_text())
        check(f'{width}: filters do not remove full-branch validation issues', page.locator('.ac-issues li').count() == 2)
        page.locator('[data-ac-action=Submit]').click()
        page.locator('#paDetailModal').wait_for(state='visible')
        check(f'{width}: submit shows every branch issue despite filter', page.locator('#paDetailBody .ac-issues li').count() == 2)
        page.locator('#paDetailModal .modal-header [data-bs-dismiss]').click()
        page.locator('#paDetailModal').wait_for(state='hidden')
        update_filter(department, '')
        with page.expect_response(lambda r: '/AttendanceClosing?' in r.url and r.request.headers.get('x-requested-with') == 'XMLHttpRequest'):
            page.locator('[data-closing-filter] button[type=submit]').click()
        page.wait_for_function("document.querySelector('[data-ac-visible]').textContent === 'Hiển thị 4/4 nhân viên'")
        update_filter(page.locator('[data-ac-keyword]'), 'tran chau')
        check(f'{width}: filters work after AJAX replaces page', page.locator('[data-ac-person]:visible').count() == 1)
        def corrected_cell(employee_id, day):
            return page.locator(f'[data-ac-person] [data-employee="{employee_id}"][data-ac-day="2026-11-{day:02d}"]').evaluate('(e)=>e.closest("td").classList.contains("ac-corrected")')
        check(f'{width}: full corrected day is blue with edit icon', corrected_cell(3, 1) and page.locator('[data-employee="3"][data-ac-day="2026-11-01"] .bi-pencil-square').count() == 1)
        tooltip = page.locator('[data-employee="3"][data-ac-day="2026-11-01"]').get_attribute('title')
        check(f'{width}: tooltip shows lines and the actual explanation reason', tooltip.startswith('Số công: 1\nGiờ vào: 08:00\nGiờ ra: 17:00 (Quên chấm công)') and '(giải trình)' not in tooltip)
        check(f'{width}: ordinary full day keeps normal color', not corrected_cell(3, 2))
        check(f'{width}: partial corrected day is not marked full', not corrected_cell(3, 3))
        check(f'{width}: unresolved issue takes precedence over correction color', not corrected_cell(1, 1))
        deferred = []
        def day_response(route):
            if 'day=2026-11-01' in route.request.url:
                deferred.append(route)
            else:
                route.fulfill(status=200, content_type='text/html', body='<p data-test-day="second">Chi tiết ngày thứ hai</p>')
        page.route('**/AttendanceClosing/Day?*', day_response)
        with page.expect_request(lambda request: '/Day?' in request.url and 'day=2026-11-01' in request.url):
            page.evaluate("document.querySelector('[data-ac-day=\"2026-11-01\"][data-employee=\"3\"]').click()")
        page.evaluate("document.querySelector('[data-ac-day=\"2026-11-02\"][data-employee=\"3\"]').click()")
        page.locator('[data-test-day=second]').wait_for()
        for route in deferred:
            route.fulfill(status=200, content_type='text/html', body='<p data-test-day="first">Chi tiết ngày cũ</p>')
        page.wait_for_timeout(100)
        check(f'{width}: slow previous day cannot overwrite newer modal', page.locator('[data-test-day=second]').count() == 1 and page.locator('[data-test-day=first]').count() == 0)
        page.locator('#paDetailModal .modal-header [data-bs-dismiss]').click()
        page.locator('#paDetailModal').wait_for(state='hidden')
        check(f'{width}: page has no outer horizontal overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        check(f'{width}: no JavaScript errors', not errors)
        page.locator('.modal-backdrop').wait_for(state='detached')
        page.screenshot(path=str(out / f'attendance-closing-filters-{width}.png'), full_page=True)
        page.route('**/AttendanceClosing?*', lambda route: route.abort('failed'))
        page.locator('[data-closing-filter] button[type=submit]').click()
        page.locator('[data-ac-error]').filter(has_text='Không thể kết nối máy chủ').wait_for(state='visible')
        check(f'{width}: failed fetch shows a Vietnamese connection message', 'Failed to fetch' not in page.locator('[data-ac-error]').inner_text())
        page.unroute('**/AttendanceClosing?*')
        page.route('**/AttendanceClosing?*', lambda route: route.fulfill(status=302, headers={'location': '/Account/Login'}))
        page.locator('[data-closing-filter] button[type=submit]').click()
        page.locator('[data-ac-error]').filter(has_text='Phiên đăng nhập đã hết hạn').wait_for(state='visible')
        check(f'{width}: expired session shows login guidance', page.locator('#attendanceClosing').count() == 1)
        page.close()
    browser.close()

(out / 'attendance-closing-filters.json').write_text(json.dumps({'fixture': 'RAM only; no database', 'checks': checks, 'count': len(checks)}, ensure_ascii=False, indent=2), encoding='utf-8')
