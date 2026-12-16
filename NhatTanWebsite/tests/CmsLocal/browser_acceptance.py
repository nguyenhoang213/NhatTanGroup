"""Called by --cms-local in the single test project; only temporary local WEBSITE_DB fixtures."""
import json
import os
from pathlib import Path
import re
import socket
import ssl
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timedelta, timezone
from playwright.sync_api import sync_playwright

sys.stdout.reconfigure(encoding='utf-8')
ROOT = Path(__file__).resolve().parents[2]


def preflight():
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        browser.close()
    print('PASS: Playwright and Microsoft Edge available', flush=True)


if '--preflight' in sys.argv:
    preflight()
    sys.exit(0)

RUN = os.environ['CMS_LOCAL_RUN']
if not re.fullmatch(r'cms-local-[a-f0-9]{32}', RUN):
    raise RuntimeError('Invalid local acceptance run identifier')
# Connection is validated by the C# local-only guard before any account is created.
CONNECTION = os.environ['ConnectionStrings__Website']
WEB = ROOT / 'src' / 'NhatTanWebsite.Web'
ASSEMBLY = Path(os.environ.get('WEBSITE_TEST_ASSEMBLY', str(WEB / 'bin' / 'Release' / 'net10.0' / 'NhatTanWebsite.dll')))
OUT = ROOT / 'artifacts' / 'cms-local' / RUN
OUT.mkdir(parents=True, exist_ok=True)
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    PORT = sock.getsockname()[1]
BASE = f'https://127.0.0.1:{PORT}'
checks, errors, process_ids = [], [], []
host = log = None
context = page = None


def check(condition, name):
    if not condition:
        raise AssertionError(name)
    checks.append(name)
    print('PASS: ' + name, flush=True)


def stop_host():
    global host, log
    if host is not None:
        if host.poll() is None:
            host.terminate()
            try:
                host.wait(timeout=15)
            except subprocess.TimeoutExpired:
                host.kill()
                host.wait(timeout=10)
        host = None
    if log is not None:
        log.close()
        log = None


def start_host(stage):
    global host, log
    env = dict(os.environ)
    for key in list(env):
        if key.startswith(('CMS_LOCAL_', 'Bootstrap__', 'Testing__')):
            env.pop(key)
    env.update(ASPNETCORE_ENVIRONMENT='Development', DOTNET_ENVIRONMENT='Development',
               ASPNETCORE_URLS=BASE, ConnectionStrings__Website=CONNECTION,
               Website__DataRoot=str(OUT / 'data'), Website__Origin=BASE,
               Logging__LogLevel__Default='Warning', Logging__LogLevel__Microsoft='Warning')
    log = open(OUT / f'host-{stage}.log', 'w', encoding='utf-8')
    host = subprocess.Popen(['dotnet', str(ASSEMBLY)],
                            cwd=WEB, env=env, stdout=log, stderr=log)
    process_ids.append(host.pid)
    deadline = time.monotonic() + 40
    while time.monotonic() < deadline:
        if host.poll() is not None:
            raise RuntimeError(f'Local host exited; see host-{stage}.log')
        try:
            with urllib.request.urlopen(BASE + '/admin/account/login', timeout=2,
                                        context=ssl._create_unverified_context()) as response:
                if response.status == 200:
                    return
        except (urllib.error.URLError, TimeoutError):
            time.sleep(.25)
    raise RuntimeError(f'Local host startup timed out; see host-{stage}.log')


def save():
    with page.expect_navigation():
        page.locator('#content-form .save-bar button').click()
    check(re.search(r'/admin/content/edit/[a-f0-9-]{36}$', page.url) is not None,
          'CMS draft form saved successfully')


def publish(at=None):
    form = page.locator('form[action*="/admin/content/publish/"]')
    if at is not None:
        form.locator('input[name=at]').fill(at)
    with page.expect_navigation():
        form.locator('button').click()


def public_snapshot(title):
    response = page.request.get(BASE + '/vi/pages/' + RUN)
    check(response.status == 200 and title in response.text()
          and RUN + ' draft-v3' not in response.text()
          and RUN + ' scheduled-v2' not in response.text(),
          'Public URL serves only the published snapshot')


success = False
try:
    start_host('before-restart')
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        context = browser.new_context(ignore_https_errors=True, viewport={'width': 1440, 'height': 1000})
        page = context.new_page()
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('console', lambda message: errors.append(message.text)
                if message.type == 'error' and ('Content Security Policy' in message.text or 'violates the following' in message.text) else None)
        page.on('dialog', lambda dialog: dialog.accept())
        page.goto(BASE + '/admin')
        check('/admin/account/login' in page.url, 'Anonymous CMS request redirects to login')
        check(page.locator('label[for=Email]').inner_text() == 'Tài khoản/Email'
              and page.locator('#Email').get_attribute('type') == 'text', 'Login accepts account name or email as text')
        page.locator('#Email').fill(os.environ['CMS_LOCAL_USERNAME'])
        page.locator('#Password').fill(os.environ['CMS_LOCAL_PASSWORD'])
        with page.expect_navigation():
            page.locator('button[type=submit],button.button').click()
        check(page.url == BASE + '/admin', 'Temporary SQL-backed account signs in by username')
        with page.expect_navigation():
            page.locator('form[action="/admin/account/logout"] button').click()
        page.locator('#Email').fill(os.environ['CMS_LOCAL_EMAIL'])
        page.locator('#Password').fill(os.environ['CMS_LOCAL_PASSWORD'])
        with page.expect_navigation():
            page.locator('button[type=submit],button.button').click()
        check(page.url == BASE + '/admin', 'Same SQL-backed account signs in by email')
        check(page.request.get(BASE + '/admin/users').status == 403,
              'Temporary pages account cannot manage users')
        page.goto(BASE + '/admin/content/edit?module=pages&language=vi')
        page.locator('#TranslationKey').evaluate('(el, value) => el.value=value', os.environ['CMS_LOCAL_TRANSLATION'])
        page.locator('#Document_Title').fill(RUN + ' published-v1')
        page.locator('#Slug').fill(RUN)
        page.locator('.rich-surface').first.fill('Temporary local acceptance content; not official company content.')
        for title in ['Section A', 'Section B']:
            page.locator('#section-type').select_option('text')
            page.locator('#add-section').click()
            page.locator('.builder-block').last.locator('input').first.fill(title)
        page.locator('.builder-block').last.locator('.builder-controls button').nth(0).click()
        save()
        edit_url = page.url
        check(page.request.get(BASE + '/vi/pages/' + RUN).status == 404, 'Unpublished SQL draft stays private')
        check(page.request.post(BASE + '/admin/content/hide/' + edit_url.rsplit('/', 1)[-1],
                                form={'version': '0'}).status == 400, 'SQL CMS mutations require CSRF')
        publish()
        public_snapshot(RUN + ' published-v1')
        page.locator('#Document_Title').fill(RUN + ' scheduled-v2')
        page.locator('#Slug').fill(RUN + '-scheduled')
        save()
        schedule = (datetime.now(timezone.utc) + timedelta(days=1)).strftime('%Y-%m-%dT%H:%M')
        publish(schedule)
        page.locator('#Document_Title').fill(RUN + ' draft-v3')
        page.locator('#Slug').fill(RUN + '-draft')
        save()
        preview = page.request.get(BASE + '/admin/preview/' + edit_url.rsplit('/', 1)[-1])
        check(preview.status == 200 and RUN + ' draft-v3' in preview.text()
              and 'no-store' in preview.headers.get('cache-control', ''), 'Authenticated preview shows latest SQL draft without caching')
        page.screenshot(path=str(OUT / 'cms-before-restart.png'), full_page=True)
        public_snapshot(RUN + ' published-v1')
        stop_host()
        start_host('after-restart')
        check(len(process_ids) == 2 and process_ids[0] != process_ids[1], 'Web host stops and restarts in a new process')
        response = page.goto(edit_url)
        check(response.status == 200 and page.url == edit_url,
              'CMS authentication cookie remains valid after web restart')
        check(page.locator('#Document_Title').input_value() == RUN + ' draft-v3'
              and page.locator('#Slug').input_value() == RUN + '-draft', 'Draft title and URL survive web restart')
        sections = json.loads(page.locator('#sections-json').input_value())
        check([section['Title'] for section in sections] == ['Section B', 'Section A'],
              'Section Builder order survives web restart')
        check(page.locator('form[action*="/admin/content/restore/"]').count() >= 3, 'Revision history survives web restart')
        page.screenshot(path=str(OUT / 'cms-after-restart.png'), full_page=True)
        page.goto(BASE + '/admin/content?module=pages&language=vi&status=scheduled&q=' + RUN)
        check(page.locator('td a[href="' + edit_url.replace(BASE, '') + '"]').count() == 1,
              'Scheduled content remains listed after web restart')
        public_snapshot(RUN + ' published-v1')
        check(page.request.get(BASE + '/vi/pages/' + RUN + '-draft').status == 404
              and page.request.get(BASE + '/vi/pages/' + RUN + '-scheduled').status == 404,
              'Draft and future scheduled URLs remain private after restart')
        with browser.new_context(ignore_https_errors=True) as anonymous:
            check(anonymous.request.get(BASE + '/admin/preview/' + edit_url.rsplit('/', 1)[-1],
                                        max_redirects=0).status == 302, 'Anonymous visitors cannot access draft preview')
            public_page = anonymous.new_page()
            public_page.goto(BASE + '/vi/pages/' + RUN)
            public_page.screenshot(path=str(OUT / 'public-after-restart.png'), full_page=True)
        check(not errors, 'No JavaScript errors or CSP violations recorded')
        browser.close()
    success = True
finally:
    if page is not None and not success:
        try:
            page.screenshot(path=str(OUT / 'failure.png'), full_page=True)
        except Exception:
            pass
    stop_host()
    (OUT / 'results.json').write_text(json.dumps({'success': success, 'database': 'WEBSITE_DB',
        'server': 'local', 'process_ids': process_ids, 'checks': checks, 'errors': errors},
        ensure_ascii=False, indent=2), encoding='utf-8')
