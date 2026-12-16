"""Offline create-modal behavior with production JS; no application/SQL/network calls."""
from playwright.sync_api import sync_playwright
listing='''<div class="wm-page"><button class="wm-create-open" data-create-url="/MyWork/Create">create</button><div class="wm-role-tabs"></div><div class="wm-summary"></div><div id="wmRefreshArea"></div></div><div id="wmCreateModal"><div id="wmCreateBody"></div></div><template id="wmQuickTemplate"><form></form></template>'''
form='''<form id="workCreateForm" method="post" action="/MyWork/Create"><input name="__RequestVerificationToken" value="token"><input name="RequestId" value="__request__"><input name="WorkspaceId" value="__workspace__"><input name="Space" value="__space__"><select class="wm-create-workspace" data-create-url="/MyWork/Create"><option value="">Personal</option><option value="42">Space</option></select><input name="Title"><textarea name="Description"></textarea><input name="DueAt" type="datetime-local"><input name="StartAt" type="datetime-local"><input name="Priority" value="Normal"><input id="employeeSearch" data-url="/MyWork/SearchEmployees"><select id="AssignedToEmployeeId" name="AssignedToEmployeeId"><option value="1">Self</option></select><select id="ReviewerEmployeeId" name="ReviewerEmployeeId"><option value="">Creator</option></select><div data-valmsg-summary="true"></div><button type="submit" name="createMode" value="continue">save</button></form>'''
checks=0
def check(name,ok):
 global checks
 assert ok,name
 checks+=1;print('PASS:',name)
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page()
 page.route('**/*',lambda route:route.fulfill(status=200,content_type='text/html',body=listing) if route.request.url=='https://fixture.invalid/MyWork' else route.abort())
 page.goto('https://fixture.invalid/MyWork')
 page.evaluate('''([listing,form])=>{window.calls=[];window.fail=true;window.expired=false;window.shown=false;
 window.testModal={show:()=>window.shown=true,hide:()=>{if(document.getElementById('wmCreateModal').dispatchEvent(new Event('hide.bs.modal',{cancelable:true})))window.shown=false;}};
 window.bootstrap={Modal:{getOrCreateInstance:()=>window.testModal}};
 window.fetch=async(url,options={})=>{const u=new URL(url,location.origin);calls.push({path:u.pathname,form:options.body?Object.fromEntries(options.body):null});
 if(options.method==='POST')return new Response(JSON.stringify(window.fail?{errors:{Title:['Test conflict']}}:{id:10}),{status:window.fail?409:200,headers:{'content-type':'application/json'}});
 if(u.pathname==='/MyWork/Create'){if(window.expired)return new Response('<form id="login"></form>');return new Response(form.replace('__request__',crypto.randomUUID()).replace('__workspace__',u.searchParams.get('workspaceId')||'').replace('__space__',u.searchParams.has('workspaceId')?'shared':'personal'));}
 return new Response(listing);};}''',[listing,form])
 # The module now shares the list owner from work-management.js.
 page.evaluate('window.refreshWorkList=async()=>{}')
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-create.js')
 page.locator('.wm-create-open').click();page.wait_for_selector('#workCreateForm')
 page.locator('[name=Title]').fill('Draft');page.locator('[name=Description]').fill('Keep description');page.locator('[name=DueAt]').fill('2026-12-10T10:00')
 page.locator('.wm-create-workspace').select_option('42');page.wait_for_function("document.querySelector('[name=WorkspaceId]').value==='42'")
 check('Switching workspace preserves text and deadline',page.locator('[name=Title]').input_value()=='Draft' and page.locator('[name=Description]').input_value()=='Keep description' and page.locator('[name=DueAt]').input_value()=='2026-12-10T10:00')
 check('Workspace selection updates actual source payload',page.locator('[name=Space]').input_value()=='shared')
 request_id=page.locator('[name=RequestId]').input_value();page.locator('button[type=submit]').click();page.wait_for_function("document.querySelector('[data-valmsg-summary]').textContent.includes('Test conflict')")
 check('Failed create preserves idempotency key and draft',page.locator('[name=RequestId]').input_value()==request_id and page.locator('[name=Title]').input_value()=='Draft')
 posted=page.evaluate('calls.find(call=>call.form)?.form')
 check('Disabled UI controls do not drop POST fields',posted['Title']=='Draft' and posted['WorkspaceId']=='42' and posted['__RequestVerificationToken']=='token')
 page.evaluate('window.fail=false');page.locator('[name=Title]').fill('Draft corrected')
 check('Editing a rejected field clears server custom validity',page.locator('[name=Title]').evaluate('(e)=>e.validity.valid'))
 page.locator('button[type=submit]').click();page.wait_for_function("document.querySelector('[name=Title]').value===''")
 check('Create-and-continue mints next request key only after success',page.locator('[name=RequestId]').input_value()!=request_id)
 page.locator('[name=Title]').fill('Still draft');page.on('dialog',lambda dialog:dialog.dismiss());page.evaluate('window.testModal.hide()')
 check('Modal discard cancellation preserves draft',page.evaluate('window.shown') and page.locator('[name=Title]').input_value()=='Still draft')
 page.evaluate('window.expired=true');page.locator('.wm-create-workspace').select_option('')
 page.wait_for_selector('#workCreateForm .alert-danger')
 check('Expired session during source switch preserves original form',page.locator('[name=Title]').input_value()=='Still draft' and page.locator('[name=WorkspaceId]').input_value()=='42')
 browser.close()
print(f'PASS: {checks} offline create component checks; live Razor/HTTP/SQL NOT RUN.')
