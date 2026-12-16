"""GET-only browser check against the real Linux website; never submits credentials."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output = Path(__file__).resolve().parents[2] / 'artifacts/isup-linux-probe'
rows = []
def check(ok, name):
    rows.append({'check': name, 'passed': bool(ok)})
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width, height, label in [(1366, 900, 'desktop'), (390, 844, 'mobile')]:
        context = browser.new_context(viewport={'width': width, 'height': height})
        blocked = []
        def guard(route):
            if route.request.method not in ('GET', 'HEAD'):
                blocked.append(route.request.method)
                route.abort()
            else:
                route.continue_()
        context.route('**/*', guard)
        page = context.new_page()
        errors = []
        page.on('pageerror', lambda _: errors.append('pageerror'))
        response = page.goto('http://localhost:5086/Account/Login', wait_until='networkidle')
        check(response.status == 200, label + ' real Linux login responds HTTP 200')
        check(page.locator('input[name="userName"]').is_visible() and page.locator('input[name="password"]').is_visible(),
              label + ' username and password controls are visible')
        check(page.locator('input[name="__RequestVerificationToken"]').count() == 1,
              label + ' anti-forgery token is rendered')
        check(any(c['name'] == '.QuanLyNhanSu.LinuxDevelopment.Antiforgery' for c in context.cookies()),
              label + ' uses an isolated Linux anti-forgery cookie')
        remember = page.locator('#rememberMe')
        forgot = page.get_by_role('link', name='Quên mật khẩu?')
        remember_box = page.locator('label[for="rememberMe"]').bounding_box()
        forgot_box = forgot.bounding_box()
        check(remember_box['x'] < forgot_box['x'] and
              abs(remember_box['y'] + remember_box['height'] / 2 - forgot_box['y'] - forgot_box['height'] / 2) < 3,
              label + ' remember login and recovery link share a row at opposite sides')
        check(not remember.is_checked(), label + ' remember login is unchecked by default')
        remember.check()
        check(page.evaluate("new FormData(document.getElementById('loginForm')).get('rememberMe') === 'true'"),
              label + ' checked remember selection is included in form data')
        remember.uncheck()
        check(page.evaluate("new FormData(document.getElementById('loginForm')).get('rememberMe') === null"),
              label + ' unchecked remember selection is omitted from form data')
        password = page.locator('#loginPassword')
        password.fill('synthetic-visible-password')
        toggle = page.locator('#toggleLoginPassword')
        toggle.click()
        check(password.get_attribute('type') == 'text' and toggle.get_attribute('aria-pressed') == 'true' and
              toggle.get_attribute('aria-label') == 'Ẩn mật khẩu', label + ' eye button reveals password with accessible state')
        toggle.press('Enter')
        check(password.get_attribute('type') == 'password' and toggle.get_attribute('aria-pressed') == 'false',
              label + ' keyboard activation hides password without submitting')
        toggle.click()
        page.locator('#loginForm').evaluate("form => form.dispatchEvent(new Event('submit', {cancelable: true}))")
        check(password.get_attribute('type') == 'password' and password.input_value() == 'synthetic-visible-password',
              label + ' submit event hides password without changing its value')
        password.fill('')
        check(page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'), label + ' no horizontal overflow')
        page.screenshot(path=str(output / ('linux-login-' + label + '.png')), full_page=True)
        page.goto('http://localhost:5086/Employee', wait_until='networkidle')
        check('/Account/Login' in page.url, label + ' protected page redirects unauthenticated users to login')
        check(not errors and not blocked, label + ' no JavaScript errors or state-changing requests')
        context.close()
    browser.close()
(output / 'linux-browser-checks.json').write_text(json.dumps(rows, indent=2), encoding='utf-8')
raise SystemExit(0 if all(row['passed'] for row in rows) else 1)
