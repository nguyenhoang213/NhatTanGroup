"""Inline deadline UI against the existing RAM Razor fixture; no SQL writes."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
out=root/'artifacts/work-deadline';out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900},timezone_id='America/New_York')
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto('http://localhost:5076/MyWork?datePreset=all')
        trigger=lambda:page.locator('[data-task-row="1"] .wm-deadline-edit')
        check(f'{width}: creator has a deadline edit button',trigger().count()==1)
        original=trigger().get_attribute('data-due-at')
        trigger().click();form=page.locator('#wmDeadlineForm');form.wait_for(state='visible')
        check(f'{width}: clicking date opens only deadline dialog',form.is_visible() and not page.locator('#wmDetailPanel').is_visible())
        check(f'{width}: Vietnam wall time is not shifted by browser timezone',form.locator('[name=DueAt]').input_value()==original)
        check(f'{width}: deadline editor does not submit unrelated task fields',form.locator('[name=Title],[name=AssignedToEmployeeId],[name=Priority]').count()==0)
        form.locator('[name=DueAt]').fill('2026-12-17T18:30')
        with page.expect_request(lambda r:r.method=='POST' and '/SetDeadline' in r.url) as request:
            form.get_by_role('button',name='Lưu',exact=True).click()
        check(f'{width}: AJAX sends CSRF and task version','__RequestVerificationToken' in request.value.post_data and 'RowVersion' in request.value.post_data and request.value.headers.get('x-work-ajax')=='1')
        page.wait_for_function("document.querySelector(`.wm-deadline-edit[data-task-id='1']`).dataset.dueAt==='2026-12-17T18:30'")
        check(f'{width}: list updates date without navigation','datePreset=all' in page.url and '17/12/2026' in trigger().inner_text())
        trigger().click();form.wait_for(state='visible')
        form.locator('[name=DueAt]').fill('2026-12-01T08:00')
        check(f'{width}: date before task start is invalid',not form.locator('[name=DueAt]').evaluate('(e)=>e.checkValidity()'))
        form.locator('[name=DueAt]').fill('2026-12-18T10:00')
        page.route('**/MyWork/SetDeadline',lambda r:r.fulfill(status=409,body='Changed'))
        form.get_by_role('button',name='Lưu',exact=True).click()
        form.locator('[data-deadline-error]').wait_for(state='visible')
        check(f'{width}: concurrency conflict keeps unsaved input',form.locator('[name=DueAt]').input_value()=='2026-12-18T10:00' and form.is_visible())
        page.unroute('**/MyWork/SetDeadline')
        form.get_by_role('button',name='Hủy',exact=True).click()
        check(f'{width}: cancellation leaves saved date unchanged',trigger().get_attribute('data-due-at')=='2026-12-17T18:30')
        trigger().click();form.wait_for(state='visible')
        form.locator('[data-deadline-clear]').click()
        check(f'{width}: optional deadline can be cleared',form.locator('[name=DueAt]').input_value()=='')
        form.get_by_role('button',name='Lưu',exact=True).click()
        page.wait_for_function("document.querySelector(`.wm-deadline-edit[data-task-id='1']`).dataset.dueAt===''")
        check(f'{width}: clear shows No deadline in list','Không hạn' in trigger().inner_text())
        trigger().click();form.wait_for(state='visible');page.screenshot(path=str(out/f'edit-{width}.png'))
        check(f'{width}: editor fits viewport',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        page.goto('http://localhost:5076/MyWork?datePreset=all&fixtureNonCreator=1')
        check(f'{width}: non-creator has no deadline editing control',page.locator('.wm-deadline-edit').count()==0)
        page.goto('http://localhost:5076/MyWork?datePreset=all&fixtureCompleted=1')
        check(f'{width}: completed root has no deadline editing control',page.locator('[data-task-row="1"] .wm-deadline-edit').count()==0)
        check(f'{width}: no JavaScript errors',not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; changes confined to RAM fixture.')
