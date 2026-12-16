"""Read-only mobile modal and tab interaction audit on the SQL-read fixture."""
import asyncio
import json
from pathlib import Path
from playwright.async_api import async_playwright

OUT = Path('artifacts/mobile-review-20261209')
FORMS = ['Employee/Create', 'EmployeeContract/Create', 'CandidateApplicants/Create', 'Branch/Create',
 'Department/Create', 'Position/Create', 'ContractType/Create', 'AccountManagement/Create',
 'CompanyHolidays/Edit', 'WorkShift/Edit', 'WorkSchedulePattern/Edit', 'LeaveManagement/Type',
 'PayrollComponents/Edit', 'PayrollTemplates/Edit']

async def main():
    session = json.loads((OUT / 'read-session.json').read_text(encoding='utf-8'))
    checks, blocked = [], []
    async with async_playwright() as p:
        browser = await p.chromium.launch(channel='msedge', headless=True)
        context = await browser.new_context()
        result = await context.request.post(session['address'] + '/__system/read-actor',
            headers={'X-Read-Secret':session['secret'], 'Content-Type':'application/json'}, data=json.dumps(session['actors'][0]['Id']))
        assert result.status == 204
        async def guard(route):
            if route.request.method not in ('GET', 'HEAD'):
                blocked.append(route.request.method)
                await route.abort()
            else:
                await route.continue_()
        await context.route('**/*', guard)
        page = await context.new_page()
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        for width in (360, 390, 768):
            await page.set_viewport_size(dict(width=width, height=844))
            await page.goto(session['address'] + '/Employee')
            for path in FORMS:
                entry = dict(width=width,path=path)
                try:
                    await page.evaluate('(url)=>{void RecordModal.open(url)}', '/' + path)
                    modal = page.locator('#recordModal')
                    fragment = modal.locator('[data-record-fragment]')
                    await fragment.wait_for(state='visible')
                    states=[]
                    tabs=fragment.locator('[data-bs-toggle="tab"]')
                    for index in range(await tabs.count()):
                        tab = tabs.nth(index)
                        if await tab.is_visible():
                            await tab.click()
                            await page.wait_for_timeout(200)
                            states.append(await fragment.evaluate('(e)=>{const body=e.closest(".modal-body");return body.scrollWidth<=body.clientWidth+2}'))
                    metrics=await modal.locator('.modal-dialog').evaluate('e=>{let r=e.getBoundingClientRect();return {left:r.left,right:r.right,viewport:innerWidth}}')
                    entry.update(status='PASS' if metrics['left']>=-1 and metrics['right']<=width+1 and all(states) else 'FAIL', metrics=metrics,tabs=len(states))
                    await page.screenshot(path=str(OUT / f"forms-{width}-{path.replace('/', '-')}.png"))
                    await modal.locator('.btn-close').first.click()
                    await page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length')
                except Exception as error:
                    entry.update(status='FAIL', error=str(error).split('Call log:')[0][:300])
                    await page.reload()
                checks.append(entry)
                print(f"{entry['status']} {width} {path}",flush=True)
        await browser.close()
    (OUT/'forms.json').write_text(json.dumps(dict(checks=checks,blocked=blocked,errors=errors),ensure_ascii=False,indent=2),encoding='utf-8')
    assert not blocked and not errors and all(item['status']=='PASS' for item in checks)
    print(f'PASS {len(checks)} mobile forms with tab interactions; no business writes')

asyncio.run(main())
