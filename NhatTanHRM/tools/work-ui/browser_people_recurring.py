"""Compiled Razor and real JS, preview recurrence uses the existing pure policy; no SQL."""
import datetime, os
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
out=root/'artifacts/work-people'
out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900})
        page.route('**/MyWork/SearchEmployees?**',lambda route:route.fulfill(json=[{'id':1,'name':'Nguyễn Như Hoàng','code':'NV001'},{'id':2,'name':'Đỗ Ngọc Anh','code':'NV002'},{'id':3,'name':'Nguyễn Thị Liên','code':'NV003'}]))
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto('http://localhost:5076/MyWork?datePreset=all')
        row=page.locator('[data-task-row="1"]')
        check(f'{width}: one real status cell per task',row.locator('[data-column="status"]').count()==1)
        if width>767:
            check('Desktop title comes before compact status',row.evaluate('(r)=>r.querySelector("[data-column=title]").getBoundingClientRect().x<r.querySelector("[data-column=status]").getBoundingClientRect().x'))
            check('Desktop status stays a small badge',row.locator('.wm-status-button').bounding_box()['width']<=110 and not row.locator('.wm-mobile-status-text').is_visible())
        else:
            check('Mobile keeps its status control',row.locator('.wm-status-button').is_visible() and row.locator('.wm-status-button').bounding_box()['height']>=44)
        page.evaluate('''async()=>{const response=await fetch('/MyWork/RecurringUi');document.querySelector('#wmToolsModalBody').innerHTML=await response.text();document.dispatchEvent(new Event('work-tools-updated'));bootstrap.Modal.getOrCreateInstance(document.querySelector('#wmToolsModal')).show()}''')
        page.wait_for_timeout(350)
        form=page.locator('#wmRecurringForm')
        picker=lambda name:form.locator(f'select[name="{name}"]').locator('..')
        check(f'{width}: all three people fields use the same control',form.locator('.wm-people-trigger').count()==3)
        heights=[picker(name).locator('.wm-people-trigger').bounding_box()['height'] for name in ['AssigneeEmployeeId','ReviewerEmployeeId','Followers']]
        check(f'{width}: people fields have equal heights',max(heights)-min(heights)<1)
        check(f'{width}: existing follower survives enhancement',page.evaluate('new FormData(document.querySelector("#wmRecurringForm")).getAll("Followers")')==['2'])
        followers=picker('Followers');followers.locator('.wm-people-trigger').click()
        followers.locator('.wm-people-search').fill('lien')
        check(f'{width}: accentless search is local and readable',followers.locator('.wm-people-option').count()==1 and 'Liên' in followers.locator('.wm-people-option').inner_text())
        followers.locator('.wm-people-option input').click()
        check(f'{width}: multiple people submit under the original field',page.evaluate('new FormData(document.querySelector("#wmRecurringForm")).getAll("Followers")')==['2','3'])
        followers.locator('.wm-people-search').press('Escape')
        check(f'{width}: escape closes the picker rather than modal',followers.locator('.wm-people-menu').get_attribute('hidden') is not None and page.locator('#wmToolsModal').is_visible())
        reviewer=picker('ReviewerEmployeeId');reviewer.locator('.wm-people-trigger').click()
        reviewer.locator('.wm-people-search').fill('NV003');reviewer.locator('.wm-people-option input').click()
        check(f'{width}: one-person picker updates the native select',form.locator('[name="ReviewerEmployeeId"]').input_value()=='3' and not reviewer.locator('.wm-people-menu').is_visible())
        form.locator('[name="Followers"]').evaluate('(s)=>s.add(new Option("Người mới · NV004",4))')
        page.wait_for_timeout(50)
        check(f'{width}: new search results preserve selections',page.evaluate('new FormData(document.querySelector("#wmRecurringForm")).getAll("Followers")')==['2','3'])
        assignee=picker('AssigneeEmployeeId')
        form.locator('[name="AssigneeEmployeeId"]').evaluate('(s)=>{s.value="";s.dispatchEvent(new Event("change",{bubbles:true}));s.reportValidity()}')
        check(f'{width}: required validation focuses the visible picker',assignee.locator('.wm-people-trigger').get_attribute('aria-invalid')=='true' and assignee.locator('.wm-people-trigger').evaluate('(n)=>document.activeElement===n'))
        assignee.locator('.wm-people-search').fill('NV001');assignee.locator('.wm-people-option input').click()
        page.screenshot(path=str(out/f'people-{width}.png'))
        form.locator('[data-recurring-tab="items"]').click()
        form.locator('[data-recurring-add]').click()
        child=page.locator('dialog[open]')
        child.locator('[name="Title"]').fill('Công việc con thử giao diện')
        child.locator('[name=AssigneeId]').locator('..').locator('.wm-people-trigger').click()
        child.locator('[name=AssigneeId]').locator('..').locator('.wm-people-option').filter(has_text='Hoàng').click()
        child.locator('button[type="submit"]').click()
        check(f'{width}: child task uses the same people picker',form.locator('[data-recurring-tree] .wm-people-trigger').count()==1)
        form.locator('[data-recurring-tree] input[data-node="Title"]').fill('Công việc con thử giao diện')
        form.locator('[data-recurring-tab="repeat"]').click()
        check(f'{width}: weekday controls are visible for daily schedules',form.locator('[data-recurring-weekly]').is_visible())
        form.locator('[name="Weekdays"][value="0"]').check()
        form.locator('[name="Weekdays"][value="4"]').check()
        check(f'{width}: selecting weekdays uses supported weekly recurrence',form.locator('[name="Frequency"]').input_value()=='Weekly')
        form.locator('[name="Interval"]').fill('2')
        with page.expect_response('**/MyWork/PreviewRecurring') as response:
            form.locator('[data-recurring-preview]').click()
        dates=response.value.json()['dates']
        check(f'{width}: preview honors Monday/Friday and two-week spacing',dates[:3]==['2026-12-14','2026-12-18','2026-12-28'] and all(datetime.date.fromisoformat(d).weekday() in [0,4] for d in dates))
        form.locator('[data-recurring-days="weekdays"]').click()
        check(f'{width}: weekday shortcut chooses Monday to Friday',form.locator('[name="Weekdays"]:checked').evaluate_all('(nodes)=>nodes.map(n=>n.value)')==['0','1','2','3','4'])
        form.locator('[data-recurring-days="all"]').click()
        check(f'{width}: full-week shortcut chooses seven days',form.locator('[name="Weekdays"]:checked').count()==7)
        form.locator('[name="Frequency"]').select_option('Monthly')
        check(f'{width}: monthly rules retain their separate day picker',not form.locator('[data-recurring-weekly]').is_visible() and form.locator('[data-recurring-monthly]').is_visible())
        form.locator('[name="Frequency"]').select_option('Weekly')
        page.screenshot(path=str(out/f'weekdays-{width}.png'))
        page.evaluate('document.querySelector("#wmRecurringForm").dataset.dirty="false";bootstrap.Modal.getInstance(document.querySelector("#wmToolsModal")).hide()')
        page.wait_for_timeout(350)
        page.locator('[data-task-row="1"] .wm-open-detail').first.click()
        page.wait_for_selector('#wmDetailPanel .wm-detail')
        page.locator('#wmDetailPanel .wm-detail-tabs a[href="#wm-items"]').click()
        if width>767:
            header=page.locator('#wmDetailPanel .wm-subtree-head').first
            check('Subtask action heading stays on one line',header.locator('span').last.evaluate('(n)=>getComputedStyle(n).whiteSpace')=='nowrap' and header.bounding_box()['height']<=45)
        else:
            check('Mobile detail retains responsive layout',page.evaluate('document.documentElement.scrollWidth<=innerWidth'))
        check(f'{width}: no JavaScript errors',not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; no HRM_DB was opened.')
