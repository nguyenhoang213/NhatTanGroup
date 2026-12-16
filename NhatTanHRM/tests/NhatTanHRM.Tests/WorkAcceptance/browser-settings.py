"""Only workspace Settings: actual Razor + Identity + SQL test database; no app-wide suite."""
import json, os, re, uuid
from pathlib import Path
from playwright.sync_api import sync_playwright, expect

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ['WORK_ACCEPTANCE_URL'].rstrip('/')
out=Path('artifacts/work-acceptance');checks=[]
def check(name,value):
    assert value,name
    checks.append(name);print('PASS:',name,flush=True)

with sync_playwright() as p:
    expect.set_options(timeout=30000)
    browser=p.chromium.launch(channel='msedge',headless=True)
    page=browser.new_page(viewport={'width':1366,'height':900});page.set_default_timeout(30000)
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.on('console',lambda m:print('BROWSER:',m.text,flush=True) if m.type=='error' else None)
    page.on('dialog',lambda d:d.accept())
    def login(target,actor):
        token=target.request.get(base+'/__fixture/token').json()
        result=target.request.post(base+'/Account/Login',form={'userName':actor,'password':os.environ['WORK_ACCEPTANCE_PASSWORD']},headers={'RequestVerificationToken':token})
        check('Identity login '+actor,result.ok)
    login(page,'owner')
    def post(path,form,expected=200,target=page):
        token=target.request.get(base+'/__fixture/token').json()
        response=target.request.post(base+path,form=form,headers={'RequestVerificationToken':token,'X-Workspace-Settings':'1','X-Requested-With':'XMLHttpRequest'},max_redirects=0)
        check(path+' HTTP '+str(expected),response.status==expected)
        return response
    people=page.request.get(base+'/Workspaces/SearchEmployees?q=P4-').json()
    person=lambda name:next(x['id'] for x in people if x['code']=='P4-'+name)
    name='Settings-'+uuid.uuid4().hex[:8]
    workspace=post('/Workspaces/Create',{'RequestId':str(uuid.uuid4()),'Name':name,'Color':'#dc2626','Icon':'bi-people','Managers':str(person('manager')),'Members':str(person('second')),'MembersCanViewAllTasks':'true'}).json()['id']
    html=page.request.get(base+'/Workspaces/Settings?id='+str(workspace)).text()
    version=re.search(r'data-version="([^"]+)"',html)[1]
    # Set a non-default privacy value to prove that removing its control never rewrites stored data.
    seed={'Id':str(workspace),'RowVersion':version,'DefaultPrivacy':'Restricted','RequireDescription':'true','RequireAcceptance':'true','MembersCanViewAllTasks':'true','MembersCanInviteMembers':'true','MembersCanComment':'true','MembersCanCreateTasks':'true'}
    post('/Workspaces/Configure',seed)
    page.goto(base+'/MyWork?space=shared&workspaceId='+str(workspace),wait_until='networkidle')
    page.evaluate('window.__settingsDocument=1')
    page.locator('.ws-heading button').filter(has_text='Cài đặt').click()
    shell=page.locator('.ws-settings-shell');expect(shell).to_be_visible()
    tabs=shell.locator('[role=tab]')
    check('Exactly four requested settings tabs',tabs.all_text_contents()==['Thông tin chung','Thành viên','Phân quyền','Quy trình công việc'])
    check('Desktop settings width is about 1000px',980<=page.locator('#workspaceModal .modal-dialog').bounding_box()['width']<=1001)
    check('No default privacy control',shell.locator('[name=DefaultPrivacy]').count()==0)
    check('General matches reference: rounded name, color palette, radios',shell.locator('.ws-color-choice').count()==7 and shell.locator('[name=DefaultView][type=radio]').count()==3 and shell.locator('#ws-settings-name').evaluate('(e)=>parseFloat(getComputedStyle(e).borderRadius)')>=20)
    page.screenshot(path=str(out/'settings-general-desktop.png'))
    def tab(label):
        shell.get_by_role('tab',name=label,exact=True).click()
        expect(shell.locator('[role=tabpanel]:visible')).to_have_count(1)
    def save(path):
        with page.expect_response(lambda r:path in r.url and r.request.method=='POST') as result:
            shell.locator('.ws-settings-save').click()
        check('AJAX save '+path,result.value.ok and bool(result.value.headers.get('x-workspace-version')))
        try:expect(shell.locator('.ws-settings-status')).to_have_text('Đã lưu thay đổi')
        except Exception:
            print('SETTINGS_ERROR:',shell.locator('.ws-error').inner_text(),flush=True)
            page.screenshot(path=str(out/'settings-failure.png'))
            raise
        check('Document remains loaded after save',page.evaluate('window.__settingsDocument')==1)
    # A draft in General must survive saving Permissions, and must not hit SQL prematurely.
    shell.locator('[name=Name]').fill(name+' draft')
    tab('Phân quyền')
    check('All 14 existing capabilities displayed',shell.locator('#ws-settings-permissions input[type=checkbox]').count()==14)
    check('Permission checkboxes have two desktop columns',shell.locator('.ws-settings-checks').first.evaluate('(e)=>getComputedStyle(e).gridTemplateColumns.split(" ").length')==2)
    shell.locator('[name=MembersCanComment][type=checkbox]').uncheck()
    save('/Workspaces/Configure')
    expect(shell.locator('[name=MembersCanComment][type=checkbox]')).not_to_be_checked()
    tab('Thông tin chung');expect(shell.locator('[name=Name]')).to_have_value(name+' draft')
    current=page.request.get(base+'/Workspaces/Settings?id='+str(workspace)).text()
    check('Saving permissions does not persist another tab draft',name+' draft' not in current)
    save('/Workspaces/Edit')
    expect(shell.locator('#workspaceModalTitle')).to_contain_text(name+' draft')
    tab('Quy trình công việc')
    expect(shell.locator('[name=RequireDescription][type=checkbox]')).to_be_checked()
    expect(shell.locator('[name=RequireAcceptance][type=checkbox]')).to_be_checked()
    check('Mandatory rules are checked and locked',shell.locator('.ws-mandatory-rule input:checked:disabled').count()==2)
    shell.locator('[name=AllowReopen][type=checkbox]').uncheck()
    save('/Workspaces/Configure')
    tab('Phân quyền');expect(shell.locator('[name=MembersCanComment][type=checkbox]')).not_to_be_checked()
    # Forge out-of-section values: server must merge only the selected section.
    version=shell.get_attribute('data-version')
    response=post('/Workspaces/Configure',{'Id':str(workspace),'RowVersion':version,'section':'permissions','MembersCanInviteMembers':'true','MembersCanComment':'false','RequireDescription':'false','RequireAcceptance':'false','DefaultPrivacy':'Public'})
    post('/Workspaces/Configure',{'Id':str(workspace),'RowVersion':response.headers['x-workspace-version'],'section':'workflow','RequireDescription':'true','RequireAcceptance':'true','RequireCompletedChildren':'false','RequireCancellationReason':'false','MembersCanInviteMembers':'false','DefaultPrivacy':'Public'})
    # Reopen modal with the latest version after deliberate API concurrency probes.
    shell.locator('.modal-footer button[data-bs-dismiss=modal]').click()
    expect(page.locator('#workspaceModal')).not_to_be_visible()
    page.locator('.ws-heading button').filter(has_text='Cài đặt').click();expect(shell).to_be_visible()
    tab('Thành viên')
    expect(shell.locator('.ws-member-role')).to_have_count(3)
    check('Owner, manager and member are distinguished',shell.locator('.ws-member-role').all_text_contents()==['Chủ sở hữu','Quản lý','Thành viên'])
    shell.locator('.ws-member-search').fill('P4-second')
    check('Search filters members by employee code',shell.locator('[data-ws-member]:visible').count()==1)
    shell.locator('.ws-member-search').fill('')
    page.screenshot(path=str(out/'settings-members-desktop.png'))
    shell.locator('.ws-add-member-toggle').click()
    shell.locator('.ws-search').fill('P4-outsider')
    shell.locator('.ws-search-results button').filter(has_text='P4-outsider').click()
    save('/Workspaces/AddMembers')
    expect(shell.locator('[data-ws-member]')).to_have_count(4)
    member=shell.locator('[data-ws-member="'+str(person('second'))+'"]')
    member.locator('.ws-member-menu').click()
    with page.expect_response(lambda r:'/Workspaces/ChangeRole' in r.url and r.request.method=='POST') as result:
        member.get_by_role('button',name='Chỉ định quản lý').click()
    check('Role changes through AJAX',result.value.ok)
    expect(member.locator('.ws-member-role')).to_have_text('Quản lý')
    page.wait_for_load_state('networkidle')
    outsider=shell.locator('[data-ws-member="'+str(person('outsider'))+'"]')
    outsider.locator('.ws-member-menu').click()
    with page.expect_response(lambda r:'/Workspaces/RemoveMember' in r.url and r.request.method=='POST') as result:
        outsider.get_by_role('button',name='Xóa thành viên').click()
    check('Member removal through AJAX',result.value.ok)
    expect(shell.locator('[data-ws-member]')).to_have_count(3)
    # Restricted employee cannot configure even though still a workspace member/manager.
    limited=browser.new_page();login(limited,'second')
    restricted=limited.request.get(base+'/Workspaces/Settings?id='+str(workspace)).text()
    check('Limited system grant produces readonly configuration','data-save-form="ws-settings-permissions"' not in restricted)
    post('/Workspaces/Configure',{'Id':str(workspace),'RowVersion':shell.get_attribute('data-version'),'section':'permissions'},403,target=limited)
    # Stale versions must fail without losing local input or closing the modal.
    tab('Thông tin chung')
    stale=shell.locator('#ws-settings-general [name=RowVersion]').input_value()
    shell.locator('#ws-settings-general [name=RowVersion]').evaluate('(e)=>e.value="AAAA"')
    shell.locator('[name=Description]').fill('Keep this text on save failure')
    with page.expect_response(lambda r:'/Workspaces/Edit' in r.url and r.request.method=='POST') as result:shell.locator('.ws-settings-save').click()
    check('Stale RowVersion is rejected',result.value.status==409)
    expect(shell.locator('[name=Description]')).to_have_value('Keep this text on save failure')
    expect(shell.locator('.ws-error')).not_to_be_empty()
    shell.locator('#ws-settings-general [name=RowVersion]').evaluate('(e,v)=>e.value=v',stale)
    save('/Workspaces/Edit')
    # Archive/restore remain available in General with updated aggregate versions.
    shell.get_by_role('button',name='Lưu trữ không gian',exact=True).click()
    expect(shell.get_by_role('button',name='Khôi phục không gian',exact=True)).to_be_visible()
    shell.get_by_role('button',name='Khôi phục không gian',exact=True).click()
    expect(shell.get_by_role('button',name='Lưu trữ không gian',exact=True)).to_be_visible()
    page.screenshot(path=str(out/'settings-general-desktop.png'))
    tab('Phân quyền');page.screenshot(path=str(out/'settings-permissions-desktop.png'))
    # Header/tabs/footer stay fixed when only the body scrolls.
    before=[shell.locator(s).bounding_box()['y'] for s in ['.modal-header','.ws-settings-tabs','.modal-footer']]
    shell.locator('.ws-settings-body').evaluate('(e)=>e.scrollTop=e.scrollHeight')
    after=[shell.locator(s).bounding_box()['y'] for s in ['.modal-header','.ws-settings-tabs','.modal-footer']]
    check('Only modal body scrolls',before==after)
    page.set_viewport_size({'width':390,'height':844});page.wait_for_timeout(150)
    check('Mobile modal fits viewport',shell.bounding_box()['width']<=390 and page.evaluate('document.documentElement.scrollWidth<=innerWidth'))
    check('Mobile permissions use one column',shell.locator('.ws-settings-checks').first.evaluate('(e)=>getComputedStyle(e).gridTemplateColumns.split(" ").length')==1)
    page.screenshot(path=str(out/'settings-permissions-mobile.png'))
    tab('Thành viên');page.screenshot(path=str(out/'settings-members-mobile.png'))
    check('No JavaScript errors in settings flows',not errors)
    browser.close()
(out/'settings-browser.json').write_text(json.dumps({'workspaceId':workspace,'checks':checks,'count':len(checks)},ensure_ascii=False,indent=2),encoding='utf-8')
