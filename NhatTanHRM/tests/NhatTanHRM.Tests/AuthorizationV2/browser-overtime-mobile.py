"""Overtime form regression, actual GET preview on SQL-read fixture; mutations blocked."""
import asyncio
import json
from pathlib import Path
from playwright.async_api import async_playwright

OUT=Path('artifacts/mobile-review-20261209')

async def main():
    session=json.loads((OUT/'read-session.json').read_text())
    checks,errors,blocked=[],[],[]
    def check(name,value):
        assert value,name
        checks.append(name)
    async with async_playwright() as p:
        browser=await p.chromium.launch(channel='msedge',headless=True)
        context=await browser.new_context()
        actor=next(a for a in session['actors'] if a['EmployeeID'])
        result=await context.request.post(session['address']+'/__system/read-actor',headers={'X-Read-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['Id']))
        assert result.status==204
        async def guard(route):
            if route.request.method not in ('GET','HEAD'):
                blocked.append(route.request.method);await route.abort()
            else: await route.continue_()
        await context.route('**/*',guard)
        page=await context.new_page()
        page.on('pageerror',lambda error:errors.append(str(error)))
        for width in (360,390,768):
            await page.set_viewport_size(dict(width=width,height=844))
            response=await page.goto(session['address']+'/WorkRequests/Create?kind=1')
            check(f'{width}: overtime form loads',response.status==200)
            check(f'{width}: pause fields disabled when unchecked',await page.locator('[name=BreakMinutes]').is_disabled())
            await page.locator('[name=From]').fill('2026-12-09')
            await page.locator('[name=To]').fill('2026-12-09')
            await page.locator('[name=StartTime]').fill('18:00')
            async with page.expect_response(lambda r:'/WorkRequests/OvertimePreview?' in r.url) as response_info:
                await page.locator('[name=EndTime]').fill('20:00')
            response=await response_info.value
            check(f'{width}: initial preview is 120 minutes',response.status==200 and (await response.json())['minutes']==120)
            await page.locator('[data-breaks-toggle]').check()
            await page.locator('[name=BreakDate]').fill('2026-12-09')
            await page.locator('[name=BreakTime]').fill('18:30')
            async with page.expect_response(lambda r:'/WorkRequests/OvertimePreview?' in r.url) as response_info:
                await page.locator('[name=BreakMinutes]').fill('15')
            response=await response_info.value
            check(f'{width}: preview subtracts 15 minute pause',response.status==200 and (await response.json())['minutes']==105)
            async with page.expect_response(lambda r:'/WorkRequests/OvertimePreview?' in r.url) as response_info:
                await page.locator('[data-breaks-toggle]').uncheck()
            response=await response_info.value
            check(f'{width}: removing pause restores 120 minutes',response.status==200 and (await response.json())['minutes']==120)
            check(f'{width}: removed pause is cleared for POST binding',await page.locator('[name=BreakMinutes]').input_value()=='' and await page.locator('[name=BreakDate]').is_disabled())
            check(f'{width}: form keeps CSRF',await page.locator('form input[name=__RequestVerificationToken]').count()>0)
            check(f'{width}: no outer overflow',await page.evaluate('document.documentElement.scrollWidth<=innerWidth+2'))
            await page.screenshot(path=str(OUT/f'overtime-fixed-{width}.png'),full_page=True)
        check('No script errors',not errors)
        check('No business mutations',not blocked)
        await browser.close()
    (OUT/'overtime-regression.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
    original=json.loads((OUT/'results.json').read_text(encoding='utf-8'))
    for entry in original['records']:
        if entry['status']=='FAIL' and entry['path']=='/WorkRequests/Create?kind=1':
            entry['initialStatus']='FAIL';entry['initialScriptErrors']=entry.pop('scriptErrors',[])
            entry.update(status='PASS',scriptErrors=[],resolvedBy='browser-overtime-mobile.py: actual GET preview + pause add/remove at all three widths')
    (OUT/'resolved-results.json').write_text(json.dumps(original,ensure_ascii=False,indent=2),encoding='utf-8')
    assert all(entry['status']!='FAIL' for entry in original['records']), 'Other mobile failures remain'
    print(f'PASS {len(checks)} overtime mobile regression checks; original 3 failures resolved')

asyncio.run(main())
