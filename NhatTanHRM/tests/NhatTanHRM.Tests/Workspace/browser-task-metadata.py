"""Real production JS + synthetic HTML/fetch mock. Network blocked; no SQL/server/Razor acceptance."""
from playwright.sync_api import sync_playwright

checks=0
def check(name,ok):
 global checks
 assert ok,name
 checks+=1;print('PASS:',name)

listing='''<div class="wm-page" data-status-url="/MyWork/ChangeStatus" data-detail-url="/MyWork/Details"><form id="wmKanbanToken"><input name="__RequestVerificationToken" value="csrf"></form><div class="wm-role-tabs"></div><div class="wm-summary"></div><div id="wmRefreshArea"><a class="wm-open-detail" href="/MyWork/Details/20">Task</a><div class="wm-kanban"><section class="wm-kanban-column" data-status="InProgress"><a draggable="true" class="wm-kanban-card" data-task-id="20" data-version="v7" data-status="InProgress">Card</a></section><section class="wm-kanban-column" data-status="InProgress" data-custom-status-id="42"></section></div></div></div><div id="wmDetailBackdrop" hidden></div><aside id="wmDetailPanel" hidden><button id="wmCloseDetail">Close</button><button id="wmExpandDetail">Expand</button><div id="wmDetailBody"></div></aside>'''
detail='''<article class="wm-detail" data-task-id="20" data-detail-url="/MyWork/Details/20"><form id="metadata" action="/MyWork/SaveTaskMetadata" method="post"><input name="TaskId" type="hidden" value="20"><input name="RowVersion" type="hidden" value="v7"><input name="__RequestVerificationToken" type="hidden" value="csrf"><input name="Values[1]" type="hidden"><select multiple data-metadata-select="Values[1]"><option value="5">A</option><option value="6">B</option></select><input name="Values[2]" type="hidden"><input type="datetime-local" data-metadata-date="Values[2]"><input name="Values[3]" value="Draft"><select name="Values[4]"><option value="false">Không</option></select><button type="submit">Save</button></form><form id="status" action="/MyWork/ChangeStatus" method="post"><input name="Id" type="hidden" value="20"><input name="RowVersion" type="hidden" value="v7"><input name="__RequestVerificationToken" type="hidden" value="csrf"><input name="Status" type="hidden" value="Todo"><select name="CustomStatusId" data-metadata-status><option value="42" data-status="InProgress">Processing</option></select><button type="submit">Change</button></form><form><input class="wm-dependency-search" data-url="/MyWork/DependencyTasks?taskId=20"><select name="predecessorId"><option value="">Choose</option></select></form></article>'''
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page();page.on('dialog',lambda dialog:dialog.accept())
 page.route('**/*',lambda route:route.fulfill(status=200,content_type='text/html',body=listing) if route.request.url=='https://fixture.invalid/MyWork' else route.abort())
 page.goto('https://fixture.invalid/MyWork')
 page.evaluate('''({listing,detail})=>{
 window.calls=[];window.deny=true;window.hold=false;window.release=null;window.listing=listing;window.detail=detail;
 window.fetch=async(url,options={})=>{
   const path=new URL(url,location.origin).pathname,data=options.body?Object.fromEntries(options.body):null;calls.push({path,data});
   if(options.method==='POST'){
      if(hold)await new Promise(resolve=>window.release=resolve);
      return deny?new Response('conflict',{status:409}):new Response(JSON.stringify({id:20}),{headers:{'content-type':'application/json'}});
   }
   if(path.includes('DependencyTasks'))return new Response(JSON.stringify([{id:8,name:'Predecessor <safe>',code:'CV8'}]),{headers:{'content-type':'application/json'}});
   return new Response(path.includes('/Details/')?detail:listing);
 };}''',dict(listing=listing,detail=detail))
 for script in ['work-task-metadata.js','work-management.js','work-task-editing.js']:page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/'+script)
 page.locator('.wm-open-detail').click();page.wait_for_selector('#metadata')
 page.locator('[data-metadata-select]').select_option(['5','6']);page.locator('[data-metadata-date]').fill('2027-01-01T01:30');page.locator('#metadata button').click();page.wait_for_selector('#metadata [role=alert]')
 posted=page.evaluate("calls.find(c=>c.path.endsWith('/SaveTaskMetadata')&&c.data).data")
 check('Multi-select normalized before delegated FormData snapshot',posted['Values[1]']=='5,6')
 check('Vietnam datetime carries explicit offset',posted['Values[2]']=='2027-01-01T01:30+07:00')
 check('False boolean retained',posted['Values[4]']=='false')
 check('Metadata sends task version and CSRF token',posted['RowVersion']=='v7' and posted['__RequestVerificationToken']=='csrf')
 check('Conflict preserves custom-field draft and restores controls',page.locator('[name="Values[3]"]').input_value()=='Draft' and page.locator('#metadata button').is_enabled())
 page.locator('#status button').click();page.wait_for_selector('#status [role=alert]')
 posted=page.evaluate("calls.find(c=>c.path.endsWith('/ChangeStatus')&&c.data).data")
 check('Custom status carries canonical target and stable custom ID',posted['Status']=='InProgress' and posted['CustomStatusId']=='42')
 page.locator('.wm-dependency-search').fill('Predecessor');page.wait_for_function("document.querySelector('[name=predecessorId]').options.length===2")
 check('Dependency lookup shows the name safely without the task code',page.locator('[name=predecessorId] option[value="8"]').inner_text()=='Predecessor <safe>' and page.locator('[name=predecessorId] safe').count()==0)
 page.locator('#wmCloseDetail').click()
 page.evaluate('window.deny=false;window.hold=true')
 page.evaluate('''()=>{const card=document.querySelector('.wm-kanban-card'),column=document.querySelector('[data-custom-status-id="42"]');card.dispatchEvent(new DragEvent('dragstart',{bubbles:true,dataTransfer:new DataTransfer()}));column.dispatchEvent(new DragEvent('drop',{bubbles:true,dataTransfer:new DataTransfer()}));column.dispatchEvent(new DragEvent('drop',{bubbles:true,dataTransfer:new DataTransfer()}));}''')
 page.wait_for_function('window.release!==null')
 kanban=page.evaluate("calls.filter(c=>c.path.endsWith('/ChangeStatus')&&c.data)")
 check('Kanban custom column submits stable ID and optimistic version',kanban[-1]['data']['CustomStatusId']=='42' and kanban[-1]['data']['RowVersion']=='v7')
 check('Kanban ignores duplicate drop while request pending',len(kanban)==2)
 page.evaluate('window.release()');page.wait_for_function('document.querySelector(".wm-kanban").dataset.bound==="true"')
 check('Kanban refresh rebinds after successful mutation',page.locator('.wm-kanban-card').count()==1)
 # A filters form gets its typed editor after selecting a field, with the previous value removed.
 page.evaluate('''()=>{const form=document.createElement('form');form.innerHTML='<select data-metadata-filter-field name="fieldId"><option value="1">Text</option><option value="2">Select</option></select><input name="fieldValue" value="stale">';form.addEventListener('submit',event=>{event.preventDefault();window.filterPayload=Object.fromEntries(new FormData(form));});document.body.append(form);}''')
 page.locator('[data-metadata-filter-field]').select_option('2')
 check('Changing filter type clears previous typed value',page.evaluate('filterPayload.fieldValue')=='' and page.evaluate('filterPayload.fieldId')=='2')
 browser.close()
print(f'PASS: {checks} offline metadata component checks; SQL/HTTP/Razor NOT RUN.')
