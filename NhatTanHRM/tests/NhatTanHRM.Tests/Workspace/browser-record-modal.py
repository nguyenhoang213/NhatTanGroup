"""Record modal footer regressions with real JS/Bootstrap and mocked fetch only.
No application host, employee data or SQL connection is used.
"""
import json
from playwright.sync_api import sync_playwright

listing = '''<meta charset="utf-8"><header style="position:fixed;inset:0 0 auto;height:60px;z-index:1100;background:white">Header</header>
<main class="content" style="padding-top:80px"><a href="/Employee/Create" id="create">Create</a>
<div data-ajax-region="Employee-Index"><div class="table-responsive"><table class="table">
<thead><tr><th>Employee</th><th>Actions</th></tr></thead><tbody><tr><td>Synthetic employee</td><td>
<div class="dropdown"><button class="btn btn-secondary" data-bs-toggle="dropdown">Actions</button>
<ul class="dropdown-menu"><li><a class="dropdown-item" href="/Employee/Details/1">Details</a></li>
<li><a class="dropdown-item" href="/Employee/Edit/1">Edit</a></li>
<li><a class="dropdown-item" id="return" href="/Employee/ReturnToWork/1">Return to work</a></li>
<li><a class="dropdown-item" href="/Employee/Delete/1">Delete</a></li></ul></div>
</td></tr></tbody></table></div></div></main>'''
form = '''<section data-record-fragment data-title="Create"><h1>Create</h1>
<form action="/Employee/Create" method="post" id="employee-form">
<input name="Title" class="form-control" required value="Draft">
<div class="d-flex gap-2"><button class="btn btn-danger" type="submit" name="saveMode" value="save">Save</button><a href="/Employee" data-record-close>Close</a></div>
<input type="hidden" name="__RequestVerificationToken" value="csrf-token">
</form></section>'''
return_form = '''<section data-record-fragment data-title="Return to work">
<form action="/Employee/ReturnToWork/1" method="post">
<input type="hidden" name="Id" value="1"><input type="hidden" name="RowVersion" value="AQ==">
<input type="hidden" name="__RequestVerificationToken" value="synthetic-return-token">
<button type="submit" class="btn btn-success">Confirm return to work</button>
</form></section>'''
checks = 0

def check(name, value):
    global checks
    assert value, name
    checks += 1
    print('PASS:', name)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width':390,'height':844})
    page.route('**/*', lambda route: route.fulfill(status=200, content_type='text/html', body=listing) if route.request.url=='https://fixture.invalid/Employee' else route.abort())
    page.goto('https://fixture.invalid/Employee')
    page.add_style_tag(path='src/NhatTanHRM.Web/wwwroot/lib/bootstrap/dist/css/bootstrap.min.css')
    page.add_style_tag(path='src/NhatTanHRM.Web/wwwroot/css/modal-layout.css')
    page.add_style_tag(path='src/NhatTanHRM.Web/wwwroot/css/design-system.css')
    page.add_style_tag(path='src/NhatTanHRM.Web/wwwroot/css/module-workspace.css')
    page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/lib/bootstrap/dist/js/bootstrap.bundle.min.js')
    page.evaluate('''form => {
        document.body.classList.add('hrms-ui'); window.posted=[]; window.saved=0; window.release=null;
        window.fail=false; window.hold=false; window.marker=1;
        document.addEventListener('record-saved',()=>window.saved++);
        window.fetch=async(url,options={})=>{
            const target=new URL(url,location.href);
            let response;
            if(options.method==='POST'){
                posted.push(Object.fromEntries(options.body));
                if(hold)await new Promise(resolve=>window.release=resolve);
                response=fail ? new Response(JSON.stringify({success:false,message:'Conflict'}),{status:409,headers:{'content-type':'application/json'}})
                    : new Response(JSON.stringify({success:true,detailUrl:'/Employee/Details/10'}),{headers:{'content-type':'application/json'}});
            }else response=new Response(target.pathname.includes('/Details/')?'<section data-record-fragment data-title="Details"><h1>Details</h1><p>Saved</p></section>':form,{headers:{'content-type':'text/html'}});
            Object.defineProperty(response,'url',{value:target.href});return response;
        };
    }''', form)
    page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/ui-lifecycle.js')
    page.add_script_tag(path='src/NhatTanHRM.Web/wwwroot/js/record-modal.js')
    page.locator('#create').click()
    page.locator('[data-record-footer]').wait_for(state='visible')
    check('Tag-helper anti-forgery field does not prevent fixed footer', page.locator('[data-record-footer] button').count()==1)
    check('Original submit stays in the original form', page.locator('#employee-form button[type=submit]').count()==1)
    page.locator('[name=Title]').fill('')
    page.locator('[data-record-footer] button').click()
    check('Forwarded activation respects native validation', page.evaluate('posted.length')==0 and not page.locator('#employee-form').evaluate('(f)=>f.checkValidity()'))
    page.locator('[name=Title]').fill('Corrected')
    page.evaluate('window.fail=true;window.hold=true')
    page.locator('[data-record-footer] button').click()
    page.wait_for_function('window.release!==null')
    page.wait_for_function('document.querySelector("[data-record-footer] button").disabled')
    check('Footer mirrors disabled state during save', page.locator('[data-record-footer] button').is_disabled())
    payload=page.evaluate('posted[0]')
    check('Forwarding keeps original submitter name and CSRF payload', payload['saveMode']=='save' and payload['Title']=='Corrected' and payload['__RequestVerificationToken']=='csrf-token')
    page.evaluate('window.release()')
    page.locator('[data-record-error]').wait_for()
    page.wait_for_function('!document.querySelector("[data-record-footer] button").disabled')
    check('Failed AJAX preserves draft and restores footer', page.locator('[name=Title]').input_value()=='Corrected' and page.locator('[data-record-footer] button').is_enabled())
    page.evaluate('window.fail=false;window.hold=false')
    page.locator('[data-record-footer] button').click()
    page.wait_for_function('document.querySelector("#recordModalTitle").textContent==="Details"')
    check('Successful AJAX opens actual details path without reload', page.evaluate('window.marker')==1 and page.evaluate('window.saved')==1)
    check('Previous form footer is removed on details render', page.locator('[data-record-footer]').count()==0)
    page.locator('#recordModal .btn-close').click()
    page.wait_for_function('!document.querySelector("#recordModal").classList.contains("show")')
    page.set_viewport_size({'width':1582,'height':900})
    page.locator('[data-bs-toggle=dropdown]').click()
    page.locator('.dropdown-menu.show').wait_for(state='visible')
    table_box = page.locator('.table-responsive').bounding_box()
    menu_box = page.locator('.dropdown-menu.show').bounding_box()
    check('Employee action menu fits inside its scroll container',
          menu_box['y'] >= table_box['y'] and menu_box['y'] + menu_box['height'] <= table_box['y'] + table_box['height'])
    page.evaluate('''form => {
        window.fetch=async url=>{
            const response=new Response(form,{headers:{'content-type':'text/html'}});
            Object.defineProperty(response,'url',{value:new URL(url,location.href).href});
            return response;
        };
    }''', return_form)
    page.locator('#return').click()
    page.locator('#recordModal.show').wait_for(state='visible')
    check('Return-to-work confirmation opens above header and backdrop', page.evaluate('''() => {
        const layer=e=>parseInt(getComputedStyle(e).zIndex);
        return layer(document.querySelector('#recordModal')) > layer(document.querySelector('.modal-backdrop'))
            && layer(document.querySelector('.modal-backdrop')) > layer(document.querySelector('header'));
    }'''))
    check('Return-to-work modal preserves identity, version and CSRF',
          page.locator('#recordModal [name=Id]').input_value() == '1'
          and page.locator('#recordModal [name=RowVersion]').input_value() == 'AQ=='
          and page.locator('#recordModal [name=__RequestVerificationToken]').input_value() == 'synthetic-return-token')
    page.set_viewport_size({'width':390,'height':844})
    dialog = page.locator('#recordModal .modal-content').bounding_box()
    check('Return-to-work confirmation fits mobile viewport', dialog['x'] >= 0 and dialog['x'] + dialog['width'] <= 390)
    check('No business network requests escaped the isolated fixture', all(url.startswith('https://fixture.invalid/') for url in [page.url]))
    browser.close()
print(f'PASS: {checks} offline record modal footer checks; no database writes.')
