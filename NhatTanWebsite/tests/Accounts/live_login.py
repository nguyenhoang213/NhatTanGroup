"""Read-only live CMS login smoke check; credentials are supplied only through process environment."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'artifacts' / 'accounts'
OUT.mkdir(parents=True, exist_ok=True)
BASE = 'https://localhost:7240'
checks = []


def check(condition, message):
    if not condition:
        raise AssertionError(message)
    checks.append(message)
    print('PASS: ' + message, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(headless=True, channel='msedge')
    context = browser.new_context(ignore_https_errors=True, viewport={'width': 1440, 'height': 1000})
    page = context.new_page()
    response = page.goto(BASE + '/admin/account/login')
    check(response.status == 200 and page.locator('label[for=Email]').inner_text() == 'Tài khoản/Email'
          and page.locator('#Email').get_attribute('type') == 'text', 'Live login displays account/email text input')
    logo = page.locator('.login-brand img')
    check(logo.evaluate('(img) => img.complete && img.naturalWidth > 0'), 'Copied HRM logo loads on login page')
    page.screenshot(path=str(OUT / 'login-desktop.png'), full_page=True)
    page.set_viewport_size({'width': 390, 'height': 844})
    check(page.evaluate('document.documentElement.scrollWidth <= innerWidth'), 'Mobile login has no horizontal overflow')
    page.screenshot(path=str(OUT / 'login-mobile.png'), full_page=True)
    page.set_viewport_size({'width': 1440, 'height': 1000})
    page.locator('#Email').fill(os.environ['CMS_VERIFY_USERNAME'])
    page.locator('#Password').fill(os.environ['CMS_VERIFY_PASSWORD'])
    with page.expect_navigation():
        page.locator('button[type=submit],button.button').click()
    check(page.url == BASE + '/admin', 'Requested username and password sign into live CMS')
    check(page.locator('.admin-brand-logo').evaluate('(img) => img.complete && img.naturalWidth > 0'),
          'Copied HRM logo loads in CMS sidebar')
    page.screenshot(path=str(OUT / 'cms-dashboard.png'), full_page=True)
    response = page.goto(BASE + '/admin/users')
    check(response.status == 200 and os.environ['CMS_VERIFY_USERNAME'] in page.locator('main').inner_text(),
          'Requested administrator can manage accounts and appears by username')
    page.goto(BASE + '/admin/users/edit')
    check(page.locator('#password').get_attribute('minlength') == '8', 'Live account creation form requires at least eight characters')
    response = page.goto(BASE + '/vi')
    check(response.status == 200, 'Live public website responds successfully')
    images = page.locator('.brand-logo-icon')
    check(images.count() == 2 and images.evaluate_all('(imgs) => imgs.every(img => img.complete && img.naturalWidth > 0)'),
          'Copied HRM logo loads in public header and footer')
    page.screenshot(path=str(OUT / 'public-logo.png'), full_page=True)
    context.close()
    browser.close()
(OUT / 'results.json').write_text(json.dumps({'success': True, 'checks': checks}, indent=2), encoding='utf-8')
