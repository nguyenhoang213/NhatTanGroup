"""Synthetic HTML + production repeating JS, mocked fetch and blocked network. No real server/SQL/Razor acceptance."""
from playwright.sync_api import sync_playwright
checks=0
def check(name,ok):
 global checks
 assert ok,name
 checks+=1;print('PASS:',name)

html='''<form id="repeat" method="post" action="/MyWork/Schedule" class="wm-repeat-form" data-preview-url="/MyWork/PreviewSchedule">
<input name="Id" type="hidden" value="7"><input name="RowVersion" type="hidden" value="r7"><input name="__RequestVerificationToken" type="hidden" value="csrf"><input name="RequestId" type="hidden" value="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"><input name="TemplateVersionId" type="hidden" value="4"><input name="SourceHash" type="hidden" value="hash4"><input name="Name" required value="Schedule">
<select name="DestinationWorkspaceId" data-repeat-destination><option value="1">Source A</option><option value="2">Source B</option></select><select name="WorkGroupId"><option value="">None</option><option value="7" data-workspace-id="1" selected>Group A</option><option value="8" data-workspace-id="2">Group B</option></select>
<input class="wm-repeat-people-search" data-url="/MyWork/SearchEmployees"><select name="AssigneeEmployeeId"><option value="">Keep source</option></select><select name="ReviewerEmployeeId"><option value="">Keep source</option><option value="3" selected>Reviewer</option></select>
<input name="StartsAtLocal" type="datetime-local" value="2027-01-01T09:00"><select name="TimeZoneId"><option value="Asia/Ho_Chi_Minh">Vietnam</option><option value="America/New_York">New York</option></select><input name="SelectedWeekdays" type="checkbox" value="0" checked><input name="SelectedWeekdays" type="checkbox" value="4" checked><input name="IsPaused" type="checkbox" value="true" checked><input id="original-disabled" name="Ignore" disabled value="x"><div class="wm-repeat-error" role="alert"></div><div class="wm-repeat-preview"></div><button type="button" class="wm-preview-repeat">Preview</button><button id="save">Save</button></form>
<form id="archive" method="post" action="/MyWork/ArchiveTemplate" class="wm-repeat-form" data-confirm="Archive?"><input name="id" type="hidden" value="5"><input name="rowVersion" type="hidden" value="v5"><input name="archive" type="hidden" value="true"><input name="__RequestVerificationToken" type="hidden" value="csrf"><button>Archive</button><div class="wm-repeat-error"></div></form>'''
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page();dialogs=[]
 page.on('dialog',lambda dialog:(dialogs.append(dialog.type),dialog.accept()))
 page.route('**/*',lambda route:route.fulfill(status=200,content_type='text/html',body=html if route.request.url.endswith('/fixture') else '<h1 id="saved">Saved task</h1>'))
 page.goto('https://fixture.invalid/fixture')
 page.evaluate('''()=>{
 window.calls=[];window.mode='conflict';window.hold=false;window.release=null;window.firstLookup=null;window.confirm=()=>false;
 window.fetch=async(url,options={})=>{
  const parsed=new URL(url,location.origin),data=options.body?Object.fromEntries(options.body):null;
  calls.push({path:parsed.pathname,query:parsed.search,data,days:options.body?.getAll('SelectedWeekdays')||[],headers:options.headers});
  if(parsed.pathname.endsWith('SearchEmployees')){
    if(parsed.searchParams.get('q')==='A')return await new Promise(resolve=>window.firstLookup=()=>resolve(new Response(JSON.stringify([{id:8,name:'Old',code:'E8'}]),{headers:{'content-type':'application/json'}})));
    return new Response(JSON.stringify([{id:9,name:'New <safe>',code:'E9'}]),{headers:{'content-type':'application/json'}});
  }
  if(hold)await new Promise(resolve=>window.release=resolve);
  if(parsed.pathname.endsWith('PreviewSchedule'))return new Response(JSON.stringify({occurrences:[{local:'2027-01-01T09:00:00',utc:'2027-01-01T02:00:00Z',timeZone:'Asia/Ho_Chi_Minh <img src=x>'}]}),{headers:{'content-type':'application/json'}});
  if(mode==='conflict')return new Response('conflict',{status:409});
  if(mode==='expired'){const response=new Response('login');Object.defineProperty(response,'redirected',{value:true});Object.defineProperty(response,'url',{value:'https://fixture.invalid/Account/Login'});return response;}
  if(mode==='external')return new Response(JSON.stringify({url:'https://other.invalid/steal'}),{headers:{'content-type':'application/json'}});
  return new Response(JSON.stringify({url:'/MyWork/Details/99'}),{headers:{'content-type':'application/json'}});
 };}''')
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-task-repeating.js')
 check('Groups scoped to initial destination',not page.locator('[name=WorkGroupId] option[value="7"]').evaluate('(e)=>e.hidden') and page.locator('[name=WorkGroupId] option[value="8"]').evaluate('(e)=>e.hidden'))
 page.locator('[name=DestinationWorkspaceId]').select_option('2')
 check('Destination change clears incompatible group and shows matching groups',page.locator('[name=WorkGroupId]').input_value()=='' and not page.locator('[name=WorkGroupId] option[value="8"]').evaluate('(e)=>e.hidden'))
 page.locator('.wm-repeat-people-search').fill('A');page.wait_for_function('firstLookup!==null');page.locator('.wm-repeat-people-search').fill('B');page.wait_for_function('document.querySelector("[name=AssigneeEmployeeId] option[value=\\"9\\"]")!==null')
 page.evaluate('firstLookup()');page.wait_for_timeout(100)
 check('Stale lookup cannot replace newer people',page.locator('[name=AssigneeEmployeeId] option[value="9"]').count()==1 and page.locator('[name=AssigneeEmployeeId] option[value="8"]').count()==0)
 check('Lookup uses current destination',page.evaluate("calls.filter(c=>c.path.endsWith('SearchEmployees')).every(c=>c.query.includes('workspaceId=2'))"))
 check('Lookup labels are text and retained reviewer remains selected',page.locator('[name=AssigneeEmployeeId] option[value="9"]').inner_text()=='New <safe> · E9' and page.locator('[name=ReviewerEmployeeId]').input_value()=='3' and page.locator('[name=AssigneeEmployeeId] safe').count()==0)
 page.locator('[name=AssigneeEmployeeId]').select_option('9');page.locator('.wm-preview-repeat').click();page.wait_for_selector('.wm-repeat-preview li')
 payload=page.evaluate("calls.find(c=>c.path.endsWith('PreviewSchedule'))")
 check('Preview retains pinned version, fingerprint and task version',payload['data']['TemplateVersionId']=='4' and payload['data']['SourceHash']=='hash4' and payload['data']['RowVersion']=='r7')
 check('Preview retains all selected weekdays and timezone',payload['days']==['0','4'] and payload['data']['TimeZoneId']=='Asia/Ho_Chi_Minh')
 check('Preview does not submit a schedule creation',page.evaluate("calls.filter(c=>c.path==='/MyWork/Schedule').length")==0)
 check('Preview markup uses text content and restores controls',page.locator('.wm-repeat-preview img').count()==0 and '<img src=x>' in page.locator('.wm-repeat-preview li').inner_text() and page.locator('#save').is_enabled())
 before=page.evaluate('calls.length');page.locator('#archive button').click();check('Archive requires confirmation before request',page.evaluate('calls.length')==before)
 page.locator('[name=Name]').fill('Draft retained');page.evaluate('hold=true;release=null');page.locator('#save').click();page.wait_for_function('release!==null')
 check('Submitted controls frozen after snapshot',page.locator('[name=Name]').is_disabled() and page.locator('#save').is_disabled())
 page.evaluate('document.querySelector("#repeat").dispatchEvent(new Event("submit",{bubbles:true,cancelable:true}))')
 check('Duplicate submit ignored during pending save',page.evaluate("calls.filter(c=>c.path==='/MyWork/Schedule').length")==1)
 payload=page.evaluate("calls.find(c=>c.path==='/MyWork/Schedule')")
 check('Save sends CSRF, idempotency key and current selections',payload['data']['__RequestVerificationToken']=='csrf' and payload['data']['RequestId']=='aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa' and payload['data']['Name']=='Draft retained' and payload['data']['AssigneeEmployeeId']=='9' and payload['headers']['X-Work-Ajax']=='1')
 page.evaluate('release()');page.wait_for_function("document.querySelector('#repeat .wm-repeat-error').textContent.includes('thay đổi')")
 check('Conflict preserves draft, key and original disabled state',page.locator('[name=Name]').input_value()=='Draft retained' and page.locator('[name=RequestId]').input_value()=='aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa' and page.locator('#save').is_enabled() and page.locator('#original-disabled').is_disabled())
 page.evaluate("hold=false;mode='expired'");page.locator('#save').click();page.wait_for_function("document.querySelector('#repeat .wm-repeat-error').textContent.includes('hết hạn')")
 check('Expired session keeps local content and source fingerprint',page.locator('[name=Name]').input_value()=='Draft retained' and page.locator('[name=SourceHash]').input_value()=='hash4')
 before=page.evaluate('calls.length');page.locator('[name=Name]').fill('');page.locator('#save').click();check('Required fields validated before fetch',page.evaluate('calls.length')==before);page.locator('[name=Name]').fill('Draft retained')
 page.evaluate("mode='external'");page.locator('#save').click();page.wait_for_function("document.querySelector('#repeat .wm-repeat-error').textContent.includes('không hợp lệ')")
 check('Unexpected external result cannot navigate away',page.url.endswith('/fixture'))
 page.evaluate("mode='ok'");page.locator('#save').click();page.wait_for_url('**/MyWork/Details/99');page.wait_for_selector('#saved')
 check('Successful save navigates to authorized task route without false dirty prompt','beforeunload' not in dialogs)
 browser.close()
print(f'PASS: {checks} offline repeating component checks; SQL/HTTP/Razor NOT RUN.')
