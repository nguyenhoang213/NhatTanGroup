"""Real component JS, synthetic HTML, mocked fetch; no host, SQL or external network."""
from playwright.sync_api import sync_playwright

checks = 0
def check(name, ok):
 global checks
 assert ok, name
 checks += 1
 print('PASS:', name)

def form(id, action, fields, confirm=''):
 return f'<form id="{id}" action="/MyWork/{action}" class="wm-collaboration-form" data-confirm="{confirm}">{fields}<input name="__RequestVerificationToken" value="csrf" type="hidden"><button>Save</button><div class="wm-collaboration-error" role="alert"></div></form>'

html = form('prefs', 'SaveWorkPreferences', '<input name="Rows[0].RowVersion" value="p1" type="hidden"><select name="Rows[0].Mode"><option>Inbox</option><option>Off</option></select><input name="Rows[0].LeadMinutes" required value="60"><input id="disabled" disabled>') + form('upload', 'UploadWorkspaceDocument', '<input name="workspaceId" value="7" type="hidden"><input name="workspaceVersion" value="w7" type="hidden"><input type="file" name="file" required>') + form('archive', 'SetWorkspaceDocumentState', '<input name="id" value="9"><input name="rowVersion" value="d9"><input name="workspaceVersion" value="w7"><input name="archive" value="true">', 'Archive?') + form('restore', 'RestoreTask', '<input name="id" value="20"><input name="rowVersion" value="t20">', 'Restore?')
with sync_playwright() as p:
 browser = p.chromium.launch(channel='msedge', headless=True)
 page = browser.new_page()
 page.route('**/*', lambda route: route.fulfill(status=200, content_type='text/html', body=html))
 page.goto('https://fixture.invalid/fixture')
 page.evaluate('''() => {
 window.calls=[];window.mode='conflict';window.hold=false;window.release=null;window.confirm=()=>false;
 window.fetch=async(url,options)=>{
 calls.push({url,data:Object.fromEntries([...options.body].map(([k,v])=>[k,v instanceof File?{name:v.name,size:v.size}:v])),headers:options.headers,credentials:options.credentials,multipart:options.body instanceof FormData});
 if(hold)await new Promise(resolve=>window.release=resolve);
 if(mode==='conflict')return new Response('conflict',{status:409});
 if(mode==='expired'){const r=new Response('login');Object.defineProperty(r,'redirected',{value:true});Object.defineProperty(r,'url',{value:'https://fixture.invalid/Account/Login'});return r;}
 if(mode==='html')return new Response('<img src=x onerror=alert(1)>',{status:403});
 if(mode==='text')return new Response('Denied <img src=x>',{status:400});
 if(mode==='network')throw new Error('Network failed');
 return new Response('');};}''')
 page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/work-collaboration.js')
 page.locator('#prefs [name="Rows[0].LeadMinutes"]').fill('90')
 check('Dirty forms request unload warning',page.evaluate("()=>{const e=new Event('beforeunload',{cancelable:true});window.dispatchEvent(e);return e.defaultPrevented}"))
 page.evaluate('hold=true')
 page.locator('#prefs button').click();page.wait_for_function('release!==null')
 check('Controls frozen during request',page.locator('#prefs button').is_disabled())
 page.evaluate("document.querySelector('#prefs').dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}))")
 check('Duplicate submit ignored',page.evaluate('calls.length')==1)
 payload=page.evaluate('calls[0]')
 check('Preference payload contains CSRF and rowversion before freeze',payload['data']['__RequestVerificationToken']=='csrf' and payload['data']['Rows[0].RowVersion']=='p1' and payload['data']['Rows[0].LeadMinutes']=='90')
 check('AJAX uses same origin credentials and multipart',payload['multipart'] and payload['credentials']=='same-origin' and payload['headers']['X-Work-Ajax']=='1')
 page.evaluate('release();hold=false');page.wait_for_function("document.querySelector('#prefs .wm-collaboration-error').textContent.includes('thay đổi')")
 check('409 preserves draft and disabled states',page.locator('#prefs [name="Rows[0].LeadMinutes"]').input_value()=='90' and page.locator('#disabled').is_disabled() and page.locator('#prefs button').is_enabled())
 for mode, message in [('expired','hết hạn'),('html','Không thể lưu'),('text','Denied'),('network','Network failed')]:
  page.evaluate('(mode)=>window.mode=mode',mode);page.locator('#prefs button').click()
  page.wait_for_function('(text)=>document.querySelector("#prefs .wm-collaboration-error").textContent.includes(text)',arg=message)
  check(mode+' preserves draft and renders safe text',page.locator('#prefs [name="Rows[0].LeadMinutes"]').input_value()=='90' and page.locator('#prefs .wm-collaboration-error img').count()==0)
 before=page.evaluate('calls.length');page.locator('#archive button').click();page.locator('#restore button').click()
 check('Archive and restore require confirmation',page.evaluate('calls.length')==before)
 page.evaluate("window.confirm=()=>true;mode='conflict'")
 for id, version in [('archive','d9'),('restore','t20')]:
  page.locator('#'+id+' button').click();page.wait_for_function('(id)=>document.querySelector("#"+id+" button").disabled===false',arg=id)
  check(id+' sends concurrency token and CSRF',page.evaluate('calls.at(-1).data.rowVersion')==version and page.evaluate('calls.at(-1).data.__RequestVerificationToken')=='csrf')
 page.locator('#upload input[type=file]').set_input_files({'name':'report.pdf','mimeType':'application/pdf','buffer':b'pdf fixture'})
 page.locator('#upload button').click();page.wait_for_function("document.querySelector('#upload button').disabled===false")
 payload=page.evaluate('calls.at(-1)')
 check('Upload keeps file and workspace token',payload['data']['file']=={'name':'report.pdf','size':11} and payload['data']['workspaceVersion']=='w7')
 check('Upload failure retains file selection',page.locator('#upload input[type=file]').evaluate('(e)=>e.files[0].name')=='report.pdf')
 page.evaluate("mode='ok';window.confirm=()=>false")
 page.locator('#prefs button').click();page.wait_for_function("document.querySelector('#prefs .wm-collaboration-error').textContent.includes('Đã lưu')")
 check('Success permits keeping other unsaved drafts',page.locator('#upload input[type=file]').evaluate('(e)=>e.files.length')==1 and page.url.endswith('/fixture'))
 page.evaluate('window.confirm=()=>true')
 with page.expect_navigation(wait_until='load'):
  page.locator('#prefs button').click()
 check('Successful save reloads page',page.url.endswith('/fixture'))
 browser.close()
print(f'PASS: {checks} offline collaboration component checks; SQL/HTTP/Razor NOT RUN.')
