"""Actual read-only UI host checks. No business POST, sample records or SQL writes.

UI_REVIEW_SESSION points to the private session exported by the guarded UI host.
The session file and cookies must never be included in the published report.
"""
import asyncio
import json
import os
from pathlib import Path
from playwright.async_api import async_playwright

work = Path(os.environ.get('UI_REVIEW_SESSION', 'artifacts/ui-after-work/session.json'))
session = json.loads(work.read_text(encoding='utf-8'))
checks = []

def check(name, value, **details):
    assert value, (name, details)
    checks.append({'name': name, **details})
    print('PASS:', name, flush=True)

async def main():
    async with async_playwright() as p:
        browser = await p.chromium.launch(channel='msedge', headless=True)
        for actor in session['actors']:
            context = await browser.new_context(locale='vi-VN')
            response = await context.request.post(session['address'] + '/__ui/session',
                headers={'X-UI-Secret': session['secret'], 'Content-Type': 'application/json'}, data=json.dumps(actor['id']))
            check('Existing account session', response.status == 204, actor=actor['label'])
            async def guard(route):
                if route.request.method not in ('GET', 'HEAD') or not route.request.url.startswith(session['address']+'/') or '/HeaderNotifications/PublicKey' in route.request.url:
                    await route.abort()
                else:
                    await route.continue_()
            await context.route('**/*', guard)
            page = await context.new_page()
            errors = []
            page.on('pageerror', lambda e: errors.append(str(e)))
            for width, height in [(1920,1080),(1366,768),(768,1024),(390,844)]:
                await page.set_viewport_size({'width':width,'height':height})
                await page.goto(session['address'] + '/Home')
                await page.wait_for_load_state('networkidle')
                check('Bootstrap is available with external network blocked', await page.evaluate('!!window.bootstrap?.Dropdown'), actor=actor['label'], width=width)
                check('Single dashboard welcome', await page.locator('.dashboard-welcome').count() == 1, actor=actor['label'], width=width)
                check('No outer horizontal overflow', await page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'), actor=actor['label'], width=width)
                await page.locator('.account-menu [data-bs-toggle]').click()
                check('Account dropdown opens', await page.locator('.account-menu .dropdown-menu.show').count() == 1, width=width)
                await page.keyboard.press('Escape')
            if 'SuperAdmin' in actor['roles']:
                await page.goto(session['address'] + '/SalarySettings')
                await page.locator('.salary-advanced summary').click()
                await page.evaluate('window.__uiMarker=1')
                form = page.locator('form[data-ajax-auto]').first
                async with page.expect_response(lambda r: '/SalarySettings' in r.url and r.request.headers.get('x-list-refresh') == '1'):
                    await form.evaluate('(e)=>e.requestSubmit()')
                await page.wait_for_function('!document.querySelector("[data-ajax-region]").hasAttribute("aria-busy")')
                check('AJAX preserves document and expanded filters', await page.evaluate('window.__uiMarker') == 1 and await page.locator('.salary-advanced').get_attribute('open') is not None)
                await page.goto(session['address'] + '/Employee')
                async def delayed_read(route):
                    if route.request.method != 'GET':
                        await route.abort()
                        return
                    await asyncio.sleep(.5)
                    await route.continue_()
                await page.route('**/Employee/Create', delayed_read)
                await page.locator('a[href="/Employee/Create"]').click()
                await page.locator('#recordModal .ui-modal-loader').wait_for(state='visible')
                check('Delayed GET shows loading inside modal body', await page.locator('#recordModal .ui-modal-loader').evaluate('(e)=>e.parentElement.classList.contains("modal-body")'))
                await page.locator('#recordModal [data-record-fragment]').wait_for()
                check('Loading clears when GET completes', await page.locator('#recordModal .ui-modal-loader').count() == 0)
                check('Modal input touch height', await page.locator('#recordModal input.form-control:not([type=hidden])').first.evaluate('(e)=>e.getBoundingClientRect().height>=44'))
                check('Modal typography keeps shared scale', await page.locator('#recordModal .modal-body').evaluate('(e)=>getComputedStyle(e).fontSize') == '14px')
                check('Modal inside viewport', await page.locator('#recordModal .modal-content').evaluate('(e)=>{const r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth&&r.bottom<=innerHeight}'))
                await page.locator('#recordModal [data-record-footer]').wait_for(state='visible')
                check('Form action footer remains visible while body scrolls', await page.evaluate('''()=>{
                    const body=document.querySelector('#recordModal .modal-body'),footer=document.querySelector('#recordModal [data-record-footer]');
                    const top=footer.getBoundingClientRect().top;body.scrollTop=body.scrollHeight;
                    const stable=Math.abs(footer.getBoundingClientRect().top-top)<1;body.scrollTop=0;return stable&&footer.getBoundingClientRect().bottom<=innerHeight;
                }'''))
                # Exercise native form ownership locally; never send a real save.
                await page.locator('#recordModal form').first.evaluate('''f=>{
                    const input=[...f.elements].find(e=>e instanceof HTMLInputElement&&e.type==='text'&&!e.readOnly&&!e.disabled);
                    input.required=true;input.value='';
                }''')
                await page.locator('#recordModal [data-record-footer] button').last.click()
                check('Fixed footer activates original form validation', await page.locator('#recordModal form').first.evaluate('(f)=>!f.checkValidity()'))
                await page.locator('#recordModal .modal-header .btn-close').click()
            if 'IT' in actor['roles']:
                records = json.loads((work.parent/'private-records.json').read_text(encoding='utf-8'))
                task = records.get('WorkTask',{}).get('ids',[])
                if task:
                    for controller in ('WorkManagement','WorkReports'):
                        response = await context.request.get(session['address']+'/'+controller+'/Details?id='+task[0], max_redirects=0)
                        check('Shared detail renders without missing partial', response.status == 200 and 'class="wm-detail"' in await response.text(), controller=controller)
                        html = await response.text()
                        check('Shared detail form endpoints target MyWork', 'action="/'+controller+'/UpdateProgress' not in html and 'action="/'+controller+'/SaveTaskMetadata' not in html, controller=controller)
                await page.goto(session['address']+'/PersonalAttendance')
                await page.locator('[data-calendar-display=list]').click()
                check('Attendance day list fits mobile', await page.locator('.pa-grid').evaluate('(e)=>e.getBoundingClientRect().width<390'))
                await page.locator('[data-calendar-display=month]').click()
                check('Month view remains available', await page.locator('.pa-page').get_attribute('data-calendar-layout') == 'month')
                await page.locator('.pa-cell[data-pa-day]').first.click()
                await page.locator('#paDetailModal.show').wait_for()
                await page.locator('#paDetailModal .modal-dialog').evaluate('(e)=>Promise.all(e.getAnimations().map(a=>a.finished))')
                check('Attendance day dialog fits mobile viewport', await page.locator('#paDetailModal .modal-dialog').evaluate('(e)=>{let r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth&&r.top>=0;}'))
            check('No uncaught JavaScript exceptions', not errors, actor=actor['label'], count=len(errors))
            await context.close()
        await browser.close()
    (work.parent/'interaction-results.json').write_text(json.dumps({'result':'PASS','checks':checks},indent=2),encoding='utf-8')

asyncio.run(main())
