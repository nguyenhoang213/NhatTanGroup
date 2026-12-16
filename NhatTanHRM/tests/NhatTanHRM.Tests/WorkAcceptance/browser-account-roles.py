import os,json
from pathlib import Path
from playwright.sync_api import sync_playwright,expect
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
out=Path('artifacts/work-acceptance');data=json.loads((out/'account-role-context.json').read_text());base=os.environ['WORK_ACCEPTANCE_URL'].rstrip('/');checks=[]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page(viewport={'width':1440,'height':1000});errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    token=page.request.get(base+'/__fixture/token').json();page.request.post(base+'/Account/Login',form={'userName':'super','password':os.environ['WORK_ACCEPTANCE_PASSWORD']},headers={'RequestVerificationToken':token})
    page.goto(base+'/AccountManagement/Create',wait_until='networkidle');roles=page.locator('select[name=Role]');expect(roles).to_be_enabled();expect(roles).to_have_value('Employee');checks.append('Role dropdown is enabled and defaults to Employee')
    roles.select_option(label=data['roleName']);expect(roles).to_have_value(data['roleName']);checks.append('Custom role from active role groups can be chosen')
    assert page.locator('select[name=Role] option[value="SuperAdmin"]').count()==0;assert page.locator('select[name=Role] option[value="'+data['inactiveName']+'"]').count()==0;checks.append('Protected and inactive roles are excluded')
    page.screenshot(path=str(out/'account-role-create-desktop.png'));page.set_viewport_size({'width':390,'height':844});page.screenshot(path=str(out/'account-role-create-mobile.png'));assert page.evaluate('document.documentElement.scrollWidth<=innerWidth');checks.append('Account role form fits mobile viewport')
    assert not errors;checks.append('No JavaScript errors');browser.close()
(out/'account-role-browser.json').write_text(json.dumps({'count':len(checks),'checks':checks},ensure_ascii=False,indent=2),encoding='utf-8')
for check in checks:print('PASS: '+check,flush=True)
