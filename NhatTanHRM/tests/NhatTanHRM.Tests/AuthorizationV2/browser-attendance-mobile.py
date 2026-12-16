"""Dense attendance calendar RAM + compact cards on guarded SQL-read fixture.
No device operations or business writes; screenshots stay under ignored artifacts.
"""
import asyncio
import json
from pathlib import Path
from playwright.async_api import async_playwright

OUT=Path('artifacts/attendance-mobile-fix-20261209')
OUT.mkdir(parents=True,exist_ok=True)

async def main():
    checks,errors,blocked=[],[],[]
    def check(name,ok):
        assert ok,name
        checks.append(name)
        print('PASS '+name,flush=True)
    async with async_playwright() as p:
        browser=await p.chromium.launch(channel='msedge',headless=True)
        page=await browser.new_page()
        page.on('pageerror',lambda error:errors.append(str(error)))
        for width in (360,390,430,768,1366):
            await page.set_viewport_size(dict(width=width,height=844))
            await page.goto('http://127.0.0.1:6063/preview/attendance')
            await page.add_style_tag(content=':root{--mobile-nav-height:72px}.fixture-bottom-nav{position:fixed;bottom:0;left:0;right:0;height:72px;background:white;border-top:1px solid #ddd;z-index:100}')
            await page.evaluate("document.body.insertAdjacentHTML('beforeend','<nav class=fixture-bottom-nav aria-label=Mobile>Điều hướng mobile</nav>')")
            scroller=page.locator('.pa-calendar-scroll')
            check(f'{width}: calendar stays inside document',await page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
            check(f'{width}: day cards keep readable width',await page.locator('[data-pa-day]').first.evaluate('(e)=>e.clientWidth>=140'))
            check(f'{width}: dense day shows three preview punches',await page.locator('[data-pa-day="2026-12-02"] .pa-punch-time').count()==3)
            check(f'{width}: dense day shows remaining count', '12' in await page.locator('.pa-punch-more').inner_text())
            check(f'{width}: punch times do not wrap',await page.locator('.pa-punch-time').first.evaluate('(e)=>getComputedStyle(e).whiteSpace==="nowrap" && e.scrollWidth<=e.clientWidth'))
            before=await scroller.evaluate('(e)=>e.scrollLeft')
            await scroller.evaluate('(e)=>e.scrollLeft=e.scrollWidth')
            if width<1366:
                check(f'{width}: calendar can scroll horizontally',await scroller.evaluate('(e)=>e.scrollLeft')>before)
            await scroller.evaluate('(e)=>e.scrollLeft=0')
            cell=page.locator('[data-pa-day="2026-12-02"]')
            await cell.focus()
            await page.keyboard.press('Enter')
            modal=page.locator('#paDetailModal')
            await modal.wait_for(state='visible')
            check(f'{width}: keyboard opens all 15 original punches',await modal.locator('tr[data-attendance-event-id]').count()==15)
            await modal.locator('.btn-close').click()
            await modal.wait_for(state='hidden')
            await page.wait_for_function("!document.querySelector('.modal-backdrop')")
            await page.locator('[data-pa-day]').last.scroll_into_view_if_needed()
            await page.evaluate('window.scrollTo(0,document.documentElement.scrollHeight)')
            if width<768:
                check(f'{width}: final week clears bottom navigation',await page.locator('[data-pa-day]').last.evaluate('(e)=>e.getBoundingClientRect().bottom<=innerHeight-72+1'))
            await scroller.evaluate('(e)=>e.scrollLeft=0')
            await page.screenshot(path=str(OUT/f'calendar-{width}.png'),full_page=True)
        await page.close()
        session=json.loads(Path('artifacts/mobile-review-20261209/read-session.json').read_text())
        context=await browser.new_context()
        response=await context.request.post(session['address']+'/__system/read-actor',headers={'X-Read-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(session['actors'][0]['Id']))
        assert response.status==204
        async def guard(route):
            if route.request.method not in ('GET','HEAD'):
                blocked.append(route.request.method);await route.abort()
            else:await route.continue_()
        await context.route('**/*',guard)
        page=await context.new_page()
        page.on('pageerror',lambda error:errors.append(str(error)))
        for width in (360,390,430,1366):
            await page.set_viewport_size(dict(width=width,height=844))
            for path in ('Employee','ManagedAttendance','Attendance/Mappings','Attendance/Events'):
                response=await page.goto(session['address']+'/'+path,wait_until='networkidle')
                check(f'{width} {path}: authorized page loads',response.status==200 and '/AccessDenied' not in page.url)
                table=page.locator('table[data-mobile-compact]').first
                row=table.locator('tbody tr').first
                await row.wait_for()
                if width<768:
                    await page.wait_for_function("document.querySelector('table[data-mobile-compact]').classList.contains('mobile-cards-ready')")
                    layout=await row.evaluate('''e=>{const c=[...e.cells],a=c[0].getBoundingClientRect(),b=c[1].getBoundingClientRect();return {sameRow:Math.abs(a.top-b.top)<2,twoColumns:b.left>a.left,height:e.getBoundingClientRect().height,fit:c.every(n=>n.scrollWidth<=n.clientWidth+2)}}''')
                    check(f'{width} {path}: two fields share each row',layout['sameRow'] and layout['twoColumns'])
                    check(f'{width} {path}: compact card is shorter than 430px',layout['height']<430)
                    check(f'{width} {path}: values and inputs stay inside card',layout['fit'])
                    check(f'{width} {path}: all fields keep labels',await row.locator('td[data-mobile-label]').count()==await row.locator('td').count())
                else:
                    check(f'{width} {path}: desktop stays a table',await table.evaluate('(e)=>getComputedStyle(e).display==="table"'))
                check(f'{width} {path}: no document overflow',await page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
                if path=='Attendance/Mappings':
                    field=row.locator('[name=DeviceEmployeeCode]')
                    if await field.count():
                        value=await field.input_value()
                        await field.fill('12345')
                        check(f'{width}: MCC input remains editable without saving',await field.input_value()=='12345')
                        await field.fill(value)
                        check(f'{width}: mapping action keeps CSRF',await row.locator('input[name=__RequestVerificationToken]').count()>0)
                if width<768:
                    await row.scroll_into_view_if_needed()
                    await page.screenshot(path=str(OUT/f'{path.replace("/","-")}-{width}.png'))
                if path=='ManagedAttendance' and width<768:
                    details=await row.locator('a[href*="/ManagedAttendance/Details"]').first.get_attribute('href')
                    response=await page.goto(session['address']+details,wait_until='networkidle')
                    check(f'{width}: existing employee calendar loads',response.status==200)
                    check(f'{width}: real calendar days stay readable',await page.locator('[data-pa-day]').first.evaluate('(e)=>e.clientWidth>=140'))
                    check(f'{width}: real calendar has no outer overflow',await page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
                    await page.locator('.pa-calendar-scroll').scroll_into_view_if_needed()
                    await page.screenshot(path=str(OUT/f'ManagedAttendanceCalendar-{width}.png'))
        check('No browser script errors',not errors)
        check('No business write attempted',not blocked)
        await browser.close()
    (OUT/'checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
    print(f'PASS {len(checks)} attendance/mobile compact card checks')

asyncio.run(main())
