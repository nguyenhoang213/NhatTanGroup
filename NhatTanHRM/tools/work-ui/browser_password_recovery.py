"""Read-only and rejection-path HTTP checks. Never sends email or resets a real account password."""
import html
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base = os.environ.get('RECORD_TEST_BASE_URL', 'http://localhost:5059')
output = Path('artifacts/work-ui/password-recovery')
output.mkdir(parents=True, exist_ok=True)
checks = []


def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context()
    page = context.new_page()
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(base + '/Account/Login')
    page.get_by_role('link', name='Quên mật khẩu?').click()
    check('Login links to anonymous password recovery', page.url.endswith('/Account/ForgotPassword') and page.locator('form[action*="ForgotPassword"]').count() == 1)
    check('No-email restriction is explained without revealing account data', 'Tài khoản chưa có email không thể dùng' in page.locator('main').inner_text())
    check('Recovery request keeps CSRF', page.locator('[name=__RequestVerificationToken]').count() > 0)
    response = context.request.post(base + '/Account/ForgotPassword', form={})
    check('Recovery request without CSRF rejected', response.status == 400)
    for action in ('VerifyPasswordOtp', 'RecoverPassword'):
        response = context.request.get(base + '/Account/' + action, max_redirects=0)
        check(action + ' cannot skip required prior challenge', response.status in (301, 302, 303) and 'ForgotPassword' in response.headers.get('location', ''))
    token = page.locator('[name=__RequestVerificationToken]').first.input_value()
    response = context.request.post(base + '/Account/ForgotPassword', form={'__RequestVerificationToken': token, 'UserName': ''})
    check('Missing username rejected before lookup or email', response.status == 200 and 'Vui lòng nhập tên đăng nhập.' in html.unescape(response.text()))
    for width in (1366, 390):
        page.set_viewport_size({'width': width, 'height': 900})
        page.goto(base + '/Account/ForgotPassword')
        check(f'{width}: recovery form fits viewport', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        page.screenshot(path=str(output / f'forgot-{width}.png'), full_page=True)
        context.add_cookies([{'name': 'HN.PasswordRecovery', 'value': 'invalid-ram-recovery-fixture', 'url': base, 'httpOnly': True, 'sameSite': 'Strict'}])
        page.goto(base + '/Account/VerifyPasswordOtp')
        check(f'{width}: OTP input uses numeric keyboard and one-time autofill', page.locator('[name=Otp]').get_attribute('inputmode') == 'numeric' and page.locator('[name=Otp]').get_attribute('autocomplete') == 'one-time-code')
        token = page.locator('[name=__RequestVerificationToken]').first.input_value()
        response = context.request.post(base + '/Account/VerifyPasswordOtp', form={'__RequestVerificationToken': token, 'Otp': '123456'})
        check(f'{width}: forged recovery cookie cannot verify an OTP', response.status == 200 and 'Mã OTP không đúng' in html.unescape(response.text()))
        response = context.request.post(base + '/Account/RecoverPassword', form={'__RequestVerificationToken': token, 'NewPassword': 'RamPassword123', 'ConfirmPassword': 'RamPassword123'})
        check(f'{width}: forged reset grant cannot change password', response.status == 200 and 'Phiên xác nhận không hợp lệ' in html.unescape(response.text()))
        check(f'{width}: password response never fills password values', 'value="RamPassword123"' not in response.text())
        check(f'{width}: OTP screen fits viewport', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        page.screenshot(path=str(output / f'otp-{width}.png'), full_page=True)
        context.clear_cookies()
    check('No JavaScript errors', not errors)
    browser.close()
(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'{len(checks)} password recovery HTTP/UI checks passed; no real email or password writes.')
