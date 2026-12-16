"""Exercise shared AJAX behavior in the browser using HTTP responses held in RAM."""
import html
import json
import os
from pathlib import Path
from urllib.parse import parse_qs, urlparse
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
script = Path('src/NhatTanHRM.Web/wwwroot/js/ajax-lists.js').read_text(encoding='utf-8-sig')
checks = []
requests = []


def check(name, result):
    assert result, name
    checks.append(name)
    print('PASS ' + name, flush=True)


def markup(url):
    query = parse_qs(urlparse(url).query)
    keyword = html.escape(query.get('keyword', [''])[0], quote=True)
    choice = query.get('choice', ['a'])[0]
    return f'''<!doctype html><html><body><div data-ajax-region="rows" data-period="{choice}">
      <form action="/Rows" method="get" data-ajax-auto id="filters">
      <label>Search<input name="keyword" id="keyword" value="{keyword}"></label>
      <label>Choice<select name="choice" id="choice"><option value="a" {'selected' if choice == 'a' else ''}>A</option><option value="b" {'selected' if choice == 'b' else ''}>B</option></select></label>
      <input type="date" name="day" value="{html.escape(query.get('day', [''])[0])}">
      <input type="checkbox" name="active" value="true" {'checked' if 'active' in query else ''}>
      <button type="submit">Filter</button><button formaction="/Export">Export</button></form>
      <p id="result">{keyword or 'all'}:{choice}</p>
      <a href="/Rows?keyword=page2&amp;choice=b" id="page2">Page 2</a><a href="/Rows" id="clear">Clear</a>
      <div class="modal" id="existing-modal"><form id="import-form"><input type="file" name="file"></form></div><div id="status" data-ajax-preserve>Status</div>
      </div><script>{script}</script></body></html>'''


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width': 1000, 'height': 800})
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))

    def serve(route):
        requests.append({'url': route.request.url, 'type': route.request.resource_type, 'headers': route.request.headers})
        if 'keyword=denied' in route.request.url:
            return route.fulfill(status=403, body='Denied')
        return route.fulfill(status=200, content_type='text/html', body=markup(route.request.url))

    page.route('http://ajax.test/**', serve)
    page.goto('http://ajax.test/Rows')
    page.locator('input[type=file]').set_input_files({'name': 'draft.xlsx', 'mimeType': 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', 'buffer': b'ram-only-upload'})
    page.evaluate("window.originalForm=document.querySelector('#filters');window.originalModal=document.querySelector('#existing-modal');window.originalStatus=document.querySelector('#status')")
    page.locator('#keyword').fill('first')
    page.wait_for_function("document.querySelector('#result').textContent==='first:a'")
    check('Debounced search uses fetch', requests[-1]['type'] == 'fetch' and requests[-1]['headers'].get('x-list-refresh') == '1')
    check('Search retains focus and form', page.evaluate("document.activeElement.id==='keyword' && originalForm===document.querySelector('#filters')"))
    check('Modal and referenced controls survive update', page.evaluate("originalModal===document.querySelector('#existing-modal') && originalStatus===document.querySelector('#status')"))
    check('AJAX keeps selected import file without rewriting it', page.locator('input[type=file]').evaluate("input=>input.files[0]?.name==='draft.xlsx'"))
    page.locator('#choice').select_option('b')
    page.wait_for_function("document.querySelector('#result').textContent==='first:b'")
    check('Select filters with AJAX and syncs root data', page.locator('[data-ajax-region]').get_attribute('data-period') == 'b')
    page.locator('[name=day]').fill('2026-12-07')
    page.locator('[name=day]').dispatch_event('change')
    page.wait_for_url('**day=2026-12-07*')
    check('Date filter keeps search and select', 'keyword=first' in page.url and 'choice=b' in page.url)
    page.locator('[name=active]').check()
    page.wait_for_url('**active=true*')
    check('Checkbox filter uses AJAX', requests[-1]['type'] == 'fetch')
    page.locator('#clear').click()
    page.wait_for_function("document.querySelector('#result').textContent==='all:a'")
    check('Clear synchronizes empty fields and checkbox', page.locator('#keyword').input_value() == '' and not page.locator('[name=active]').is_checked())
    page.go_back()
    page.wait_for_function("document.querySelector('#result').textContent==='first:b'")
    check('Back restores filter controls and results without navigation', page.locator('#keyword').input_value() == 'first' and page.locator('[name=active]').is_checked() and requests[-1]['type'] == 'fetch')
    page.locator('#page2').click()
    page.wait_for_function("document.querySelector('#result').textContent==='page2:b'")
    check('Paging retains working original form', page.evaluate("originalForm===document.querySelector('#filters')"))
    page.locator('#keyword').fill('denied')
    page.wait_for_selector('[data-ajax-list-error]')
    check('403 retains prior results with accessible error', page.locator('#result').inner_text() == 'page2:b' and page.locator('[data-ajax-list-error]').get_attribute('role') == 'alert')
    page.locator('#keyword').fill('recovered')
    page.wait_for_function("document.querySelector('#result').textContent==='recovered:b'")
    check('Recovery removes old error and busy state', page.locator('[data-ajax-list-error]').count() == 0 and page.locator('[aria-busy]').count() == 0)
    page.locator('#keyword').fill('one')
    page.locator('#keyword').fill('two')
    page.locator('#keyword').fill('final')
    page.wait_for_function("document.querySelector('#result').textContent==='final:b'")
    check('Latest search wins', page.locator('#keyword').input_value() == 'final')
    check('No full page navigation for filters and paging', sum(request['type'] == 'document' for request in requests) == 1)
    check('No JavaScript errors', not errors)
    browser.close()

Path('artifacts/work-ui/ajax-lists-checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'PASS {len(checks)} shared AJAX browser checks')
