"""Read-only browser acceptance of the existing MCCTEST bulk batch on localhost."""
import os,json
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
secrets=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))
account=secrets['AdminAccount'];out=Path('artifacts/bulk-sync-live/browser');out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto('https://localhost:7191/Account/Login')
    page.locator('[name=userName]').fill(account['UserName']);page.locator('[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click();page.wait_for_url(lambda url:'/Account/Login' not in url)
    page.goto('https://localhost:7191/EmployeeBiometrics/BulkSync?deviceId=22')
    page.locator('[data-bulk-progress] article').wait_for()
    assert page.locator('[data-bulk-device]').input_value()=='22'
    assert page.locator('[data-bulk-progress]').inner_text().find('MCCTEST')>=0
    latest=page.locator('[data-bulk-progress] article').first.get_attribute('data-batch-id')
    status=context.request.get('https://localhost:7191/EmployeeBiometrics/BulkSyncStatus?id='+latest).json()
    assert status['state']=='Completed' and status['completed']==150 and status['problems']==0 and status['waiting']==0
    page.locator('summary').first.click()
    assert page.locator('[data-bulk-progress] tbody tr').count()>=140
    page.screenshot(path=str(out/'live-desktop.png'),full_page=False)
    page.set_viewport_size({'width':390,'height':844})
    assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1')
    page.screenshot(path=str(out/'live-mobile.png'),full_page=False)
    page.set_viewport_size({'width':1440,'height':1000})
    page.goto('https://localhost:7191/Employee/Details/1014?tab=biometrics')
    page.locator('[data-bio-open]').wait_for(state='visible');page.locator('[data-bio-open]').click()
    dialog=page.locator('[data-bio-capture]');dialog.wait_for(state='visible')
    assert dialog.locator('.bio-hand [data-finger-slot="1"] circle').get_attribute('cx')=='204'
    assert dialog.locator('.bio-hand [data-finger-slot="6"] circle').get_attribute('cx')=='36'
    dialog.locator('g[data-finger-slot="4"]').click()
    assert dialog.locator('button[data-finger-slot="4"]').get_attribute('aria-pressed')=='true'
    assert dialog.locator('g[data-finger-slot="4"] text').text_content()=='4'
    dialog.screenshot(path=str(out/'hands-flipped.png'))
    assert not errors,errors
    print('PASS authenticated live history, desktop/mobile, mirrored hands, finger selection and readable numbers; no sync/capture POST')
    browser.close()
