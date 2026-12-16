"""Read-only verification of device IDs in the managed-attendance list."""
import os,json
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
out=Path('artifacts/managed-attendance-device-ids/browser');out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1663,'height':950})
    page=context.new_page();errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto('https://localhost:7191/Account/Login')
    page.locator('[name=userName]').fill(account['UserName']);page.locator('[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click();page.wait_for_url(lambda url:'/Account/Login' not in url)
    page.goto('https://localhost:7191/ManagedAttendance')
    assert page.get_by_role('columnheader',name='ID trên máy',exact=True).count()==1
    first=page.locator('tbody tr').filter(has=page.get_by_text('NV000001',exact=True))
    assert first.locator('[data-attendance-device-ids] .fw-semibold').all_text_contents()==['6']
    assert page.locator('[data-attendance-device-ids]').count()==30
    page.screenshot(path=str(out/'desktop.png'),full_page=False)
    page.goto('https://localhost:7191/ManagedAttendance?keyword=NV000021')
    assert '141' in page.locator('[data-attendance-device-ids] .fw-semibold').all_text_contents()
    assert page.locator('[data-attendance-device-ids] [title]').filter(has_text='141').get_attribute('title').find('MCCTEST')>=0
    page.set_viewport_size({'width':390,'height':844})
    assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1')
    page.screenshot(path=str(out/'mobile.png'),full_page=False)
    page.goto('https://localhost:7191/ManagedAttendance?keyword=__NO_SUCH_EMPLOYEE__')
    assert page.locator('tbody td').get_attribute('colspan')=='9'
    assert not errors,errors
    print('PASS live device ID column, known IDs 6/141, device context, pagination, filtering, empty state and mobile; read-only')
    browser.close()
