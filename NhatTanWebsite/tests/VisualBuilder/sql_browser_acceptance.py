"""Invoked only by --visual-builder-sql after the C# local WEBSITE_DB guard creates an exact temporary fixture."""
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
import urllib.parse
import urllib.request
from datetime import datetime, timedelta, timezone
from playwright.sync_api import sync_playwright

sys.stdout.reconfigure(encoding='utf-8')
ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / 'src' / 'NhatTanWebsite.Web'

if '--preflight' in sys.argv:
    with sync_playwright() as p:
        p.chromium.launch(headless=True, channel='msedge').close()
    print('PASS: Visual SQL browser prerequisites available', flush=True)
    sys.exit(0)

RUN = os.environ['CMS_LOCAL_RUN']
if not re.fullmatch(r'cms-local-[a-f0-9]{32}', RUN):
    raise RuntimeError('Invalid local fixture identifier')
OUT = ROOT / 'artifacts' / 'cms-local' / RUN
OUT.mkdir(parents=True, exist_ok=True)
ASSEMBLY = Path(os.environ['WEBSITE_TEST_ASSEMBLY'])
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    PORT = sock.getsockname()[1]
BASE = f'https://127.0.0.1:{PORT}'
checks, process_ids = [], []
host = log = page = None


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
                host.wait(timeout=12)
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
    env.update(ASPNETCORE_ENVIRONMENT='Development', DOTNET_ENVIRONMENT='Development', ASPNETCORE_URLS=BASE,
               Website__DataRoot=str(OUT / 'data'), Website__Origin=BASE,
               Logging__LogLevel__Default='Warning', Logging__LogLevel__Microsoft='Warning')
    log = open(OUT / ('visual-host-' + stage + '.log'), 'w', encoding='utf-8')
    host = subprocess.Popen(['dotnet', str(ASSEMBLY)], cwd=WEB, env=env, stdout=log, stderr=log)
    process_ids.append(host.pid)
    deadline = time.monotonic() + 35
    while time.monotonic() < deadline:
        if host.poll() is not None:
            raise RuntimeError('Visual SQL host exited; inspect the stage log.')
        try:
            with urllib.request.urlopen(BASE + '/admin/account/login', timeout=2, context=ssl._create_unverified_context()) as response:
                if response.status == 200:
                    return
        except (urllib.error.URLError, TimeoutError):
            time.sleep(.2)
    raise RuntimeError('Visual SQL host startup timed out.')


def save():
    with page.expect_response(lambda response: response.url.endswith('/save') and response.request.method == 'POST') as pending:
        page.locator('#save-button').click()
    result = pending.value
    check(result.status == 200, 'Visual draft writes successfully to local SQL Server')
    page.locator('#save-status').filter(has_text='Đã lưu').wait_for()
    return result.json()


def wait_editor():
    page.locator('#save-status').filter(has_text='Sẵn sàng').wait_for(timeout=40000)


success = False
try:
    start_host('before-restart')
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        context = browser.new_context(ignore_https_errors=True, viewport={'width': 1600, 'height': 1000})
        page = context.new_page()
        page.on('dialog', lambda dialog: dialog.accept())
        page.goto(BASE + '/admin/account/login')
        page.locator('#Email').fill(os.environ['CMS_LOCAL_USERNAME'])
        page.locator('#Password').fill(os.environ['CMS_LOCAL_PASSWORD'])
        with page.expect_navigation():
            page.locator('button[type=submit],button.button').click()
        check(page.url == BASE + '/admin', 'Temporary SQL account signs into Visual Builder')
        query = urllib.parse.urlencode({'module': 'pages', 'language': 'vi', 'translationKey': os.environ['CMS_LOCAL_TRANSLATION']})
        page.goto(BASE + '/admin/designer/new?' + query)
        page.locator('#new-title').fill(RUN + ' published-v1')
        page.locator('#new-slug').fill(RUN)
        with page.expect_navigation():
            page.locator('button.button.primary').click()
        edit_url = page.url
        page_id = edit_url.rsplit('/', 1)[-1]
        wait_editor()
        page.evaluate("""run => { const editor=window.ntEditor;editor.addComponents('<section class="section"><div class="container-wide"><h2>'+run+' published-v1</h2><div class="nt-columns nt-cols-2"><div class="nt-column"><h3>Section B</h3></div><div class="nt-column"><h3>Section A</h3></div></div></div></section>');editor.getWrapper().components().at(0).addStyle({padding:'48px 24px'}); }""", RUN)
        saved = save()
        check(page.request.get(BASE + '/vi/pages/' + RUN).status == 404, 'SQL-backed visual draft stays private')
        page.locator('#publish-button').click()
        with page.expect_response(lambda response: response.url.endswith('/apply') and response.request.method == 'POST') as apply:
            page.locator('#confirm-publish').click()
        check(apply.value.status == 200, 'Visual draft publishes through the normal SQL-backed CMS workflow')
        page.locator('#publish-modal').wait_for(state='hidden')
        page.locator('#page-title').fill(RUN + ' scheduled-v2')
        page.locator('#page-slug').fill(RUN + '-scheduled')
        page.evaluate("run=>{window.ntEditor.getWrapper().find('h2')[0].components(run+' scheduled-v2');}", RUN)
        scheduled = save()
        token = page.locator('#designer-csrf input[name=__RequestVerificationToken]').input_value()
        at = (datetime.now(timezone.utc) + timedelta(days=1)).strftime('%Y-%m-%dT%H:%M')
        response = page.request.post(BASE + '/admin/content/publish/' + page_id,
                                     form={'version': str(scheduled['version']), 'at': at, '__RequestVerificationToken': token})
        check(response.ok, 'Existing scheduling workflow accepts the saved visual snapshot')
        page.reload()
        wait_editor()
        page.locator('#page-title').fill(RUN + ' draft-v3')
        page.locator('#page-slug').fill(RUN + '-draft')
        page.evaluate("run=>{window.ntEditor.getWrapper().find('h2')[0].components(run+' draft-v3');}", RUN)
        saved = save()
        page.screenshot(path=str(OUT / 'visual-before-restart.png'), full_page=True)
        stop_host()
        start_host('after-restart')
        check(len(process_ids) == 2 and process_ids[0] != process_ids[1], 'SQL-backed Visual Builder host restarts in a distinct process')
        response = page.goto(edit_url)
        check(response.status == 200 and page.url == edit_url, 'SQL-backed CMS authentication survives host restart')
        wait_editor()
        check(page.locator('#page-title').input_value() == RUN + ' draft-v3' and page.locator('#page-slug').input_value() == RUN + '-draft',
              'Visual draft metadata survives SQL host restart')
        exported = page.evaluate('window.ntEditor.getHtml()')
        check(RUN + ' draft-v3' in exported and exported.index('Section B') < exported.index('Section A'), 'Nested GrapesJS components reopen from SQL in their saved order')
        check('padding' in page.evaluate('window.ntEditor.getCss()'), 'Visual page styles survive SQL host restart')
        page.screenshot(path=str(OUT / 'visual-after-restart.png'), full_page=True)
        live = page.request.get(BASE + '/vi/pages/' + RUN)
        check(live.status == 200 and RUN + ' published-v1' in live.text() and RUN + ' draft-v3' not in live.text(), 'Public SQL website retains its independently published visual snapshot after restart')
        check(page.request.get(BASE + '/vi/pages/' + RUN + '-draft').status == 404
              and page.request.get(BASE + '/vi/pages/' + RUN + '-scheduled').status == 404, 'Draft and scheduled visual URLs remain private after restart')
        check(page.request.get(BASE + '/design/pages/' + page_id + '.css').status == 200, 'Public CSS renders from the SQL-published visual snapshot')
        preview = context.new_page()
        preview.goto(BASE + f'/admin/designer/preview/{page_id}?version=' + str(saved['version']))
        preview.frame_locator('#draft-frame').locator('.nt-page').wait_for()
        check(RUN + ' draft-v3' in preview.frame_locator('#draft-frame').locator('main').inner_text(), 'Draft preview renders the exact SQL visual snapshot after restart')
        preview.screenshot(path=str(OUT / 'visual-preview-after-restart.png'), full_page=True)
        preview.close()
        context.close()
        browser.close()
    success = True
finally:
    stop_host()
    (OUT / 'results.json').write_text(json.dumps({'success': success, 'database': 'WEBSITE_DB', 'server': 'local',
        'mode': 'visual-builder-sql', 'process_ids': process_ids, 'checks': checks}, indent=2), encoding='utf-8')
