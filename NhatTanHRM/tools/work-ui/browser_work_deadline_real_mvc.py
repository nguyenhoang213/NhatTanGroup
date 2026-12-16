"""Deadline dialog regression using real MVC and production TagHelpers, RAM only."""
import os, re
from pathlib import Path
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[2]
log = (root / 'artifacts/work-deadline-real-mvc-host.txt').read_bytes()
base = re.search(r'SYNTHETIC_SCHEDULE_UI=(\S+)', log.decode('utf-16' if log.startswith(b'\xff\xfe') else 'utf-8-sig')).group(1)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width in (1366, 390):
        page = browser.new_page(viewport={'width': width, 'height': 900})
        errors = []
        page.on('pageerror', lambda e: errors.append(str(e)))
        page.add_init_script("sessionStorage.setItem('hrm-push-prompt-deferred','true')")
        page.goto(base + '/Account/Login')
        page.locator('[name=UserName i]').fill('hr')
        page.locator('[name=Password i]').fill('SyntheticSystem123')
        page.locator('button[type=submit]').click()
        page.wait_for_url(lambda u: '/Account/Login' not in str(u))
        response = page.goto(base + '/MyWork?datePreset=all', wait_until='networkidle')
        assert response.status == 200, (response.status, page.content()[:1000])
        form = page.locator('#wmDeadlineForm')
        assert form.count() == 1, 'Production TagHelpers must retain the dynamic deadline form'
        assert form.get_attribute('action') == '/MyWork/SetDeadline'
        assert form.locator('[name=__RequestVerificationToken]').input_value()
        trigger = page.locator('.wm-deadline-edit[data-task-id="9001"]')
        trigger.click()
        form.wait_for(state='visible')
        assert form.locator('[name=Id]').input_value() == '9001'
        assert form.locator('[name=RowVersion]').input_value() == 'AQ=='
        assert form.locator('[name=DueAt]').input_value() == '2026-12-16T17:00'
        # UI request only: server-side mutation is covered separately in RAM service checks.
        page.route('**/MyWork/SetDeadline', lambda r: r.fulfill(status=409, body='RAM concurrency check'))
        form.locator('[name=DueAt]').fill('2026-12-17T18:30')
        with page.expect_request(lambda r: r.method == 'POST' and '/SetDeadline' in r.url) as sent:
            form.locator('button[type=submit]').click()
        assert '__RequestVerificationToken' in sent.value.post_data and 'RowVersion' in sent.value.post_data
        form.locator('[data-deadline-error]').wait_for(state='visible')
        assert form.locator('[name=DueAt]').input_value() == '2026-12-17T18:30'
        assert not errors, errors
        page.screenshot(path=str(root / f'artifacts/work-deadline/real-mvc-{width}.png'))
        print(f'PASS {width}px: real MVC form, creator click, modal, CSRF/version and error handling', flush=True)
        page.close()
    browser.close()
