"""Razor UI regression against the local tools/work-ui/preview fixture only; no HRM_DB."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output=Path('artifacts/personal-grouping');output.mkdir(exist_ok=True,parents=True)
base='http://localhost:5076/MyWork?fixtureGrouping=1&datePreset=all'
checks=0
def check(name,value):
    global checks
    assert value,name
    checks+=1
    print('PASS '+name,flush=True)

with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(viewport={'width':1440,'height':1000})
    page=context.new_page();errors=[];page.on('pageerror',lambda error:errors.append(str(error)))
    check('Local Razor page loads',page.goto(base,wait_until='networkidle').status==200)
    select=page.locator('[data-personal-grouping]')
    check('Six grouping options with source default',select.input_value()=='source' and select.locator('option').count()==6)
    check('Source and custom groups have distinct icons',page.locator('[data-display-group="source:1"] .bi-people').count()==1 and page.locator('[data-display-group="personal:1"] .bi-person-workspace').count()==1)
    check('Private tasks have personal-work heading',page.locator('[data-display-group="personal:unassigned"] strong').inner_text()=='Công việc cá nhân')
    check('Every task ID rendered once including children',page.locator('[data-task-row]').evaluate_all('rows=>rows.map(r=>r.dataset.taskRow).sort().join()')=='1,2,3,4,5,6,7')
    check('Source column is hidden',page.locator('.wm-list-head [data-column="source"]').is_hidden())
    check('Source shortcut points to shared space', 'space=shared' in page.locator('[data-display-group="source:1"] .wm-source-shortcut').get_attribute('href'))
    group=page.locator('[data-display-group="source:1"]')
    group.locator('summary').click()
    check('Source group collapses',not group.evaluate('g=>g.open'))
    page.evaluate('window.refreshWorkList()')
    check('AJAX refresh retains collapsed group',not group.evaluate('g=>g.open'))
    page.reload(wait_until='networkidle')
    check('Reload retains collapsed group',not group.evaluate('g=>g.open'))
    group.locator('summary').click()
    page.locator('.wm-page').screenshot(path=str(output/'desktop.png'))
    for mode in ['personal','status','priority','none','source']:
        select.select_option(mode)
        page.wait_for_function('(mode)=>document.querySelector(".wm-page").dataset.groupBy===mode',arg=mode)
        check('AJAX grouping changes to '+mode,select.input_value()==mode)
        check('Grouping keeps original IDs once: '+mode,page.locator('[data-task-row]').count()==7)
        if mode=='none':check('Ungrouped mode has no group headers',page.locator('[data-display-group]').count()==0)
        if mode=='status':check('Source column returns in other grouping',page.locator('.wm-list-head [data-column="source"]').is_visible())
    page.goto(base,wait_until='networkidle')
    check('Saved choice restored on new request',select.input_value()=='source')
    search=page.locator('.wm-search input')
    search.fill('độc lập')
    search.press('Tab')
    page.wait_for_function('document.querySelectorAll("[data-task-row]").length===1')
    check('Search hides empty source groups',page.locator('[data-display-group^="source:"]').count()==0)
    check('Search preserves grouping choice',select.input_value()=='source')
    search.fill('')
    search.press('Tab')
    page.wait_for_function('document.querySelectorAll("[data-task-row]").length===7')
    awaitable=page.request.post('http://localhost:5076/MyWork/UpdateProgress',form={'Id':'7','Progress':'85'})
    check('Only local fixture updates task progress',awaitable.ok)
    page.evaluate('window.refreshWorkList()')
    check('AJAX update refreshes aggregate progress','85%' in page.locator('[data-display-group="personal:unassigned"] summary').inner_text())
    page.goto(base+'&page=2',wait_until='networkidle')
    check('Pagination preserves grouping and original task ID',select.input_value()=='source' and page.locator('[data-task-row]').count()==1 and page.locator('[data-task-row]').get_attribute('data-task-row')=='7')
    page.goto(base,wait_until='networkidle')
    page.set_viewport_size({'width':390,'height':844})
    check('Mobile uses same group identities and task IDs',page.locator('[data-task-row]').count()==7 and page.locator('[data-display-group="source:1"]').count()==1)
    box=select.bounding_box();check('Grouping control fits mobile viewport',box['x']>=0 and box['x']+box['width']<=390)
    page.locator('.wm-page').screenshot(path=str(output/'mobile.png'))
    check('No browser script errors',not errors)
    browser.close()
print(f'PASS {checks} personal grouping browser checks')
