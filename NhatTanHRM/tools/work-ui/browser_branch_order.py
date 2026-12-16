"""Read-only checks on existing localhost data; never creates or edits a branch."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base = 'https://localhost:7191'
account = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
checks = []

def check(name, value):
    assert value, name
    checks.append(name)
    print('PASS', name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context(ignore_https_errors=True, viewport={'width': 1440, 'height': 1000}, service_workers='block')
    page = context.new_page()
    page.goto(base + '/Account/Login')
    page.locator('[name=userName]').fill(account['UserName'])
    page.locator('[name=password]').fill(account['Password'])
    with page.expect_navigation():
        page.locator('button[type=submit]').click()
    response = page.goto(base + '/Branch')
    check('Branch page renders', response.status == 200)
    rows = page.locator('#branchTable tr[data-branch-edit-url]').evaluate_all('''items=>items.map(e=>({
        order:Number(e.cells[0].textContent.trim()), name:e.cells[2].textContent.trim(),
        edit:e.dataset.branchEditUrl, id:e.dataset.branchEditUrl.split('/').pop()
    }))''')
    check('Persisted branch numbers are positive and sorted', len(rows) > 0 and all(r['order'] > 0 for r in rows) and [r['order'] for r in rows] == sorted(r['order'] for r in rows))
    expected = [r['id'] for r in rows]
    names = [r['name'] for r in rows]
    page.screenshot(path='artifacts/work-acceptance/branch-sort-order.png')
    page.goto(base + '/Branch/Create')
    number = page.locator('[name=SortOrder]')
    check('New branch suggests max plus one and remains editable', int(number.input_value()) == max(r['order'] for r in rows) + 1 and number.is_editable())
    page.goto(base + rows[0]['edit'])
    check('Existing branch order is editable', int(page.locator('[name=SortOrder]').input_value()) == rows[0]['order'] and page.locator('[name=SortOrder]').is_editable())
    for path in ['/AttendanceClosing', '/Employee', '/WorkSchedule', '/WorkShift']:
        response = page.goto(base + path)
        check(path + ': renders after schema update', response.status == 200 and '/AccessDenied' not in page.url)
        options = page.locator('select[name=branchId]').first.locator('option').evaluate_all('items=>items.filter(e=>/^\\d+$/.test(e.value)).map(e=>({id:e.value,name:e.textContent.trim()}))')
        check(path + ': branch picker follows saved order with names only', [r['id'] for r in options] == expected and [r['name'] for r in options] == names)
        check(path + ': sort-number input is not exposed', page.locator('[name=SortOrder]').count() == 0)
        if path == '/AttendanceClosing':
            check('Closing branch groups follow saved order', page.locator('#attendanceClosing [data-closing-branch]').evaluate_all('items=>items.map(e=>e.dataset.closingBranch)') == expected)
    browser.close()

Path('artifacts/work-acceptance/branch-sort-order.json').write_text(json.dumps({'checks': checks, 'count': len(checks)}, ensure_ascii=False, indent=2), encoding='utf-8')
