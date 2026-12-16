"""Exercise replacement UI with intercepted synthetic operations; never delete a real user."""
import copy,json,os,sys,uuid
from pathlib import Path
from urllib.parse import parse_qs,urlparse
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
out=Path('artifacts/face-url-readback/replacement-ui');out.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name,value):
    assert value,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.goto('https://localhost:7191/Account/Login');page.locator('[name=userName]').fill(account['UserName']);page.locator('[name=password]').fill(account['Password']);page.locator('button[type=submit]').click();page.wait_for_url(lambda u:'/Account/Login' not in u)
    if '--live-button' in sys.argv:
        page.goto('https://localhost:7191/Employee/Details/1020?tab=biometrics');page.locator('[data-bio-sync]').wait_for(state='visible');page.locator('[data-bio-sync]').click()
        direct=page.get_by_role('button',name='Thay nhân viên trên máy',exact=True);direct.wait_for(state='visible')
        page.screenshot(path=str(out/'live-footer-button.png'),full_page=True)
        print('PASS live website shows the direct replacement button; no native inspection or deletion submitted')
        browser.close();sys.exit(0)
    inspections={};writes=[];lost=True;device_order=[];profile_fixture=None
    def intercept(route):
        global lost,profile_fixture
        req=route.request;path=urlparse(req.url).path.rsplit('/',1)[-1]
        if path=='Profile':
            if profile_fixture is None:profile_fixture=route.fetch().json()
            data=copy.deepcopy(profile_fixture);data['fingerprints']=[];data['face']=None;data['activeCapture']=None
            data['canRegister']=data['canSync']=data['canDelete']=True
            data['canReplaceDeviceUser']=True
            data['devices']=data['devices'][:2]
            device_order[:]=[d['id'] for d in data['devices']]
            for i,d in enumerate(data['devices'],1):d.update(name=f'May mo phong {i}',canSync=True,online=True)
            route.fulfill(json=data);return
        if path=='InspectReplacement':
            body=parse_qs(req.post_data);device=int(body['deviceId'][0]);op=inspections.setdefault(device,str(uuid.uuid4()))
            route.fulfill(json={'id':op,'state':'Completed','kind':'InspectDeviceUser','busy':False,'message':'Synthetic inspection completed'});return
        if path=='ReplacementPreview':
            op=parse_qs(urlparse(req.url).query)['id'][0];device=next(k for k,v in inspections.items() if v==op)
            route.fulfill(json={'id':op,'deviceId':device,'code':'22','oldName':'Pham Hong Thai','newName':'Tran Thi Hao','fingerprints':0,'face':False,'unsupported':0});return
        if path=='ReplaceDeviceUser':
            body=parse_qs(req.post_data);writes.append(body)
            if lost:
                lost=False;route.fulfill(status=503,json={'message':'Synthetic lost response'});return
            route.fulfill(json={'id':str(uuid.uuid4()),'state':'Completed','busy':False,'message':'Synthetic replacement completed'});return
        if req.method=='POST':raise AssertionError('Unexpected real mutation '+path)
        route.continue_()
    context.route('**/EmployeeBiometrics/**',intercept)
    page.goto('https://localhost:7191/Employee/Details/1065?tab=biometrics');page.locator('[data-bio-sync]').wait_for(state='visible');page.locator('[data-bio-sync]').click()
    check('Profile-only synchronization hides sample overwrite consent',not page.locator('[data-bio-sync-overwrite]').is_visible())
    direct=page.get_by_role('button',name='Thay nhân viên trên máy',exact=True)
    direct.wait_for(state='visible')
    check('Whole-user replacement has a directly visible footer button',direct.is_visible())
    page.locator('[data-bio-select-all]').check();direct.click()
    review=page.locator('dialog').filter(has=page.get_by_role('button',name='Xác nhận thay nhân viên',exact=True))
    review.wait_for();approve=review.get_by_role('button',name='Xác nhận thay nhân viên',exact=True)
    check('Review shows actual old/new names, device ID and empty server sample warning','Pham Hong Thai' in review.inner_text() and 'Tran Thi Hao' in review.inner_text() and 'ID 22' in review.inner_text() and 'Server chưa có mẫu' in review.inner_text())
    check('Deletion confirmation is disabled before explicit acknowledgment',approve.is_disabled())
    page.screenshot(path=str(out/'replacement-review.png'),full_page=True)
    page.set_viewport_size({'width':390,'height':844})
    check('Replacement review fits the mobile viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    page.set_viewport_size({'width':1440,'height':1000})
    review.get_by_role('button',name='Hủy',exact=True).click();check('Cancelling review never submits replacement',not writes)
    page.locator('[data-bio-sync-start]').click();review.wait_for()
    review.get_by_label('Thay nhân viên trên May mo phong 2',exact=True).uncheck()
    review.locator('.form-check-input').check();approve.click()
    page.locator('[data-bio-sync-retry]').wait_for(state='visible')
    check('Only reviewed selected device receives explicit whole-profile replacement',len(writes)==1 and writes[0]['confirmReplacement']==['true'] and writes[0]['deviceId']==[str(device_order[0])])
    page.locator('[data-bio-sync-retry]').click();review.wait_for();review.locator('.form-check-input').check();approve.click()
    page.wait_for_function("document.querySelector('[data-bio-sync-progress]').textContent.includes('0 máy cần đối chiếu')")
    check('Lost response reuses the same request ID and exact preview/device',len(writes)==2 and writes[0]['clientRequestId']==writes[1]['clientRequestId'] and writes[0]['previewId']==writes[1]['previewId'] and writes[0]['deviceId']==writes[1]['deviceId'])
    page.screenshot(path=str(out/'replacement-result.png'),full_page=True)
    check('No unhandled browser errors',not errors);page.goto('about:blank');context.unroute_all(behavior='wait');browser.close()
(out/'results.json').write_text(json.dumps({'passed':len(checks),'checks':checks},ensure_ascii=False,indent=2),encoding='utf-8')
