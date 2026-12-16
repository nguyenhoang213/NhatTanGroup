"""Server-template replacement choice against RAM fixture with one deliberate conflict."""
import os,json
from pathlib import Path
from urllib.parse import parse_qs
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base='http://localhost:5097';out=Path('artifacts/biometric-overwrite-ui/browser');out.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(viewport={'width':1440,'height':1000});page=context.new_page();errors=[]
    page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto(base+'/bulk?deviceId=1');page.locator('[data-bulk-start]').wait_for();page.locator('[data-bulk-start]').click()
    page.locator('[data-bulk-progress] article').wait_for();page.locator('summary').click()
    replace=page.get_by_role('button',name='Thay bằng mẫu trên server',exact=True);replace.wait_for(timeout=30000)
    check('Conflicting row offers the server-template replacement choice',replace.count()==1)
    page.screenshot(path=str(out/'choice-desktop.png'),full_page=True)
    messages=[];posts=[]
    page.on('request',lambda req:posts.append(req.post_data) if req.method=='POST' and req.url.endswith('/ConfirmBulkOverwrite') else None)
    def cancel(dialog):messages.append(dialog.message);dialog.dismiss()
    page.once('dialog',cancel);replace.click()
    check('Confirmation names employee, device, ID, slot and revision',all(value in messages[0] for value in ['TEST-RAM','Máy mô phỏng 1','ID máy 42','vân tay 1','revision 1']))
    check('Cancelling confirmation sends no replacement request',not posts)
    missing=context.request.post(base+'/EmployeeBiometrics/ConfirmBulkOverwrite',form={})
    check('Replacement requires antiforgery',missing.status==400)
    first=[]
    def lose_once(route):
        first.append(parse_qs(route.request.post_data)['clientRequestId'][0]);route.fetch()
        route.fulfill(status=503,content_type='application/json',body='{"message":"Mất phản hồi thử nghiệm"}')
        page.unroute('**/EmployeeBiometrics/ConfirmBulkOverwrite',lose_once)
    page.route('**/EmployeeBiometrics/ConfirmBulkOverwrite',lose_once)
    page.once('dialog',lambda dialog:dialog.accept());replace.click()
    page.locator('[data-bulk-error]').filter(has_text='Mất phản hồi').wait_for()
    with page.expect_request(lambda req:req.url.endswith('/ConfirmBulkOverwrite')) as repeated:
        page.once('dialog',lambda dialog:dialog.accept());replace.click()
    check('Lost confirmation response reuses the same request ID',parse_qs(repeated.value.post_data)['clientRequestId'][0]==first[0])
    page.locator('[data-bulk-progress]').filter(has_text='Đã xác nhận: 2/2').wait_for(timeout=30000)
    profile=context.request.get(base+'/EmployeeBiometrics/Profile?employeeId=42').json()
    check('Confirmed replacement completes with verified source revision unchanged',profile['fingerprints'][0]['revision']==1 and profile['fingerprints'][0]['devices'][0]['state']=='Synced')
    page.reload();page.locator('[data-bulk-progress] article').wait_for()
    check('Reload shows completion and removes the resolved replacement choice',page.get_by_role('button',name='Thay bằng mẫu trên server',exact=True).count()==0)
    page.set_viewport_size({'width':390,'height':844})
    check('Replacement progress fits mobile viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    page.screenshot(path=str(out/'complete-mobile.png'),full_page=True)
    check('No unhandled browser errors',not errors)
    browser.close()
(out/'results.json').write_text(json.dumps({'passed':len(checks),'checks':checks},ensure_ascii=False,indent=2),encoding='utf-8')
