"""Bulk UI checks against the RAM fixture, never SQL or real devices."""
import os, json, time
from pathlib import Path
from urllib.parse import parse_qs
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ.get('BIOMETRIC_PREVIEW_BASE','http://localhost:5096')
out=Path('artifacts/bulk-sync-review/browser');out.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda error:errors.append(str(error)))
    page.goto(base+'/bulk?deviceId=1');page.locator('[data-bulk-start]').wait_for()
    check('Device link preselects one device',page.locator('[data-bulk-device]').input_value()=='1')
    check('All data types default selected',all(page.locator('[data-bulk-'+kind+']').is_checked() for kind in ['finger','face','card']))
    response=context.request.post(base+'/EmployeeBiometrics/StartBulkSync',form={'deviceId':1,'clientRequestId':'00000000-0000-0000-0000-000000000001'})
    check('Bulk POST requires CSRF',response.status==400)
    posted=[]
    def lose_once(route):
        posted.append(parse_qs(route.request.post_data)['clientRequestId'][0])
        response=route.fetch()
        route.fulfill(status=503,content_type='application/json',body='{"message":"Mất phản hồi thử nghiệm"}')
        page.unroute('**/EmployeeBiometrics/StartBulkSync',lose_once)
    page.route('**/EmployeeBiometrics/StartBulkSync',lose_once)
    page.locator('[data-bulk-start]').click();page.locator('[data-bulk-error]').filter(has_text='Mất phản hồi').wait_for()
    with page.expect_request(lambda req:req.url.endswith('/StartBulkSync')) as replay:
        page.locator('[data-bulk-start]').click()
    check('Lost start response reuses request ID',parse_qs(replay.value.post_data)['clientRequestId'][0]==posted[0])
    page.locator('[data-bulk-progress] article').wait_for()
    page.locator('[data-bulk-progress]').filter(has_text='Đã xác nhận: 1/1').wait_for(timeout=25000)
    check('Profile completes through real coordinator with synthetic transport','Đã xử lý' in page.locator('[data-bulk-progress]').inner_text())
    page.locator('summary').click();check('Employee details show verified status','TEST-RAM' in page.locator('[data-bulk-progress]').inner_text())
    page.screenshot(path=str(out/'bulk-desktop.png'),full_page=True)
    page.reload();page.locator('[data-bulk-progress] article').wait_for()
    check('Reload recovers latest batch',page.locator('[data-bulk-progress] article').count()==1)
    page.locator('[data-bulk-device]').select_option('0');page.locator('[data-bulk-start]').click()
    page.locator('[data-bulk-progress] article').nth(2).wait_for()
    page.locator('[data-bulk-progress]').filter(has_text='Chờ máy: 1').wait_for(timeout=25000)
    check('All devices include durable offline progress',page.locator('[data-bulk-progress] article').count()==3)
    # Options on an active batch must produce a visible inline error.
    page.locator('[data-bulk-device]').select_option('3');page.locator('[data-bulk-face]').uncheck();page.locator('[data-bulk-start]').click()
    page.locator('[data-bulk-error]').filter(has_text='lựa chọn dữ liệu khác').wait_for()
    check('Changed options are reported inline',page.locator('[data-bulk-error]').get_attribute('role')=='status')
    page.set_viewport_size({'width':390,'height':844})
    check('Bulk page fits mobile viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    page.screenshot(path=str(out/'bulk-mobile.png'),full_page=True)
    check('No unhandled browser errors',not errors)
    browser.close()
(out/'bulk-results.json').write_text(json.dumps({'passed':len(checks),'checks':checks},ensure_ascii=False,indent=2),encoding='utf-8')
