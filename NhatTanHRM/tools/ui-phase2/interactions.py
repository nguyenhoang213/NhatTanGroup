"""Real MVC views/JS, read-only SQL host. POST replies below are browser simulations only."""
import ast,json,os
from pathlib import Path
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path.cwd();out=root/'docs/UI_REVIEW_PHASE2/interactions';out.mkdir(parents=True,exist_ok=True)
session=json.loads((root/'artifacts/ui-review-work/session.json').read_text())
terms=json.loads((root/'artifacts/ui-review-work/private-redaction.json').read_text())
tree=ast.parse((root/'artifacts/ui-review-work/capture.py').read_text(encoding='utf-8-sig'))
privacy=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='PRIVACY' for t in n.targets))
checks=[];errors=[];posts=[]
def check(name,value):
    checks.append({'name':name,'passed':bool(value)})
    print(('PASS ' if value else 'FAIL ')+name,flush=True)
    assert value,name
def shot(page,name):
    page.wait_for_timeout(400)
    page.evaluate(privacy,terms)
    page.add_style_tag(content='[data-ui-private]{color:transparent!important;text-shadow:none!important;background:#e2e8f0!important}img[data-ui-private]{visibility:hidden!important}')
    page.screenshot(path=str(out/(name+'.png')),full_page=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    actor=next(a for a in session['actors'] if 'SuperAdmin' in a['roles'])
    for label,width,height in [('desktop',1920,1080),('laptop',1366,768),('tablet',820,1180),('mobile',390,844)]:
        context=browser.new_context(viewport={'width':width,'height':height})
        response=context.request.post(session['address']+'/__ui/session',headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['id']))
        assert response.status==204
        page=context.new_page();page.on('pageerror',lambda e:errors.append(str(e)))
        created={'branch':False,'contract-type':False};attempts={'branch':0,'contract-type':0}
        def guard(route):
            path=urlsplit(route.request.url).path
            if route.request.method not in ('GET','HEAD'):
                posts.append({'viewport':label,'path':path,'simulated':True})
                kind={'/Branch/Create':'branch','/ContractType/Create':'contract-type'}.get(path)
                if kind:
                    attempts[kind]+=1
                    if attempts[kind]==1:
                        route.fulfill(status=400,content_type='text/plain; charset=utf-8',body='Tên danh mục đã tồn tại.');return
                    created[kind]=True
                    route.fulfill(status=200,content_type='application/json',body=json.dumps({'success':True,'id':999991}));return
                route.abort();return
            if path in ('/Employee/Create','/EmployeeContract/Create') and any(created.values()):
                response=route.fetch();html=response.text()
                kind='branch' if path=='/Employee/Create' else 'contract-type'
                if created[kind]:
                    import re
                    pattern=r'(<select\b[^>]*data-lookup-kind="'+kind+r'"[^>]*>)([\s\S]*?)(</select>)'
                    html=re.sub(pattern,lambda m:m[1]+m[2]+'<option value="999991">Danh mục nghiệm thu mô phỏng</option>'+m[3],html,count=1)
                route.fulfill(response=response,body=html);return
            route.continue_()
        page.route('**/*',guard)
        # Lookup search, validation errors, single-flight save and preserving a draft.
        page.goto(session['address']+'/Employee/Create',wait_until='networkidle')
        name=page.locator('[name="Employee.LastName"],[name="LastName"]').first
        if not name.count(): name=page.locator('input[type=text]:not([readonly])').first
        name.fill('Dữ liệu đang nhập')
        select=page.locator('select[data-lookup-kind="branch"]').first
        check(label+': branch LookupSelect rendered',select.count()==1)
        box=select.locator('..')
        box.get_by_role('button',name='Tìm chi nhánh',exact=True).click()
        box.locator('.lookup-search').fill('không trùng tên nào')
        check(label+': lookup search filters options',select.locator('option[hidden]').count()>0)
        box.locator('.lookup-search').fill('')
        box.get_by_role('button',name='Tạo chi nhánh',exact=True).click()
        child=page.locator('.lookup-modal.show');child.locator('[name=BranchName]').fill('Danh mục nghiệm thu mô phỏng')
        child.locator('button[type=submit],button:not([type])').last.evaluate('(b)=>{b.click();b.click()}')
        child.locator('[role=alert]').wait_for(state='visible')
        check(label+': duplicate error stays in child modal','tồn tại' in child.locator('[role=alert]').inner_text())
        child.locator('button[type=submit],button:not([type])').last.click()
        page.locator('.lookup-modal').wait_for(state='detached')
        check(label+': new option selected',select.input_value()=='999991')
        check(label+': unsaved parent value preserved',name.input_value()=='Dữ liệu đang nhập')
        check(label+': one POST per save attempt',attempts['branch']==2)
        shot(page,label+'-lookup-selected')
        # Keep the original record modal mounted while a nested lookup creates a contract type.
        page.goto(session['address']+'/EmployeeContract',wait_until='networkidle')
        link=page.locator('a[href*="/EmployeeContract/Create"]').first
        link.click();parent=page.locator('#recordModal.show');parent.wait_for()
        select=parent.locator('select[data-lookup-kind="contract-type"]').first
        select.locator('..').get_by_role('button',name='Tạo loại hợp đồng',exact=True).click()
        child=page.locator('.lookup-modal.show');child.locator('[name=ContractTypeName]').fill('Danh mục nghiệm thu mô phỏng')
        check(label+': parent modal retained and inert',parent.evaluate('(node)=>node.inert'))
        shot(page,label+'-lookup-nested')
        child.locator('button[type=submit],button:not([type])').last.click()
        child.locator('[role=alert]').wait_for(state='visible')
        child.locator('button[type=submit],button:not([type])').last.click()
        page.locator('.lookup-modal').wait_for(state='detached')
        check(label+': parent restored after nested save',parent.is_visible() and not parent.evaluate('(node)=>node.inert'))
        check(label+': nested option selected',select.input_value()=='999991')
        parent.locator('.modal-header .btn-close').click();parent.wait_for(state='hidden')
        # Workspace tabs must leave the original form/search and scroll intact.
        page.goto(session['address']+'/Payroll?year=2026&month=12',wait_until='networkidle')
        page.locator('#payroll-search').fill('Chưa lưu bộ lọc')
        page.locator('[data-workspace-link]').filter(has_text='Thanh toán').click()
        page.locator('[data-workspace-panel]:not([hidden]) #payroll-payments').wait_for()
        page.locator('[data-workspace-link]').filter(has_text='Giải trình').click()
        page.locator('[data-workspace-panel]:not([hidden]) #payroll-inquiries').wait_for()
        page.locator('[data-workspace-link]').filter(has_text='Bảng lương').click()
        check(label+': payroll tab preserves search draft',page.locator('#payroll-search').input_value()=='Chưa lưu bộ lọc')
        check(label+': no outer overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        page.goto(session['address']+'/PayrollPayments?year=2026&month=12',wait_until='networkidle')
        page.locator('[data-workspace-link]').filter(has_text='Bảng lương').click()
        page.locator('[data-workspace-panel]:not([hidden]) #payroll-app').wait_for()
        check(label+': payroll initializes when entered from payments',page.locator('[data-workspace-panel]:not([hidden]) #payroll-search').is_visible())
        # Role editor: collapse/search/group selection/dirty indicator without saving.
        page.goto(session['address']+'/AuthorizationV2/Roles',wait_until='networkidle')
        page.locator('a[href*="/AuthorizationV2/Role/"]').first.click();page.wait_for_load_state('networkidle')
        check(label+': roles and permissions panels',page.locator('.authv2-role-panel').count()==1)
        page.locator('[data-authv2-expand="false"]').click()
        check(label+': collapse permission modules',page.locator('details.authv2-permission-group[open]').count()==0)
        page.locator('#authv2-permission-search').fill('nhân viên')
        check(label+': search opens matching modules',page.locator('details.authv2-permission-group[open]:not([hidden])').count()>0)
        button=page.locator('[data-authv2-group-select="all"]:visible').first
        button.click()
        check(label+': unsaved changes indicated','chưa lưu' in page.locator('#authv2-dirty').inner_text())
        shot(page,label+'-authorization')
        # Closing local filters, expansion and a real read-only day modal if data exists.
        page.on('dialog',lambda dialog:dialog.accept())
        page.goto(session['address']+'/AttendanceClosing?year=2026&month=12',wait_until='networkidle')
        check(label+': approval progress exists',page.locator('[aria-label="Duyệt chốt công hai cấp"]').count()>0)
        details=page.locator('details.ui-advanced').first;details.locator('summary').click()
        page.locator('[data-ac-keyword]').fill('không có nhân viên này')
        check(label+': closing filter works',page.locator('[data-ac-person]:visible').count()==0)
        page.locator('[data-ac-keyword]').fill('')
        day=page.locator('[data-ac-day]:not([disabled])').first
        if day.count():
            day.click();page.locator('.modal.show').wait_for();shot(page,label+'-closing-day')
        check(label+': no JS errors',not errors)
        context.close()
    browser.close()
(out/'results.json').write_text(json.dumps({'checks':checks,'errors':errors,'browserSimulatedPosts':posts,'productionWrites':0},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'checks':len(checks),'errors':len(errors),'simulatedPosts':len(posts)}))
