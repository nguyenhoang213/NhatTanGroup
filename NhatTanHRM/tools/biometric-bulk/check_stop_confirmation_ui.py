"""Read-only live UI check: simulate the stop state and intercept the mutation locally."""
import os,json,uuid
from pathlib import Path
from urllib.parse import parse_qs
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
capture_id=str(uuid.uuid4());done=False;dialogs=[];submitted=[]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True)
    page=context.new_page()
    page.goto('https://localhost:7191/Account/Login')
    page.locator('[name=userName]').fill(account['UserName']);page.locator('[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click();page.wait_for_url(lambda url:'/Account/Login' not in url)
    def profile(route):
        response=route.fetch();value=response.json()
        value['activeCapture']=None if done else {'id':capture_id,'kind':'Capture','employeeId':1159,'deviceId':14,'fingerSlot':2,'state':'StopUnconfirmed','message':'Trạng thái mô phỏng kiểm tra giao diện','busy':False,'templateBytes':0,'quality':None,'updatedAt':'2026-12-08T07:00:00Z'}
        route.fulfill(response=response,json=value)
    def confirm(route):
        global done
        submitted.append(parse_qs(route.request.post_data));done=True
        route.fulfill(json={'id':str(uuid.uuid4()),'kind':'ConfirmStopped','state':'Completed','employeeId':1159,'deviceId':14,'fingerSlot':2,'busy':False,'message':'Kết quả mô phỏng; không gửi máy chủ','templateBytes':0,'quality':None,'updatedAt':'2026-12-08T07:00:00Z'})
    page.route('**/EmployeeBiometrics/Profile?employeeId=1159',profile)
    page.route('**/EmployeeBiometrics/ConfirmStopped',confirm)
    page.on('dialog',lambda dialog:(dialogs.append(dialog.message),dialog.dismiss()))
    page.goto('https://localhost:7191/Employee/Details/1159?tab=biometrics')
    page.locator('[data-bio-open]').wait_for(state='visible');page.locator('[data-bio-open]').click()
    button=page.locator('[data-bio-confirm-stopped]');button.wait_for(state='visible');button.click()
    page.wait_for_function("document.querySelector('[data-bio-state]').textContent==='Sẵn sàng thu thập'")
    assert not dialogs
    assert len(submitted)==1 and submitted[0]['captureOperationId']==[capture_id] and submitted[0]['confirmOverwrite']==['true']
    assert submitted[0]['deviceId']==['14'] and submitted[0]['fingerSlot']==['2']
    print('PASS stop button sends explicit confirmation without a browser alert; mutation intercepted, real capture/lease unchanged')
    browser.close()
