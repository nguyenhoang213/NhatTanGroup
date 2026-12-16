"""Offline component fixture: real JS, synthetic HTML, fetch mocked, all network blocked. Not website/SQL acceptance."""
from playwright.sync_api import sync_playwright
from pathlib import Path

listing='''<div class="wm-page" data-detail-url="/MyWork/Details" data-status-url="/MyWork/ChangeStatus" data-delete-url="/MyWork/DeleteTask"><form id="wmKanbanToken"><input name="__RequestVerificationToken" value="token"></form><div class="wm-role-tabs">all</div><div class="wm-summary">2</div><div id="wmRefreshArea"><form class="wm-bulk-form" method="post" action="/MyWork/Bulk"><input name="__RequestVerificationToken" value="token"><input class="wm-select-page" type="checkbox"><span class="wm-selected-count">0</span><select name="Operation"><option value="priority">priority</option></select><input name="Priority" value="High"><button type="submit">bulk</button><div class="wm-bulk-error"></div></form><div class="wm-task-row" data-task-row="10" data-version="v1"><input class="wm-task-select" type="checkbox"><a class="wm-open-detail" href="/MyWork/Details/10">task 10</a></div><a class="wm-open-detail" href="/MyWork/Details/11">task 11</a></div></div><div id="wmDetailBackdrop" hidden></div><aside id="wmDetailPanel" hidden><button id="wmCloseDetail">close</button><button id="wmExpandDetail">expand</button><div id="wmDetailBody"></div></aside>'''
detail='''<article class="wm-detail" data-task-id="10" data-detail-url="/MyWork/Details/10"><h1>Task 10</h1><a class="wm-edit-task" href="/MyWork/Edit/10">edit</a><nav class="wm-detail-tabs"><a href="#wm-overview">overview</a><a href="#wm-checklist">checklist</a></nav><section id="wm-overview"></section><section id="wm-checklist"></section></article>'''
edit='''<form class="wm-task-edit-form" method="post" action="/MyWork/Edit"><input name="Id" value="10"><input name="RowVersion" value="v1"><input name="__RequestVerificationToken" value="token"><input name="Title" value="Task 10"><div class="wm-task-people"><input class="wm-participant-search" data-url="/MyWork/SearchEmployees"><select name="Collaborators" class="wm-collaborators" multiple><option value="1" selected>Selected</option></select><select class="wm-followers" name="Followers" multiple></select></div><button type="submit">save</button></form>'''
checks=0
def check(name,condition):
 global checks
 assert condition,name
 checks+=1;print('PASS:',name)
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True)
 page=browser.new_page(viewport={'width':1100,'height':800})
 page.route('**/*',lambda route:route.fulfill(status=200,content_type='text/html',body=listing) if route.request.url=='https://fixture.invalid/MyWork' else route.abort())
 page.goto('https://fixture.invalid/MyWork')
 page.evaluate('''([listing,detail,edit])=>{window.fixture={listing,detail,edit};window.calls=[];window.fail=true;
 window.fetch=async(url,options={})=>{const path=new URL(url,location.origin).pathname;calls.push({path,method:options.method||'GET',form:options.body?Object.fromEntries(options.body):null});
 if(options.method==='POST'){if(path.endsWith('/Bulk'))return new Response('forbidden',{status:403});return new Response(JSON.stringify({id:10}),{status:window.fail?409:200,headers:{'content-type':'application/json'}});}
 if(path.endsWith('/SearchEmployees'))return new Response(JSON.stringify([{id:2,name:'<img src=x onerror=alert(1)>',code:'Safe'}]),{headers:{'content-type':'application/json'}});
 if(path.endsWith('/Edit/10'))return new Response(edit,{headers:{'content-type':'text/html'}});
 if(path.endsWith('/Details/10')){if(window.slow)return new Promise(resolve=>window.releaseSlow=()=>resolve(new Response(detail)));return new Response(detail);}
 if(path.endsWith('/Details/11'))return new Response(detail.replaceAll('10','11'));
 return new Response(listing);};}''',[listing,detail,edit])
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-management.js')
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-task-editing.js')
 page.locator('.wm-open-detail').first.click();page.wait_for_selector('#wmDetailBody h1')
 check('Details loaded into existing right panel',page.locator('#wmDetailPanel').is_visible() and page.locator('#wmDetailBody h1').inner_text()=='Task 10')
 check('Panel opens with the close control focused', page.locator('#wmCloseDetail').evaluate('(element)=>element===document.activeElement'))
 page.locator('.wm-edit-task').click();page.wait_for_selector('.wm-task-edit-form')
 page.locator('[name=Title]').fill('Unsaved change')
 page.on('dialog',lambda dialog:dialog.dismiss())
 page.locator('#wmCloseDetail').click();check('Discard cancel preserves panel and draft',page.locator('#wmDetailPanel').is_visible() and page.locator('[name=Title]').input_value()=='Unsaved change')
 page.locator('.wm-task-edit-form button').click();page.wait_for_selector('.wm-task-edit-form [role=alert]')
 check('Concurrency conflict keeps typed content',page.locator('[name=Title]').input_value()=='Unsaved change' and not page.locator('.wm-task-edit-form button').is_disabled())
 post=page.evaluate("calls.find(call=>call.method==='POST')")
 check('Edit POST includes task ID, version and CSRF',post['form']['Id']=='10' and post['form']['RowVersion']=='v1' and post['form']['__RequestVerificationToken']=='token')
 page.locator('.wm-participant-search').fill('name');page.wait_for_function("document.querySelector('.wm-followers').options.length===1")
 check('Directory results are text, not executable HTML',page.locator('select img').count()==0 and '<img' in page.locator('.wm-followers option').inner_text())
 check('Lookup preserves already selected participants',page.locator('.wm-collaborators option:checked').count()==1)
 page.evaluate('window.fail=false');page.locator('.wm-task-edit-form button').click();page.wait_for_selector('#wmDetailBody h1')
 check('Successful edit returns to detail without full page navigation',page.locator('#wmDetailPanel').is_visible() and page.locator('#wmDetailBody h1').inner_text()=='Task 10')
 check('Successful edit refreshes list and preserves page context',page.locator('.wm-task-row[data-task-row="10"]').count()==1 and page.url.endswith('/MyWork'))
 page.locator('#wmCloseDetail').click();check('Clean panel closes to list URL',not page.locator('#wmDetailPanel').is_visible() and page.url.endswith('/MyWork'))
 page.locator('.wm-select-page').check();check('Page selection counts exact task IDs',page.locator('.wm-selected-count').inner_text()=='1 công việc')
 page.locator('.wm-bulk-form button').click();page.wait_for_function("document.querySelector('.wm-bulk-error').textContent.length>0")
 bulk=page.evaluate("calls.find(call=>call.path.endsWith('/Bulk'))")
 check('Bulk sends row versions and IDs once',bulk['form']['Items[0].Id']=='10' and bulk['form']['Items[0].RowVersion']=='v1' and 'Items[1].Id' not in bulk['form'])
 check('Bulk denial retains selection for review',page.locator('.wm-task-select').is_checked() and page.locator('.wm-bulk-error').inner_text())
 page.evaluate('window.slow=true');page.locator('.wm-open-detail').first.click();page.wait_for_function('typeof window.releaseSlow==="function"')
 page.locator('.wm-open-detail').last.click();page.wait_for_function("document.querySelector('#wmDetailBody h1')?.textContent==='Task 11'")
 page.evaluate('window.releaseSlow()');page.wait_for_timeout(50)
 check('Slow earlier detail cannot replace newer selection',page.locator('#wmDetailBody h1').inner_text()=='Task 11')
 browser.close()
print(f'PASS: {checks} offline task editing component checks; live Razor/HTTP/SQL NOT RUN.')
