"""Local Razor fixture only. No production requests or HRM_DB writes."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path(__file__).resolve().parents[3]
output=root/'artifacts/recurring-fixes';output.mkdir(parents=True,exist_ok=True)
checks=0
def check(name,ok):
    global checks
    assert ok,name
    checks+=1;print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    page=browser.new_page(viewport={'width':1366,'height':900});errors=[]
    page.on('pageerror',lambda error:errors.append(str(error)))
    page.on('dialog',lambda dialog:dialog.accept())
    page.goto('http://localhost:5076/MyWork?datePreset=all',wait_until='networkidle')
    check('Column customization panel is removed',page.get_by_text('Tùy chỉnh cột và chế độ xem',exact=True).count()==0)
    check('Label and field filter panel is removed',page.get_by_text('Lọc nhãn, trường và chế độ hiển thị',exact=True).count()==0)
    check('Grouping still works with hidden column state',page.locator('[data-personal-grouping]').count()==1 and page.locator('#wmTableOptions').is_hidden())
    page.evaluate('''async()=>{
        document.querySelector('#wmToolsModalBody').innerHTML=await (await fetch('/MyWork/RecurringUi')).text();
        bootstrap.Modal.getOrCreateInstance(document.querySelector('#wmToolsModal')).show();
        document.dispatchEvent(new Event('work-tools-updated'));
    }''')
    form=page.locator('#wmRecurringForm');form.wait_for(state='visible')
    check('Legacy 23 hours is displayed without repeating decimals',form.locator('[name=DeadlineValue]').input_value()=='23')
    form.locator('[name=DeadlineUnit]').select_option('clock')
    clock=form.locator('[name=DeadlineTime]')
    check('Clock mode shows an editable time input',clock.is_visible() and clock.get_attribute('type')=='time')
    check('Clock mode hides duration input',form.locator('[name=DeadlineValue]').is_hidden() and form.locator('[name=DeadlineValue]').is_disabled())
    clock.fill('23:00');clock.press('Tab')
    check('Clock note identifies same-day completion','cùng ngày' in form.locator('[data-recurring-deadline-note]').inner_text())
    clock.scroll_into_view_if_needed();page.locator('#wmToolsModal').screenshot(path=str(output/'clock-desktop.png'))
    form.locator('[data-recurring-tab=repeat]').click()
    form.locator('[name=StartTime]').fill('22:00');form.locator('[name=StartTime]').press('Tab')
    form.locator('[data-recurring-tab=info]').click();clock.fill('01:00');clock.press('Tab')
    check('Earlier completion clock clearly indicates the next day','ngày hôm sau' in form.locator('[data-recurring-deadline-note]').inner_text())
    clock.fill('23:00');clock.press('Tab');form.locator('[data-recurring-tab=repeat]').click()
    with page.expect_request('**/PreviewRecurring') as pending:
        form.locator('[data-recurring-preview]').click()
    payload=pending.value.post_data
    check('Preview posts clock mode and HH:mm value','name="DeadlineTime"' in payload and '23:00' in payload and 'clock' in payload)
    check('Disabled duration is excluded from clock submission','name="DeadlineValue"' not in payload)
    form.locator('[data-recurring-tab=info]').click();form.locator('[name=DeadlineUnit]').select_option('hours')
    check('Duration mode remains available and hides clock',form.locator('[name=DeadlineValue]').is_visible() and clock.is_hidden() and clock.is_disabled())
    form.locator('[name=DeadlineUnit]').select_option('clock');page.set_viewport_size({'width':390,'height':844})
    box=clock.bounding_box();check('Clock control fits mobile width',box['x']>=0 and box['x']+box['width']<=390)
    clock.scroll_into_view_if_needed();page.locator('#wmToolsModal').screenshot(path=str(output/'clock-mobile.png'))
    page.evaluate('''async()=>{
        document.querySelector('#wmToolsModalBody').innerHTML=await (await fetch('/MyWork/RecurringManagerUi')).text();
        document.dispatchEvent(new Event('work-tools-updated'));
    }''')
    regenerate=page.locator('.wm-repeat-form').filter(has=page.locator('[name=command][value=regenerate]'))
    check('Manager offers regenerate-today separately from next period',regenerate.count()==1 and page.locator('[name=command][value=now]').count()==1)
    check('Regeneration has CSRF, concurrency and clear confirmation',regenerate.locator('[name=__RequestVerificationToken]').count()==1 and regenerate.locator('[name=rowVersion]').input_value()=='AQ==' and 'đã xóa hoặc hủy' in regenerate.get_attribute('data-confirm'))
    page.goto('http://localhost:5076/MyWork/Details/1',wait_until='networkidle')
    result=page.locator('textarea[name=result]')
    check('Non-review result textarea has no required attribute',result.count()==1 and result.get_attribute('required') is None)
    result.fill('')
    check('Browser accepts empty optional result',result.evaluate('e=>e.checkValidity()'))
    check('Result guidance clearly says optional','không bắt buộc' in page.locator('h2').filter(has_text='Kết quả thực hiện').inner_text())
    check('Task label/custom-field section removed',page.get_by_text('Nhãn và trường tùy chỉnh',exact=True).count()==0)
    page.goto('http://localhost:5076/SystemWork?workspaceId=1',wait_until='networkidle')
    check('System-work customization panel removed',page.get_by_text('Tùy chỉnh cột và chế độ xem',exact=True).count()==0)
    check('No browser errors',not errors)
    browser.close()
print(f'PASS {checks} recurring clock and UI checks')
