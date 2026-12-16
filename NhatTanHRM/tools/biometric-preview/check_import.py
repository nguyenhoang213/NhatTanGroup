"""Real MVC/Razor/browser import checks against the RAM-only seeded fixture."""
import json,os
from pathlib import Path
from urllib.parse import parse_qs
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ.get('BIOMETRIC_PREVIEW_BASE','http://localhost:5094')
out=Path('artifacts/biometric-import/browser');out.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    def profile(employee=42):return context.request.get(base+'/EmployeeBiometrics/Profile?employeeId='+str(employee)).json()
    page.goto(base+'/import?employeeId=42&deviceId=1');page.locator('[data-import-read]').wait_for()
    check('Employee import defaults to the selected employee and device',page.locator('[data-import-scope]').input_value()=='employee' and page.locator('[data-import-device]').input_value()=='1')
    page.locator('[data-import-read]').click()
    page.locator('[data-import-progress]').filter(has_text='Đã lấy 1 mẫu').wait_for()
    data=profile()
    check('Stored fingerprint is pulled through real MVC and encrypted service workflow',len(data['fingerprints'])==1 and data['fingerprints'][0]['sourceDeviceId']==1)
    check('Source is verified without creating outbound syncs',len(data['fingerprints'][0]['devices'])==1 and data['fingerprints'][0]['devices'][0]['state']=='Synced')
    page.locator('[data-import-results] summary').click()
    check('Unsupported face capability is shown per slot',page.locator('[data-import-results]').inner_text().find('chưa xác nhận hỗ trợ')>=0)
    page.locator('[data-import-read]').click();page.locator('[data-import-progress]').filter(has_text='1 mẫu đã trùng').wait_for()
    check('Repeated read preserves the existing revision',profile()['fingerprints'][0]['revision']==1)
    posted=[]
    def lose_once(route):
        posted.append(parse_qs(route.request.post_data)['clientRequestId'][0]);route.fetch();route.abort();page.unroute('**/EmployeeBiometrics/Pull',lose_once)
    page.route('**/EmployeeBiometrics/Pull',lose_once)
    page.locator('[data-import-read]').click();page.locator('[data-import-error]').filter(has_text='Mất kết nối').wait_for()
    with page.expect_request(lambda req:req.method=='POST' and req.url.endswith('/EmployeeBiometrics/Pull')) as retry:
        page.locator('[data-import-read]').click()
    page.locator('[data-import-progress]').filter(has_text='1 mẫu đã trùng').wait_for()
    check('Lost-response retry keeps the same request ID',parse_qs(retry.value.post_data)['clientRequestId'][0]==posted[0] and profile()['fingerprints'][0]['revision']==1)
    csrf=context.request.post(base+'/EmployeeBiometrics/Pull',form={'employeeId':42,'deviceId':1,'clientRequestId':'00000000-0000-0000-0000-000000000001'})
    check('Missing antiforgery token is rejected',csrf.status==400)
    page.goto(base+'/import?deviceId=1');page.locator('[data-import-read]').wait_for()
    check('Device entry defaults to full inventory mode',page.locator('[data-import-scope]').input_value()=='all')
    page.locator('[data-import-read]').click();page.locator('[data-import-people] tr').nth(1).wait_for()
    people=page.locator('[data-import-people] tr');check('Inventory is previewed before any employee is created',people.count()==2)
    page.locator('[data-import-code="42"] input[type=checkbox]').uncheck()
    newrow=page.locator('[data-import-code="43"]');newrow.locator('input[type=text]').fill('Phạm Thị Lan')
    page.locator('[data-import-apply]').click();page.locator('[data-import-error]').filter(has_text='đánh dấu xác nhận').wait_for()
    check('New profiles and changed links require explicit review',True)
    page.locator('[data-import-confirm]').check()
    with page.expect_response(lambda response:'/EmployeeBiometrics/ImportUsers?' in response.url) as applied:
        page.locator('[data-import-apply]').click()
    first=applied.value.json()[0];employee=first['employeeId'];operation=first['operation']['id']
    newrow.locator('td').nth(3).filter(has_text='Đã lấy 1 mẫu').wait_for()
    check('Reviewed bulk import creates the new employee and imports the native sample',employee!=42 and profile(employee)['employeeName']=='Phạm Thị Lan' and profile(employee)['fingerprints'][0]['fingerSlot']==2)
    with page.expect_response(lambda response:'/EmployeeBiometrics/ImportUsers?' in response.url) as replayed:
        page.locator('[data-import-apply]').click()
    second=replayed.value.json()[0]
    page.locator('[data-import-progress]').filter(has_text='Đã có kết quả 1/1').wait_for()
    check('Bulk replay returns the existing employee/job',second['employeeId']==employee and second['operation']['id']==operation and profile(employee)['fingerprints'][0]['revision']==1)
    page.goto(base+'/import?employeeId=42&deviceId=2');page.locator('[data-import-read]').wait_for()
    page.locator('[data-import-fingers]').uncheck();page.locator('[data-import-read]').click()
    page.locator('[data-import-progress]').filter(has_text='Đã lấy 1 mẫu').wait_for()
    check('Face-only import reads a stored face from the chosen source',profile()['face']['sourceDeviceId']==2 and profile()['face']['dataFormat']=='FaceModel')
    page.locator('[data-import-device]').select_option('1');page.locator('[data-import-read]').click()
    page.locator('[data-import-progress]').filter(has_text='Đã lấy 0 mẫu').wait_for()
    check('A source without a face does not remove the central face',profile()['face']['sourceDeviceId']==2)
    page.locator('[data-import-device]').select_option('3');page.locator('[data-import-read]').click()
    page.locator('[data-import-progress]').filter(has_text='chờ kết nối').wait_for()
    check('Offline source is durable and preserves already imported data',profile()['face']['revision']==1 and len(profile()['fingerprints'])==1)
    page.locator('[data-import-scope]').select_option('all')
    attempts=[]
    for _ in range(2):
        with page.expect_request(lambda req:req.method=='POST' and req.url.endswith('/EmployeeBiometrics/ReadUsers')) as attempted:
            page.locator('[data-import-read]').click()
        attempts.append(parse_qs(attempted.value.post_data)['clientRequestId'][0])
        page.locator('[data-import-error]').filter(has_text='offline').wait_for()
    check('A known failed inventory can be read again with a fresh request ID',attempts[0]!=attempts[1])
    check('Errors are inline status text instead of alert boxes',page.locator('[data-import-error]').get_attribute('role')=='status' and page.locator('[role=alert],.alert-danger').count()==0)
    page.set_viewport_size({'width':390,'height':844})
    check('Import page fits a phone viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    page.screenshot(path=str(out/'import-mobile.png'),full_page=True)
    check('No unhandled browser errors',not errors)
    browser.close()
(out/'import-results.json').write_text(json.dumps({'passed':len(checks),'checks':checks},ensure_ascii=False,indent=2),encoding='utf-8')
