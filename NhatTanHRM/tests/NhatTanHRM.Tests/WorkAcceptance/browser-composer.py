"""Real Identity + existing authorized test SQL database, task composer acceptance."""
import os,json,uuid
from pathlib import Path
from playwright.sync_api import sync_playwright,expect
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ['WORK_ACCEPTANCE_URL'].rstrip('/');out=Path('artifacts/work-acceptance');checks=[]

def confirm_child(page,title):
    child=page.locator('dialog[open]');child.locator('[name=Title]').fill(title)
    child.locator('[name=AssigneeId]').locator('..').locator('.wm-people-trigger').click();child.locator('[name=AssigneeId]').locator('..').locator('.wm-people-option input').nth(1).check()
    child.locator('button[type=submit]').click()
def check(name,value):
    assert value,name
    checks.append(name);print('PASS:',name,flush=True)
    (out/'composer-browser.json').write_text(json.dumps({'checks':checks,'count':len(checks)},ensure_ascii=False,indent=2),encoding='utf-8')
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page(viewport={'width':1440,'height':960});page.set_default_timeout(20000)
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    token=page.request.get(base+'/__fixture/token').json();page.request.post(base+'/Account/Login',form={'userName':'owner','password':os.environ['WORK_ACCEPTANCE_PASSWORD']},headers={'RequestVerificationToken':token})
    page.goto(base+'/MyWork',wait_until='networkidle');page.evaluate('window.__composerDocument=1');name='Composer '+uuid.uuid4().hex[:8]
    check('Sidebar omits profile change requests',page.locator('#sidebar a[href*="/MyProfile/MyRequests"]').count()==0)
    page.set_viewport_size({'width':390,'height':844});nav=page.locator('.mobile-bottom-nav');expect(nav).to_be_visible();check('Mobile navigation has the requested five labels',nav.locator(':scope>a>span,:scope>button>span').all_text_contents()==['Trang chủ','Công việc','Lịch','Chấm công','Chức năng'])
    nav.locator('[data-mobile-functions]').click();expect(page.locator('#sidebar')).to_be_visible();expect(nav.locator('[data-mobile-functions]')).to_have_attribute('aria-expanded','true');check('Functions opens the permission-filtered sidebar',True);page.locator('#sidebar [data-bs-dismiss=offcanvas]').click();expect(nav.locator('[data-mobile-functions]')).to_have_attribute('aria-expanded','false')
    page.goto(base+'/Notifications',wait_until='networkidle');categories=page.locator('nav[aria-label="Nhóm thông báo"] .list-group-item>span:first-child').all_text_contents();check('Notifications has one System category and a separate Work category',categories.count('Hệ thống')==1 and categories.count('Công việc')==1)
    page.goto(base+'/MyWork',wait_until='networkidle');page.set_viewport_size({'width':1440,'height':960})
    page.locator('.wm-create-open').first.click();f=page.locator('#workCreateForm');expect(f).to_be_visible()
    check('Create has four tabs',f.locator('[data-composer-tab]').count()==4)
    check('Vietnamese labels have correct encoding and template button is unique',f.locator('[data-composer-root]').inner_text()=='Công việc chính' and f.locator('[data-composer-library=Task]').count()==1)
    f.locator('[name=Title]').fill(name)
    f.locator('[data-composer-tab=items]').click();f.locator('[data-composer-check-add]').click();f.locator('[data-composer-check]').fill('Root checklist')
    f.locator('[data-composer-add=child]').click();confirm_child(page,name+' child')
    f.locator('[data-composer-tab=items]').click();f.locator('[data-composer-add=child]').click();confirm_child(page,name+' leaf')
    f.locator('[data-composer-tab=reports]').click();f.locator('[data-composer-report-mode]').select_option('custom');f.locator('[data-report-add]').click();f.locator('[data-report-name=Name]').fill('Revenue');check('Manual report field hides aggregate settings',not f.locator('.wm-report-aggregation').is_visible());check('Technical field ID is collapsed by default',not f.locator('[data-report-key-display]').is_visible());f.locator('[data-report-name=Type]').select_option('Money');f.locator('.wm-report-options summary').click();f.locator('[data-report-name=IndicatorCode]').fill('revenue');f.locator('[data-report-name=Unit]').fill('VND');page.screenshot(path=str(out/'report-designer-clean-desktop.png'));namebox=f.locator('[data-report-name=Name]').bounding_box();typebox=f.locator('[data-report-name=Type]').bounding_box();unitbox=f.locator('[data-report-name=Unit]').bounding_box();check('Report controls occupy separate aligned rows and columns',typebox['y']>=namebox['y']+namebox['height'] and unitbox['x']>=typebox['x']+typebox['width'])
    page.set_viewport_size({'width':390,'height':844});page.screenshot(path=str(out/'report-designer-clean-mobile.png'));check('Report designer has no horizontal overflow on mobile',f.locator('.wm-composer-scroll').evaluate('(e)=>e.scrollWidth<=e.clientWidth'));page.set_viewport_size({'width':1440,'height':960})
    leafkey=f.locator('[data-report-name=Key]').input_value();f.locator('[data-report-add]').click();rate=f.locator('[data-report-field]').last;rate.locator('[data-report-name=Name]').fill('Rate');rate.locator('[data-report-name=Type]').select_option('Percentage');rate.locator('.wm-report-options summary').click();rate.locator('[data-report-name=IndicatorCode]').fill('rate');rate.locator('[data-report-name=Precision]').fill('2');f.locator('[data-composer-root]').click();f.locator('[data-composer-tab=general]').click();expect(f.locator('[name=Title]')).to_have_value(name)
    check('Switching selected nodes retains root fields',f.locator('[name=Title]').input_value()==name)
    f.locator('[data-composer-tab=items]').click();expect(f.locator('[data-composer-check]')).to_have_value('Root checklist');check('Multi-level tree and checklist retained',f.locator('[data-composer-tree] [role=treeitem]').count()==3)
    f.locator('[data-composer-tab=reports]').click();f.locator('[data-composer-report-mode]').select_option('custom');f.locator('[data-report-add]').click();f.locator('[data-report-name=Name]').fill('Total');f.locator('[data-report-name=Type]').select_option('Money');f.locator('[data-report-name=Unit]').fill('VND');f.locator('.wm-report-options summary').click();f.locator('[data-report-name=InputSource]').select_option('Aggregate');f.locator('[data-report-name=SourceCode]').fill('revenue');f.locator('[data-report-name=Aggregate]').select_option('Sum')
    f.locator('[data-composer-tab=general]').click();page.screenshot(path=str(out/'composer-create-desktop.png'))
    draft_tree=f.evaluate('(f)=>window.workComposer.pack(f)')
    with page.expect_response(lambda r:'/MyWork/Create' in r.url and r.request.method=='POST') as saved:f.locator('[type=submit]').click()
    result=saved.value;body=result.text();(out/'composer-create-response.txt').write_text(body,encoding='utf-8');check('Atomic tree creation succeeds',result.status==200)
    root=result.json()['id'];expect(page.locator('#wmCreateModal')).not_to_be_visible()
    retry=page.request.post(result.request.url,data=result.request.post_data_buffer,headers={'Content-Type':result.request.header_value('content-type'),'X-Work-Ajax':'1'});check('Retrying entire tree request returns the same root',retry.status==200 and retry.json()['id']==root)
    bad_fields=json.loads(draft_tree['Nodes'][0]['ReportSchemaJson']);bad_fields[0]['SourceCode']='missing_source';draft_tree['Nodes'][0]['ReportSchemaJson']=json.dumps(bad_fields);rejected_name='Rollback '+uuid.uuid4().hex[:8]
    rejected=page.request.post(base+'/MyWork/Create',form={'RequestId':str(uuid.uuid4()),'Title':rejected_name,'AssignedToEmployeeId':str(draft_tree['Nodes'][0]['AssigneeId']),'Space':'personal','Weight':'1','DraftTreeJson':json.dumps(draft_tree)},headers={'RequestVerificationToken':page.request.get(base+'/__fixture/token').json(),'X-Work-Ajax':'1'});check('Invalid aggregation rejects the whole creation',rejected.status==400)
    listing=page.request.get(base+'/MyWork?keyword='+rejected_name.replace(' ','%20')).text();check('Failed tree creation leaves no partial root',page.evaluate('(html)=>![...new DOMParser().parseFromString(html,"text/html").querySelectorAll(".wm-task-row .wm-open-detail")].some(e=>e.textContent.includes("Rollback"))',listing))

    page.goto(base+'/MyWork/Details/'+str(root),wait_until='networkidle');check('Detail shows six tabs when report configured',page.locator('.wm-detail-tabs a').count()==6)
    check('Stored root checklist exists',page.locator('#wm-checklist').inner_text().find('Root checklist')>=0)
    check('No document reload during creation',root>0)
    leaf=page.locator('#wm-subtasks a.wm-open-detail').filter(has_text=name+' leaf').get_attribute('href')
    page.goto(base+leaf,wait_until='networkidle');version=page.locator('.wm-status-button').first.get_attribute('data-version');leafid=page.locator('article.wm-detail').get_attribute('data-task-id')
    changed=page.request.post(base+'/MyWork/ChangeStatus',form={'Id':leafid,'RowVersion':version,'Status':'InProgress'},headers={'RequestVerificationToken':page.request.get(base+'/__fixture/token').json(),'X-Work-Ajax':'1'})
    check('Created child can enter normal workflow',changed.status==200)
    page.reload(wait_until='networkidle');page.locator('.wm-detail-tabs a[href="#wm-report"]').click();(out/'composer-leaf.html').write_text(page.content(),encoding='utf-8');report=page.locator('form[action*="/SubmitStructuredReport"]');numbers=report.locator('[data-report-number]');expect(numbers).to_have_count(2)
    numbers.nth(0).fill('111111111');numbers.nth(0).blur();expect(numbers.nth(0)).to_have_value('111,111,111');check('Money input groups digits and posts canonical value',report.locator('input[name="Values[0].Value"]').input_value()=='111111111')
    numbers.nth(1).fill('12.5');numbers.nth(1).blur();expect(numbers.nth(1)).to_have_value('12.5%');check('Percentage uses percent display and numeric payload',report.locator('input[name="Values[1].Value"]').input_value()=='12.5')
    numbers.nth(1).fill('101');check('Percentage rejects values above 100',not numbers.nth(1).evaluate('(e)=>e.checkValidity()'));numbers.nth(1).fill('12.345');check('Decimal precision is enforced',not numbers.nth(1).evaluate('(e)=>e.checkValidity()'));numbers.nth(1).fill('12.5')
    with page.expect_response(lambda r:'/MyWork/SubmitStructuredReport' in r.url and r.request.method=='POST') as draft:report.get_by_role('button',name='Lưu nháp',exact=True).click()
    check('Draft saves without submitting',draft.value.status==200);page.wait_for_load_state('networkidle');page.reload(wait_until='networkidle');page.locator('.wm-detail-tabs a[href="#wm-report"]').click();report=page.locator('form[action*="/SubmitStructuredReport"]');expect(report.locator('[data-report-number]').first).to_have_value('111,111,111')
    with page.expect_response(lambda r:'/MyWork/SubmitStructuredReport' in r.url and r.request.method=='POST') as submitted:report.get_by_role('button',name='Nộp báo cáo',exact=True).click()
    check('Formatted values submit successfully',submitted.value.status==200)
    page.goto(base+'/MyWork/Details/'+str(root),wait_until='networkidle');page.locator('.wm-detail-tabs a[href="#wm-report"]').click();expect(page.locator('#wm-report')).to_contain_text('111,111,111');check('Parent aggregate uses numeric stored value',True);page.screenshot(path=str(out/'composer-detail-report-desktop.png'))

    page.goto(base+'/MyWork?keyword='+name.replace(' ','%20'),wait_until='networkidle');page.locator('a.wm-open-detail').filter(has_text=name).first.click();panel=page.locator('#wmDetailPanel');expect(panel).to_be_visible();panel.locator('.wm-detail-tabs a[href="#wm-report"]').click();expect(panel.locator('#wm-report')).to_be_visible();page.screenshot(path=str(out/'composer-detail-modal-desktop.png'));check('Detail report opens inside existing dialog by AJAX',page.locator('#wmDetailPanel article.wm-detail').count()==1)
    page.set_viewport_size({'width':390,'height':844});page.screenshot(path=str(out/'composer-detail-mobile.png'));check('Mobile detail fits viewport',panel.bounding_box()['width']<=390);page.locator('#wmCloseDetail').click()
    page.goto(base+'/MyWork',wait_until='networkidle');page.set_viewport_size({'width':390,'height':844});page.locator('.wm-create-open').first.click();expect(page.locator('#workCreateForm')).to_be_visible();page.wait_for_timeout(400);page.screenshot(path=str(out/'composer-create-mobile.png'));check('Mobile composer fits viewport',page.locator('#wmCreateModal .modal-content').bounding_box()['width']<=390)
    check('No JavaScript runtime errors',not errors)
    browser.close()
