"""Synthetic HTML + production JS, fetch mocked, all real network blocked. Not SQL/Razor authorization acceptance."""
from playwright.sync_api import sync_playwright
listing='''<div class="wm-page" data-detail-url="/MyWork/Details"><form id="wmKanbanToken"><input name="__RequestVerificationToken" value="token"></form><div class="wm-role-tabs"></div><div class="wm-summary"></div><div id="wmRefreshArea"><a class="wm-open-detail" href="/MyWork/Details/20">task</a></div></div><div id="wmDetailBackdrop" hidden></div><aside id="wmDetailPanel" hidden><button id="wmCloseDetail">close</button><button id="wmExpandDetail">expand</button><div id="wmDetailBody"></div></aside>'''
checks=0
def check(name,ok):
 global checks
 assert ok,name
 checks+=1;print('PASS:',name)
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True);page=browser.new_page()
 page.route('**/*',lambda route:route.fulfill(status=200,content_type='text/html',body=listing) if route.request.url=='https://fixture.invalid/MyWork' else route.abort())
 page.goto('https://fixture.invalid/MyWork')
 page.evaluate('''listing=>{
 window.calls=[];window.accepted=false;window.pending=false;window.approver=false;window.deny=false;window.due='original';window.quality=false;
 const token='<input name="__RequestVerificationToken" value="token"><input name="TaskId" value="20"><input name="RowVersion" value="t2">';
 window.detail=()=>`<article class="wm-detail" data-task-id="20" data-detail-url="/MyWork/Details/20"><h1>Task</h1><div id="state">${accepted?'Accepted':'Pending'}</div><div id="due">${due}</div>${!accepted?`<form id="accept" method="post" action="/MyWork/AcceptTask">${token}<input name="Accept" value="true"><button type="submit">accept</button></form>`:''}${accepted&&!pending?`<form id="request" method="post" action="/MyWork/RequestOperation">${token}<input name="Kind" value="Extension"><input name="ProposedDueAt" type="datetime-local" required><textarea name="Reason" required></textarea><button type="submit">request</button></form>`:''}${pending?`<div id="pending">Waiting</div>`:''}${pending&&approver?`<form id="decide" method="post" action="/MyWork/DecideOperation">${token}<input name="Id" value="99"><input name="RequestVersion" value="r3"><input name="Approve" value="true"><textarea name="Note"></textarea><button type="submit">approve</button></form>`:''}<form id="transfer"><input class="wm-workflow-people-search" data-url="/MyWork/WorkflowPeople?taskId=20"><select name="ProposedAssigneeEmployeeId" required><option value="">choose</option></select></form><form id="reviewer"><input class="wm-reviewer-search" data-url="/MyWork/SearchEmployees"><select name="reviewerEmployeeId"><option value="">choose</option></select></form>${quality?`<form id="review" method="post" action="/MyWork/ChangeStatus">${token}<input name="Id" value="20"><input name="Status" value="Completed"><select name="Rating" required><option value="">choose</option><option value="5">5 stars</option></select><button type="submit">complete</button></form>`:''}</article>`;
 window.fetch=async(url,options={})=>{let path=new URL(url,location.origin).pathname;let data=options.body?Object.fromEntries(options.body):null;calls.push({path,data});
 if(options.method==='POST'){if(deny)return new Response(JSON.stringify({message:'conflict'}),{status:409,headers:{'content-type':'application/json'}});if(path.endsWith('/AcceptTask'))accepted=true;if(path.endsWith('/RequestOperation'))pending=true;if(path.endsWith('/DecideOperation')){pending=false;due='approved';}return new Response(JSON.stringify({id:20}),{headers:{'content-type':'application/json'}});}
 if(path.includes('WorkflowPeople')||path.includes('SearchEmployees'))return new Response(JSON.stringify([{id:4,name:'Staff',code:'E4'}]),{headers:{'content-type':'application/json'}});
 if(path.includes('/Details/'))return new Response(detail());return new Response(listing);};
 }''',listing)
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-management.js');page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-task-editing.js')
 page.locator('.wm-open-detail').click();page.wait_for_selector('#accept')
 page.locator('#accept button').click();page.wait_for_function("document.querySelector('#state')?.textContent==='Accepted'")
 posted=page.evaluate("calls.find(c=>c.path.endsWith('/AcceptTask')&&c.data).data")
 check('Acceptance form submits current task version and token',posted['TaskId']=='20' and posted['RowVersion']=='t2' and posted['__RequestVerificationToken']=='token' and posted['Accept']=='true')
 check('Acceptance result refreshes panel in place',page.locator('#wmDetailPanel').is_visible() and page.url.endswith('/MyWork'))
 page.locator('#request [name=Reason]').fill('Need time');page.locator('#request [name=ProposedDueAt]').fill('2027-01-01T10:00');page.locator('#request button').click();page.wait_for_selector('#pending')
 posted=page.evaluate("calls.find(c=>c.path.endsWith('/RequestOperation')&&c.data).data")
 check('Extension request sends reason and proposed deadline',posted['Kind']=='Extension' and posted['Reason']=='Need time' and posted['ProposedDueAt']=='2027-01-01T10:00')
 check('Pending fixture retains original deadline',page.locator('#due').inner_text()=='original')
 page.evaluate('window.approver=true');page.locator('.wm-open-detail').click();page.wait_for_selector('#decide')
 page.locator('#decide [name=Note]').fill('Keep note');page.evaluate('window.deny=true');page.locator('#decide button').click();page.wait_for_selector('#decide [role=alert]')
 posted=page.evaluate("calls.find(c=>c.path.endsWith('/DecideOperation')&&c.data).data")
 check('Decision submits both optimistic versions',posted['RowVersion']=='t2' and posted['RequestVersion']=='r3' and posted['Id']=='99')
 check('Conflict keeps decision draft and displayed deadline',page.locator('#decide [name=Note]').input_value()=='Keep note' and page.locator('#due').inner_text()=='original')
 page.evaluate('window.deny=false');page.locator('#decide button').click();page.wait_for_function("document.querySelector('#due')?.textContent==='approved'")
 check('Decision success refreshes detail and list context',page.locator('#wmDetailPanel').is_visible() and page.locator('.wm-open-detail').count()==1)
 page.locator('.wm-workflow-people-search').fill('Staff');page.wait_for_function("document.querySelector('[name=ProposedAssigneeEmployeeId]').options.length===2")
 page.locator('[name=ProposedAssigneeEmployeeId]').select_option('4');check('Transfer lookup uses stable employee IDs with human label',page.locator('[name=ProposedAssigneeEmployeeId]').input_value()=='4' and 'Staff (E4)' in page.locator('[name=ProposedAssigneeEmployeeId]').inner_text())
 page.locator('.wm-reviewer-search').fill('Staff');page.wait_for_function("document.querySelector('[name=reviewerEmployeeId]').options.length===2")
 check('Reviewer reassignment lookup is wired',page.locator('[name=reviewerEmployeeId] option[value="4"]').inner_text()=='Staff (E4)')
 page.on('dialog',lambda dialog:dialog.accept())
 page.evaluate('window.quality=true');page.locator('.wm-open-detail').click();page.wait_for_selector('#review')
 before=page.evaluate('calls.filter(c=>c.data).length');page.locator('#review button').click();check('Quality is required before submitting acceptance of results',page.evaluate('calls.filter(c=>c.data).length')==before)
 page.locator('#review [name=Rating]').select_option('5');page.locator('#review button').click();page.wait_for_function("calls.some(c=>c.path.endsWith('/ChangeStatus')&&c.data?.Rating==='5')")
 check('Quality score travels with task version',page.evaluate("calls.find(c=>c.path.endsWith('/ChangeStatus')&&c.data).data.RowVersion")=='t2')
 browser.close()
print(f'PASS: {checks} offline workflow component checks; real SQL/HTTP/Razor NOT RUN.')
