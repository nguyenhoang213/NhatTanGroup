"""Read-only browser check of the existing local document tree."""
import json
import os
from pathlib import Path
import shutil
import sys

repo = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(repo / 'artifacts/tools/python-playwright'))
node = shutil.which('node') or 'C:/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Microsoft/VisualStudio/NodeJs/node.exe'
if Path(node).is_file():
    os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', node)
from playwright.sync_api import sync_playwright

secrets = json.loads((repo.parents[2] / 'AppData/Roaming/Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))
account = secrets.get('AdminAccount') or {'UserName':secrets.get('AdminAccount:UserName'), 'Password':secrets.get('AdminAccount:Password')}
base = 'http://127.0.0.1:5086'
out = repo / 'artifacts/sample-data'
with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context(viewport={'width':1440, 'height':1000}, service_workers='block')
    page = context.new_page()
    writes = []
    page.on('request', lambda request: writes.append(request.url) if request.method not in ('GET','HEAD','OPTIONS') else None)
    page.goto(base + '/Account/Login')
    page.locator('[name=userName]').fill(account['UserName'])
    page.locator('[name=password]').fill(account['Password'])
    with page.expect_navigation():
        page.locator('button[type=submit]').click()
    assert '/Account/Login' not in page.url
    page.goto(base + '/Documents', wait_until='networkidle')
    assert page.locator('[data-document-branch]').count() == 16
    assert page.locator('details[data-document-branch]').count() == 1
    assert page.locator('details[data-document-branch="5"]').count() == 1
    assert page.locator('[data-document-branch]:not([data-document-branch="5"]) [data-document-department-link]').count() == 0
    with page.expect_navigation():
        page.locator('[data-document-branch-link="5"]').click()
    assert page.locator('[data-document-branch="5"]').get_attribute('open') is not None
    with page.expect_navigation():
        page.locator('[data-document-branch="5"] [data-document-department-link="6"]').click()
    assert 'branchId=5' in page.url and 'departmentId=6' in page.url
    assert 'HCNS' in page.locator('.documents-selection h2').inner_text()
    assert page.locator('.documents-table tbody tr').count() == 2
    assert page.locator('.documents-table .badge').all_text_contents() == ['v1', 'v2']
    assert page.locator('[data-document-department-link="6"][aria-current=page]').count() == 1
    page.locator('.documents-page').screenshot(path=str(out / 'documents-tree-desktop.png'))
    page.set_viewport_size({'width':390, 'height':844})
    page.reload(wait_until='networkidle')
    panel = page.locator('[data-document-tree-panel]')
    assert panel.get_attribute('open') is None
    panel.locator('> summary').click()
    assert page.locator('[data-document-department-link="6"][aria-current=page]').is_visible()
    assert page.locator('.documents-browser').evaluate('(el)=>el.getBoundingClientRect().width') <= 390
    page.screenshot(path=str(out / 'documents-tree-mobile.png'), full_page=True)
    page.goto(base + '/Documents/Folder?branchId=6', wait_until='networkidle')
    assert page.locator('#DepartmentId').is_disabled()
    assert page.locator('[data-document-department-field]').is_hidden()
    page.locator('#BranchId').select_option('5')
    assert page.locator('#DepartmentId').is_enabled()
    assert page.locator('[data-document-department-field]').is_visible()
    page.locator('#DepartmentId').select_option('6')
    page.locator('#BranchId').select_option('6')
    assert page.locator('#DepartmentId').is_disabled() and page.locator('#DepartmentId').input_value() == ''
    assert len(writes) == 1 and writes[0].endswith('/Account/Login'), 'Unexpected business write'
    context.close()
    browser.close()
(out / 'document-tree-browser.json').write_text(json.dumps({'desktop':True,'mobile':True,'branchNavigation':True,'departmentNavigation':True,'selectedState':True,'officeDepartmentsOnly':True,'folderDepartmentToggle':True,'businessWrites':0}, indent=2), encoding='utf-8')
print('PASS document tree: desktop, mobile, branch/department navigation, selected state; no business writes.')
