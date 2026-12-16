"""Actual MVC/Identity/SQL closing UI; connection and password stay in the host environment."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base = os.environ['AC_URL'].rstrip('/')
branch = os.environ['AC_BRANCH']
employee = os.environ['AC_EMPLOYEE']
out = Path('artifacts/work-acceptance')
checks = []

def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS browser:', name, flush=True)
    (out / 'attendance-closing-browser.json').write_text(json.dumps({'checks': checks, 'count': len(checks)}, ensure_ascii=False, indent=2), encoding='utf-8')

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width, height in [(1366, 900), (390, 844)]:
        context = browser.new_context(viewport={'width': width, 'height': height}, service_workers='allow')
        page = context.new_page()
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.goto(base + '/Account/Login')
        page.locator('input[name=userName]').fill(os.environ['AC_USER'])
        page.locator('input[name=password]').fill(os.environ['AC_PASSWORD'])
        page.locator('button[type=submit]').click()
        page.wait_for_url(base + '/')
        response = page.goto(base + f'/AttendanceClosing?year=2026&month=11&branchId={branch}')
        check(f'{width}: real closing page renders', response.status == 200)
        group = page.locator(f'#attendanceClosing [data-closing-branch="{branch}"]')
        check(f'{width}: correct closed state and two-level outcome', group.get_attribute('data-state') == '5' and group.locator('[data-ac-action=Submit]').count() == 0)
        check(f'{width}: month contains 30 calendar days', group.locator('thead .ac-date').count() == 30)
        grid = group.locator('.ac-grid')
        before = group.locator('tbody .ac-person').first.bounding_box()
        grid.evaluate('(e)=>e.scrollLeft=500')
        after = group.locator('tbody .ac-person').first.bounding_box()
        check(f'{width}: employee column remains fixed', abs(before['x'] - after['x']) < 2)
        check(f'{width}: page has no outer horizontal overflow', page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        grid.evaluate('(e)=>e.scrollLeft=0')
        day = group.locator(f'[data-ac-day="2026-11-02"][data-employee="{employee}"]').first
        day.click()
        modal = page.locator('#paDetailModal')
        modal.wait_for(state='visible')
        body = page.locator('#paDetailBody')
        check(f'{width}: same shared snapshot day modal', 'snapshot' in body.inner_text() and body.locator('.pa-detail-date').count() == 1)
        check(f'{width}: closed detail has no adjustment form', body.locator('[data-ac-confirm]').count() == 0)
        check(f'{width}: original punch evidence remains available', body.locator('[data-attendance-event-id]').count() >= 2)
        page.wait_for_timeout(350)
        page.screenshot(path=str(out / f'attendance-closing-day-{width}.png'))
        modal.locator('.modal-header [data-bs-dismiss]').click()
        modal.wait_for(state='hidden')
        group.locator('[data-ac-get=History]').click()
        page.locator('[data-closing-history]').wait_for()
        check(f'{width}: multiple preserved historical versions', body.locator('[data-ac-version]').count() >= 2)
        body.locator('[data-ac-version]').last.click()
        body.locator('[data-view-version]').wait_for()
        check(f'{width}: historical board is immutable', body.locator('[data-ac-action]').count() == 0)
        body.locator(f'[data-ac-day="2026-11-02"][data-employee="{employee}"]').first.click()
        page.locator('#paDetailBody .pa-detail-date').wait_for()
        check(f'{width}: old version day opens inside same modal', page.locator('.modal.show').count() == 1 and 'snapshot' in body.inner_text())
        modal.locator('.modal-header [data-bs-dismiss]').click()
        modal.wait_for(state='hidden')
        navigations = []
        page.on('request', lambda request: navigations.append(request.url) if request.is_navigation_request() else None)
        page.locator('[data-closing-filter] button[type=submit]').click()
        page.wait_for_timeout(700)
        check(f'{width}: filters update through AJAX', len(navigations) == 0 and page.locator('#attendanceClosing').count() == 1)
        check(f'{width}: no JavaScript errors', not errors)
        page.screenshot(path=str(out / f'attendance-closing-board-{width}.png'), full_page=True)
        context.close()
    browser.close()
