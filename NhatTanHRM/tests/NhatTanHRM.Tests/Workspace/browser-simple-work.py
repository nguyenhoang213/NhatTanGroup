"""Local Razor fixture: filter modal, deadline grouping, quick defaults and simple child list."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
out=Path('artifacts/simple-work');out.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name,value):
    assert value,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900},timezone_id='America/Los_Angeles')
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto('http://localhost:5076/MyWork?datePreset=all')
        before=page.locator('.wm-view-switch').bounding_box()
        page.locator('[data-work-filter-open]').click();d=page.locator('.wm-filter-dialog')
        check(f'{width}: filter opens in a modal without moving toolbar',d.is_visible() and page.locator('.wm-view-switch').bounding_box()==before)
        boxes=d.locator('.wm-filter-field>input,.wm-filter-field>select').evaluate_all('(fields)=>fields.map(e=>{const b=e.getBoundingClientRect();return {x:b.x,y:b.y,w:b.width,h:b.height}})')
        check(f'{width}: all filter controls have equal sizes',max(b['w'] for b in boxes)-min(b['w'] for b in boxes)<2 and max(b['h'] for b in boxes)-min(b['h'] for b in boxes)<2)
        if width>767:
            check('Desktop filter rows align in two columns',all(abs(boxes[i]['y']-boxes[i+1]['y'])<2 for i in range(0,len(boxes),2)))
        else:
            check('Mobile filter uses a single column',max(b['x'] for b in boxes)-min(b['x'] for b in boxes)<2)
        requests=[];page.on('request',lambda r:requests.append(r.url) if r.headers.get('x-work-list')=='1' else None)
        original=d.locator('[name=priority]').input_value();d.locator('[name=priority]').select_option('High')
        page.wait_for_timeout(150)
        check(f'{width}: draft filters do not refresh immediately',not requests)
        d.locator('[data-work-filter-close]').first.click();page.wait_for_selector('.wm-filter-dialog[open]',state='hidden')
        page.wait_for_function('(value)=>document.querySelector(".wm-filter-dialog [name=priority]").value===value',arg=original)
        check(f'{width}: cancel restores original filters',d.locator('[name=priority]').input_value()==original)
        page.locator('[data-work-filter-open]').click();d.locator('[name=priority]').select_option('High')
        page.screenshot(path=str(out/f'filters-{width}.png'))
        d.locator('button[type=submit],button:not([type])').last.click()
        page.wait_for_selector('.wm-filter-dialog[open]',state='hidden')
        check(f'{width}: apply updates the URL and closes modal','priority=High' in page.url)
        page.goto('http://localhost:5076/MyWork?datePreset=all')
        control=page.locator('[data-personal-grouping]')
        if width>767:
            a=control.bounding_box();b=page.locator('[data-work-filter-open]').bounding_box()
            page.screenshot(path=str(out/'toolbar.png'))
            print('Toolbar boxes',a,b,flush=True)
            check('Desktop grouping aligns with filter button',abs(a['y']+a['height']/2-b['y']-b['height']/2)<2)
        control.select_option('deadline');page.wait_for_function('document.querySelector(".wm-page").dataset.groupBy==="deadline"')
        check(f'{width}: deadline preference survives reload',page.reload().ok and page.locator('[data-personal-grouping]').input_value()=='deadline')
        control.select_option('source');page.wait_for_function('document.querySelector(".wm-page").dataset.groupBy==="source"')
        page.locator('.wm-quick-add').first.click();quick=page.locator('.wm-quick-form').first
        expected=page.evaluate('new Date(Date.now()+7*3600000).toISOString().slice(0,10)+"T23:59"')
        check(f'{width}: quick deadline uses end of Vietnam day in another browser timezone',quick.locator('[name=DueAt]').input_value()==expected)
        quick.locator('[name=DueAt]').fill('');check(f'{width}: quick deadline remains editable',quick.locator('[name=DueAt]').input_value()=='')
        page.goto('http://localhost:5076/MyWork/Create');f=page.locator('[data-work-composer]');f.locator('[name=Title]').fill('Công việc cha');f.locator('[data-composer-tab=items]').click()
        check(f'{width}: empty composer omits tree and advanced controls',f.locator('[data-composer-select]').count()==0 and f.locator('[data-composer-expand],[data-composer-add=sibling],[data-composer-clone],[data-composer-branch]').count()==0)
        f.locator('[data-composer-add=child]').click();child=page.locator('dialog[open]');child.locator('[name=Title]').fill('Công việc cơ sở')
        picker=child.locator('[name=AssigneeId]').locator('..');picker.locator('.wm-people-trigger').click();picker.locator('.wm-people-option').filter(has_text='Hoàng').click();child.locator('button[type=submit]').click()
        page.wait_for_function('document.querySelectorAll("[data-composer-select]").length===1')
        check(f'{width}: simple child row only offers edit and delete',f.locator('.wm-composer-child-row button').all_text_contents()==['Sửa','Xóa'])
        f.locator('[data-composer-select]').click();child=page.locator('dialog[open]');check(f'{width}: edit reopens full child modal',child.locator('[name=Title]').input_value()=='Công việc cơ sở')
        child.locator('[name=Title]').fill('Đã chỉnh sửa');child.locator('button[type=submit]').click();page.wait_for_function('document.querySelector(".wm-composer-child-row strong").textContent==="Đã chỉnh sửa"')
        check(f'{width}: edit keeps parent intact',f.locator('[name=Title]').input_value()=='Công việc cha')
        page.screenshot(path=str(out/f'children-{width}.png'))
        page.once('dialog',lambda dialog:dialog.accept());f.locator('[data-composer-delete]').click()
        check(f'{width}: deleting child removes only its draft row',f.locator('[data-composer-select]').count()==0 and len(f.evaluate('(f)=>window.workComposer.pack(f)').get('Nodes'))==1)
        page.goto('http://localhost:5076/SystemWork');page.locator('[data-work-filter-open]').click()
        check(f'{width}: project page also uses filter modal',page.locator('.wm-filter-dialog[open]').is_visible())
        check(f'{width}: no JavaScript exceptions',not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed')
