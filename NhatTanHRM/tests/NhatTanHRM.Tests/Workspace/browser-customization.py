from pathlib import Path
from playwright.sync_api import sync_playwright
import html,json
ids=['title','assignee','creator','due','priority','progress','status','source','actions']
rows=''.join(f'<div data-column-option="{c}"><label><input type="checkbox" checked></label><input type="number" value="{240 if c=="title" else 120}"><button class="wm-column-up">up</button><button class="wm-column-down">down</button></div>' for c in ids)
cells=''.join(f'<span>{c}</span>' for c in ids)
markup=f'''<div class="wm-page" data-can-move="true" data-move-url="https://fixture.invalid/move" data-workspace-version="w1">
<form id="wmKanbanToken"><input value="test-token"></form><form class="wm-toolbar"><input name="keyword" value="filter"><input name="status" value="Todo"></form>
<details id="wmTableOptions" open data-version="v1" data-save-url="https://fixture.invalid/save" data-workspace-id="42" data-tab="all" data-view="list"><div class="wm-column-editor">{rows}</div><button class="wm-save-columns">save</button><div class="wm-preference-message"></div></details>
<div id="wmRefreshArea"><div class="wm-list-head">{cells}</div><details open data-source-group="2"><summary>group</summary><div class="wm-task-row" draggable="true" data-task-row="200" data-version="t1">{cells}</div></details><details open data-source-group="3"><summary>target</summary></details></div></div>'''
checks=0
def check(name,condition):
 global checks
 assert condition,name
 checks+=1;print('PASS:',name)
with sync_playwright() as p:
 browser=p.chromium.launch(headless=True,channel='msedge')
 page=browser.new_page(viewport={'width':1100,'height':800})
 page.route('**/*',lambda route:route.abort()) # No network or application endpoints.
 page.set_content(markup)
 page.add_style_tag(content='.wm-task-row{display:grid;grid-template-columns:var(--wm-columns)}')
 page.add_script_tag(content="window.calls=[];window.fetch=async(url,options)=>{window.calls.push({url,form:Object.fromEntries(options.body)});return {ok:!window.fail,status:window.fail?409:200,json:async()=>({rowVersion:'v2'})};};")
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/workspace-customization.js')
 check('All nine column cells assigned stable identifiers',page.locator('.wm-task-row>[data-column]').count()==9)
 page.locator('[data-column-option=source] input[type=checkbox]').uncheck()
 page.locator('[data-column-option=assignee] input[type=number]').fill('190')
 page.locator('[data-column-option=source] .wm-column-up').click()
 page.locator('.wm-save-columns').click()
 page.wait_for_function("document.querySelector('#wmTableOptions').dataset.version==='v2'")
 check('Hidden source column applies to both header and task',page.locator('[data-column=source][hidden]').count()==2)
 call=page.evaluate('window.calls[0]')
 check('Preference save posts CSRF, workspace and expected version',call['form']['__RequestVerificationToken']=='test-token' and call['form']['workspaceId']=='42' and call['form']['rowVersion']=='v1')
 check('Preference save includes current filters',json.loads(call['form']['filterJson'])['keyword']=='filter')
 check('Width change applied safely', abs(page.locator('.wm-task-row>[data-column=assignee]').bounding_box()['width']-190)<.1)
 page.evaluate('window.fail=true')
 page.locator('.wm-save-columns').click()
 page.wait_for_function("document.querySelector('.wm-preference-message').textContent.includes('phiên khác')")
 check('Concurrency conflict retains saved version and displays retry instruction',page.locator('#wmTableOptions').get_attribute('data-version')=='v2')
 page.evaluate("""()=>{const dt=new DataTransfer();document.querySelector('.wm-task-row').dispatchEvent(new DragEvent('dragstart',{bubbles:true,dataTransfer:dt}));document.querySelector('[data-source-group="3"]').dispatchEvent(new DragEvent('drop',{bubbles:true,dataTransfer:dt}));}""")
 page.wait_for_function('window.calls.length===3')
 call=page.evaluate('window.calls[2]')
 check('Group move sends source and both concurrency versions',call['form']['taskVersion']=='t1' and call['form']['rowVersion']=='w1' and call['form']['groupId']=='3')
 check('Failed group move leaves original DOM location',page.locator('[data-source-group="2"] .wm-task-row').count()==1)
 page.screenshot(path='artifacts/workspace-phase2-offline-component.png',full_page=True)
 browser.close()
print(f'PASS: {checks} offline browser component checks; real Razor/SQL/HTTP UI NOT RUN.')
