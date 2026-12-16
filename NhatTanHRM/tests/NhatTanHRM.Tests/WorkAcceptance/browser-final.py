"""Focused checks for the final MyWork changes, against the running isolated SQL/Identity host."""
import json, os
from pathlib import Path
from playwright.sync_api import sync_playwright, expect

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base=os.environ['WORK_ACCEPTANCE_URL'].rstrip('/')
out=Path('artifacts/work-acceptance'); checks=[]
def check(name, value):
    assert value, name
    checks.append(name)
    print('PASS:', name, flush=True)

with sync_playwright() as p:
    expect.set_options(timeout=60000)
    browser=p.chromium.launch(channel='msedge', headless=True)
    page=browser.new_page(viewport={'width':1366,'height':768})
    page.set_default_timeout(60000)
    errors=[]; page.on('pageerror',lambda e:errors.append(str(e)))
    token=page.request.get(base+'/__fixture/token').json()
    login=page.request.post(base+'/Account/Login',form={'userName':'owner','password':os.environ['WORK_ACCEPTANCE_PASSWORD']},headers={'RequestVerificationToken':token})
    check('Browser signs in with actual Identity cookie',login.ok)
    page.goto(base+'/MyWork',wait_until='networkidle')
    check('No More spaces button or personal heading',page.get_by_role('button',name='Xem thêm không gian').count()==0 and page.locator('.ws-heading').count()==0)
    check('Advanced filters temporarily hidden',not page.locator('.wm-advanced-panel').is_visible())
    check('Filter and clear buttons removed',page.locator('.wm-toolbar button').count()==0)
    labels=page.locator('.wm-summary .wm-metric span').all_text_contents()
    check('Status summaries use requested order',labels==['Tổng','Chưa làm','Đang làm','Đang vướng mắc','Tạm dừng','Chờ nghiệm thu','Hoàn thành','Quá hạn','Đã hủy'])
    check('Old folder and people icons restored',page.locator('.wm-space-tabs>a .bi-folder2-open').count()==1 and page.locator('.ws-tab>a .bi-people').count()>0)
    check('Workspace pin buttons removed',page.locator('.ws-pin').count()==0)
    page.evaluate('window.__acceptanceMarker=1')
    scope_counts=page.locator('.wm-summary .wm-metric strong').all_text_contents()
    with page.expect_response(lambda r:'/MyWork?' in r.url and r.request.headers.get('x-work-list')=='1') as result:
        page.locator('.wm-toolbar select[name=status]').select_option('Blocked')
    check('Changing status filters through AJAX',result.value.ok and page.evaluate('window.__acceptanceMarker')==1)
    selected=page.locator('.wm-summary a.active')
    expect(selected).to_have_count(1)
    check('Selected status has a colored background',selected.get_attribute('aria-current')=='true' and selected.evaluate('(el)=>getComputedStyle(el).backgroundColor')=='rgb(254, 226, 226)' and 'Blocked' in selected.get_attribute('href'))
    check('Status filter preserves Total and all summary counts',page.locator('.wm-summary .wm-metric strong').all_text_contents()==scope_counts)
    check('List total follows the selected status',page.locator('.wm-viewbar>span').inner_text().split()[0]==scope_counts[3])
    with page.expect_response(lambda r:'/MyWork?' in r.url and r.request.headers.get('x-work-list')=='1'):
        page.locator('.wm-toolbar select[name=status]').select_option('')
    for name,status in [('Đang vướng mắc','Blocked'),('Tạm dừng','OnHold'),('Đã hủy','Cancelled'),('Tổng','')]:
        with page.expect_response(lambda r:'/MyWork?' in r.url and r.request.headers.get('x-work-list')=='1') as result:
            page.locator('.wm-summary a').filter(has=page.get_by_text(name,exact=True)).click()
        expect(page.locator('.wm-summary a.active')).to_have_count(1)
        expect(page.locator('.wm-toolbar select[name=status]')).to_have_value(status)
        check('Click status summary '+name,result.value.ok and page.evaluate('window.__acceptanceMarker')==1)
        check('Summary counts remain fixed for '+name,page.locator('.wm-summary .wm-metric strong').all_text_contents()==scope_counts)
    tools=page.locator('#wmGroupTools');tools.locator('summary').click()
    create=tools.locator('form').first
    group='E2E-'+os.urandom(4).hex()
    create.locator('[name=Name]').fill(group)
    with page.expect_response(lambda r:'/MyWork/CreateGroup' in r.url and r.request.method=='POST') as result:
        create.locator('button').click()
    check('Personal group create returns AJAX JSON',result.value.ok and result.value.json()['id']>0)
    group_id=result.value.json()['id']
    form=page.locator('.wm-group-autosave').filter(has=page.locator('input[name=id][value="'+str(group_id)+'"]'))
    expect(form).to_have_count(1)
    check('Personal group has no Save button',form.locator('button').count()==0)
    original=form.locator('[name=rowVersion]').input_value()
    with page.expect_response(lambda r:'/MyWork/UpdateGroup' in r.url and r.request.method=='POST') as result:
        form.locator('[name=Name]').fill(group+' renamed')
        form.locator('[name=Name]').press('Tab')
    check('Group automatically saves on change',result.value.ok and result.value.json()['rowVersion']!=original)
    expect(form.locator('.wm-group-save-status')).to_have_text('Đã lưu')
    expect(form.locator('[name=rowVersion]')).not_to_have_value(original)
    with page.expect_response(lambda r:'/MyWork/UpdateGroup' in r.url and r.request.method=='POST') as result:
        form.locator('[name=isCollapsed]').check()
    check('Second group save uses fresh RowVersion',result.value.ok)
    expect(form.locator('.wm-group-save-status')).to_have_text('Đã lưu')
    check('AJAX group actions preserve document',page.evaluate('window.__acceptanceMarker')==1)
    page.wait_for_load_state('networkidle')
    task=page.locator('.wm-status-button[data-status=InProgress]').first
    task_id=task.get_attribute('data-task-id')
    task.scroll_into_view_if_needed()
    page.evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))')
    task.click()
    page.locator('.wm-status-menu .status-blocked').click()
    page.locator('dialog.wm-status-dialog textarea').fill('SQL browser acceptance')
    with page.expect_response(lambda r:'/MyWork/ChangeStatus' in r.url and r.request.method=='POST') as result:
        page.locator('dialog.wm-status-dialog button[value=save]').click()
    check('Row status changes to Blocked through SQL endpoint',result.value.ok and result.value.json()['status']=='Blocked')
    task=page.locator('.wm-status-button[data-task-id="'+task_id+'"]')
    expect(task).to_have_attribute('data-status','Blocked')
    page.wait_for_load_state('networkidle')
    task.scroll_into_view_if_needed()
    page.evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))')
    task.click()
    with page.expect_response(lambda r:'/MyWork/ChangeStatus' in r.url and r.request.method=='POST') as result:
        page.locator('.wm-status-menu .status-inprogress').click()
    check('Row status returns to InProgress with fresh RowVersion',result.value.ok and result.value.json()['status']=='InProgress')
    expect(page.locator('.wm-status-button[data-task-id="'+task_id+'"]')).to_have_attribute('data-status','InProgress')
    page.wait_for_load_state('networkidle')
    page.locator('#wmRefreshArea').evaluate('(el)=>el.scrollTo(0,0)')
    page.evaluate('window.scrollTo(0,0)')
    page.screenshot(path=str(out/'final-desktop.png'),full_page=True)
    page.set_viewport_size({'width':390,'height':844})
    check('Mobile page has no horizontal overflow',page.evaluate('document.documentElement.scrollWidth <= innerWidth'))
    page.screenshot(path=str(out/'final-mobile.png'),full_page=True)
    check('No JavaScript exceptions in changed flows',not errors)
    browser.close()
(out/'browser-final.json').write_text(json.dumps({'checks':checks,'count':len(checks)},ensure_ascii=False,indent=2),encoding='utf-8')
