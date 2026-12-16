"""Exercise real Dashboard Razor/JS against the RAM-only preview (no HRM_DB)."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output = Path('artifacts/work-ui/analytics-ui')
output.mkdir(parents=True, exist_ok=True)
checks = []

def check(name, condition):
    if not condition:
        raise AssertionError(name)
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context(viewport={'width': 1440, 'height': 1000})
    page = context.new_page()
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto('http://localhost:5076/WorkManagement?datePreset=all')
    page.wait_for_function("typeof Chart !== 'undefined' && document.querySelector('canvas') && Chart.getChart(document.querySelector('canvas'))")
    check('Four management tabs', page.locator('[data-wa-tab]').count() == 4)
    check('Four default dashboard widgets', page.locator('.wa-widget').count() == 4)
    check('Default overview is active', page.locator('[data-wa-tab="overview"]').evaluate('(e)=>e.classList.contains("active")'))
    check('Fixture population includes outstanding and completed tasks', page.locator('.wa-data').evaluate('(e)=>JSON.parse(e.textContent).summary.total') == 32)
    page.screenshot(path=str(output / 'overview-desktop.png'), full_page=True)
    # Click the actual Chart.js element, allowing its handler to build the drilldown.
    page.evaluate("""() => {const chart=Chart.getChart(document.querySelector('[data-chart="status"]'));chart.options.onClick({},[{index:0,datasetIndex:0}],chart);} """)
    page.wait_for_selector('.wa-task-table')
    check('Status chart drills into filtered task list', 'statuses=' in page.url and page.locator('[data-wa-tab="all"].active').count() == 1)
    page.goto('http://localhost:5076/WorkManagement?tab=all&datePreset=all')
    page.locator('.wa-pagination a').last.click()
    page.wait_for_function("new URL(location.href).searchParams.get('page') === '2'")
    check('Second page retains date filter', 'datePreset=all' in page.url)
    page.goto('http://localhost:5076/WorkManagement?tab=all&datePreset=all')
    tree = page.locator('[data-wa-tree]').first
    tree.click()
    check('Tree fold updates accessible state', tree.get_attribute('aria-expanded') == 'false')
    page.locator('[data-wa-expand-all]').click()
    check('Expand all restores tree', tree.get_attribute('aria-expanded') == 'true')
    grip = page.locator('th[data-col="title"] .wa-resize')
    before = page.locator('col[data-col="title"]').evaluate('(e)=>parseInt(e.style.width)')
    with page.expect_response(lambda r: 'SaveDashboard' in r.url and r.request.method == 'POST') as saved:
        grip.focus()
        page.keyboard.press('ArrowRight')
    check('Keyboard column resize saves successfully', saved.value.status == 200)
    check('Keyboard column resize adds ten pixels', page.locator('col[data-col="title"]').evaluate('(e)=>parseInt(e.style.width)') == before + 10)
    page.locator('[data-bs-target="#waCustomize"]').click()
    page.wait_for_selector('#waCustomize.show')
    check('Default and resized column widths pass browser validation', page.locator('.wa-customize-form').evaluate('(form)=>form.checkValidity()'))
    page.locator('[data-widget-option="priority"] [data-enabled]').check()
    with page.expect_response(lambda r: 'SaveDashboard' in r.url and r.request.method == 'POST') as saved:
        page.locator('.wa-customize-form button[type="submit"], .wa-customize-form button.btn-danger').last.click()
    check('Widget configuration saves successfully', saved.value.status == 200)
    page.wait_for_selector('#waCustomize.show', state='hidden')
    page.locator('[data-wa-tab="overview"]').click()
    page.wait_for_selector('[data-widget="priority"]')
    check('New widget persists through tab navigation', page.locator('[data-chart="priority"]').count() == 1)
    page.reload()
    check('Dashboard preference survives reload', page.locator('[data-widget="priority"]').count() == 1)
    page.locator('[data-bs-target="#waCustomize"]').click()
    page.wait_for_selector('#waCustomize.show')
    page.locator('[data-wa-reset-layout]').click()
    page.wait_for_selector('#waCustomize.show', state='hidden')
    page.wait_for_function("document.querySelectorAll('.wa-widget').length===4")
    check('Reset restores four default widgets', page.locator('[data-widget="priority"]').count() == 0)
    conflict = page.evaluate("""async () => {
        const state=JSON.parse(document.querySelector('.wa-data').textContent);
        const data=new FormData();data.set('configuration',JSON.stringify(state.layout));data.set('rowVersion','stale');
        return (await fetch('/WorkManagement/SaveDashboard',{method:'POST',body:data})).status;
    }""")
    check('Stale dashboard version is rejected by fixture', conflict == 409)
    page.goto('http://localhost:5076/WorkManagement?tab=all&datePreset=all&observer=1')
    check('Observer scope banner shown', page.locator('[data-work-management-observer]').count() == 1)
    page.locator('.wm-open-detail').first.click()
    page.wait_for_selector('#wmDetailPanel:not([hidden]) .wm-detail')
    check('Observer opens shared detail panel', page.locator('#wmDetailBody .wm-detail').count() == 1)
    check('Observer detail has no business forms', page.locator('#wmDetailBody form').count() == 0)
    check('Observer detail links keep management route', page.locator('#wmDetailBody .wm-detail').get_attribute('data-detail-url').startswith('/WorkManagement/Details'))
    page.locator('#wmCloseDetail').click()
    page.wait_for_selector('#wmDetailPanel', state='hidden')
    check('Closing detail retains list filters', 'datePreset=all' in page.url)
    page.goto('http://localhost:5076/WorkManagement?tab=overview&datePreset=all&observer=1')
    page.set_viewport_size({'width': 390, 'height': 844})
    page.screenshot(path=str(output / 'overview-mobile.png'), full_page=True)
    check('Mobile dashboard has no document overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
    check('No JavaScript errors', not errors)
    (output / 'checks.json').write_text(json.dumps({'checks': checks, 'errors': errors}, ensure_ascii=False, indent=2), encoding='utf-8')
    browser.close()
print(f'PASS {len(checks)} Dashboard UI checks; RAM fixture only.')
