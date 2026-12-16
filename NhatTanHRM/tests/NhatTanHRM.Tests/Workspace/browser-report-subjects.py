"""Real compiled Razor + production JS against the existing RAM feature preview on 6063.
Run the preview with --suite authorization --serve-feature-ui. No Production or SQL access.
"""
import os
from pathlib import Path
from urllib.parse import urlparse, parse_qs
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base='http://127.0.0.1:6063'
Path('artifacts/merged-reports').mkdir(parents=True,exist_ok=True)
checks=0
def check(name,value):
    global checks
    assert value,name
    checks+=1
    print('PASS '+name,flush=True)

with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(viewport={'width':1440,'height':960})
    page=context.new_page();errors=[];mutations=[];subject_queries=[]
    page.on('pageerror',lambda e:errors.append(str(e)))
    def route(request):
        req=request.request;u=urlparse(req.url)
        if req.method not in ('GET','HEAD'):
            mutations.append(u.path);request.abort();return
        if u.path.startswith('/WorkReports/'):
            action=u.path.rsplit('/',1)[1]
            endpoint={'Subject':'work-report-subject','Details':'work-report-detail','Index':'work-reports'}[action]
            if action=='Subject':subject_queries.append(parse_qs(u.query))
            response=context.request.get(base+'/preview/'+endpoint+'?fragment=1&'+u.query,headers=req.headers)
            request.fulfill(response=response);return
        request.continue_()
    page.route('**/*',route)
    for tab,dimension in [('employees','employee'),('workspaces','workspace')]:
        check('Razor report loads '+tab,page.goto(base+'/preview/work-reports?tab='+tab,wait_until='networkidle').status==200)
        link=page.locator('[data-wr-subject].wr-cell-link').first
        row=page.locator('[data-wr-subject-row]').first
        row.focus();page.keyboard.press('Enter' if tab=='employees' else 'Space');page.locator('#wrSubjectTitle').wait_for()
        check('Click opens scoped subject modal '+tab,page.locator('#wrSubject').is_visible() and subject_queries[-1]['drillDimension']==[dimension])
        check('Employee list row is reused including nested children',page.locator('#wrSubject .wm-task-row').count()==3 and page.locator('#wrSubject .wm-child-toggle').count()==1)
        check('Observation has no task mutation controls',page.locator('#wrSubject .wm-row-actions,#wrSubject .wm-status-button,#wrSubject .wm-deadline-edit,#wrSubject .wm-create-open,#wrSubject [draggable=true]').count()==0)
        page.locator('#wrSubject .wm-child-toggle').click()
        check('Child tree can collapse without mutations',page.locator('#wrSubject .wm-children').is_hidden())
        page.locator('#wrSubject .wm-child-toggle').click()
        page.locator('#wrSubject .wm-open-detail').first.click()
        page.locator('#wmDetailBody .wm-detail-heading h1').wait_for()
        check('Task detail opens above the employee modal',page.locator('#wmDetailPanel').is_visible() and page.locator('#wrSubject').get_attribute('inert') is not None)
        check('Task detail is strictly read-only', 'Chỉ xem.' in page.locator('#wmDetailBody').inner_text() and page.locator('#wmDetailBody form,#wmDetailBody .wm-status-button,#wmDetailBody .wm-detail-menu').count()==0)
        page.keyboard.press('Escape');page.wait_for_function("document.getElementById('wmDetailPanel').hidden && !document.getElementById('wrSubject').hasAttribute('inert')")
        check('Closing detail returns to same subject',page.locator('#wrSubject').is_visible() and page.locator('#wrSubject .wm-task-row').count()==3)
        for view,selector in [('board','.wm-kanban-card'),('calendar','.wm-calendar-entry'),('list','.wm-task-row')]:
            page.locator('#wrSubject [data-wr-subject]').filter(has_text={'board':'Bảng trạng thái','calendar':'Theo hạn xử lý','list':'Danh sách'}[view]).click()
            page.locator('#wrSubject '+selector).first.wait_for()
            check('Read-only subject view '+view,page.locator('#wrSubject '+selector).count()==3 and subject_queries[-1]['view']==[view])
        page.locator('[data-wr-subject-status]').select_option('Completed')
        page.wait_for_function("document.querySelector('#wrSubject [data-wr-subject-status]') !== null && !document.getElementById('wrSubject').hasAttribute('aria-busy')")
        check('Status change retains subject scope',subject_queries[-1]['status']==['Completed'] and subject_queries[-1]['drillDimension']==[dimension])
        if tab=='workspaces':page.screenshot(path='artifacts/merged-reports/subject-desktop.png',full_page=True)
        page.keyboard.press('Escape')
        check('Closing subject restores focus',page.locator('#wrSubject').is_hidden() and row.evaluate('(e)=>e===document.activeElement'))
        row.locator('td').last.click(position={'x':5,'y':5});page.locator('#wrSubjectTitle').wait_for()
        check('Clicking row cell background opens subject',page.locator('#wrSubject').is_visible())
        for mode in ['source','group','status','assignee','priority','deadline','none']:
            page.locator('[data-wr-subject-group]').select_option(mode)
            page.wait_for_function("mode=>!document.getElementById('wrSubject').hasAttribute('aria-busy') && document.querySelector('[data-wr-subject-group]')?.value===mode",arg=mode)
            check('Grouping retains every task '+mode,page.locator('#wrSubject .wm-task-row').count()==3 and subject_queries[-1]['groupBy']==[mode])
            if mode=='none':check('No grouping removes group headers',page.locator('#wrSubject .wm-group').count()==0)
        page.locator('#wrSubject [data-wr-subject]').filter(has_text='Bảng trạng thái').click();page.locator('#wrSubject .wm-kanban-card').first.wait_for()
        page.locator('#wrSubject [data-wr-subject]').filter(has_text='Danh sách').click();page.locator('#wrSubject .wm-task-row').first.wait_for()
        check('View changes retain grouping',page.locator('[data-wr-subject-group]').input_value()=='none')
        page.keyboard.press('Escape')
    row=page.locator('[data-wr-subject-row]').first
    row.evaluate("e=>{e.dataset.wrSubjectRow='';e.removeAttribute('tabindex');}")
    row.locator('td').first.click(position={'x':5,'y':5})
    check('Rows without a subject URL do not open a modal',page.locator('#wrSubject').is_hidden())
    page.set_viewport_size({'width':390,'height':844})
    page.goto(base+'/preview/work-reports?tab=employees',wait_until='networkidle')
    page.locator('[data-wr-subject].wr-cell-link').first.click();page.locator('#wrSubjectTitle').wait_for()
    check('Modal fits mobile viewport',page.locator('#wrSubject').bounding_box()['width']<=390 and page.evaluate('document.documentElement.scrollWidth<=innerWidth'))
    page.locator('#wrSubject [data-wr-subject-close]').focus();page.keyboard.press('Shift+Tab')
    check('Keyboard focus remains inside subject',page.evaluate("document.getElementById('wrSubject').contains(document.activeElement)"))
    page.screenshot(path='artifacts/merged-reports/subject-mobile.png',full_page=True)
    check('Browser performs no mutations',not mutations)
    check('No JavaScript exceptions',not errors)
    browser.close()
print(f'PASSED {checks} browser checks',flush=True)
