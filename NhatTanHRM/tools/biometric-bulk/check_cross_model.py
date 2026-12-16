"""Read-only live verification of the retry action for formerly model-blocked samples."""
import os,json
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
out=Path('artifacts/biometric-cross-model/browser');out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto('https://localhost:7191/Account/Login')
    page.locator('[name=userName]').fill(account['UserName']);page.locator('[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click();page.wait_for_url(lambda url:'/Account/Login' not in url)
    page.goto('https://localhost:7191/EmployeeBiometrics/BulkSync?deviceId=11')
    panel=page.locator('[data-bulk-progress] article').first;panel.wait_for()
    latest=panel.get_attribute('data-batch-id')
    data=context.request.get('https://localhost:7191/EmployeeBiometrics/BulkSyncStatus?id='+latest).json()
    assert all('canOverwrite' in row and 'operationId' in row and 'revision' in row for row in data['rows'])
    assert context.request.post('https://localhost:7191/EmployeeBiometrics/ConfirmBulkOverwrite',form={}).status==400
    assert 'Thay bằng mẫu trên server' in context.request.get('https://localhost:7191/js/biometric-bulk.js').text()
    assert data['retryable']>0 or any(row['kind']=='Sync' and row['slot']>0 and row['state']!='SkippedIncompatible' for row in data['rows'])
    if not data['busy'] and data['retryable']:
        assert panel.get_by_role('button',name='Đồng bộ các mục còn lại',exact=True).is_visible()
    page.screenshot(path=str(out/'red-river.png'),full_page=False)
    assert not errors,errors
    print('PASS live cross-model eligibility and remaining-items action; no synchronization POST')
    browser.close()
