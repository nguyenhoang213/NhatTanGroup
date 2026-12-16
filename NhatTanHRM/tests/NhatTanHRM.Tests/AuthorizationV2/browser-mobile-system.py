"""Mobile audit of real scoped SQL reads. Fixture interceptor rejects SQL writes.
Local fixture cookies only; every browser mutation is blocked after fixture sign-in.
Screenshots stay in ignored artifacts and can contain real HR data.
"""
import asyncio
import json
from pathlib import Path
from playwright.async_api import async_playwright

OUT = Path('artifacts/mobile-review-20261209')
MANAGEMENT = ['Home/Management', 'Admin', 'ExecutiveDashboard', 'Employee', 'Employee/Probation',
 'AccountManagement', 'Branch', 'Department', 'Position', 'ContractType', 'EmployeeContract',
 'CandidateApplicants', 'EmployeeAddress', 'WorkShift', 'WorkSchedulePattern', 'WorkSchedule',
 'ManagedAttendance', 'Attendance/Events', 'Attendance/Mappings', 'AttendanceClosing',
 'LeaveManagement', 'LeaveManagement/Balances', 'OvertimeSettings', 'CompanyHolidays',
 'WorkRequests/OvertimeReport', 'ApprovalInbox', 'WorkManagement', 'Payroll', 'PayrollOverview',
 'PayrollReports', 'PayrollPayments', 'SalarySettings', 'PayrollComponents', 'PayrollTemplates',
 'News', 'News/Edit', 'EmployeeChangeRequests', 'AuthorizationV2/Defaults', 'AuthorizationV2/Roles']
PERSONAL = ['', 'MyProfile', 'MyProfile/RequestChange', 'MyProfile/MyRequests', 'MySchedule',
 'PersonalAttendance', 'EmployeeContract/Mine', 'WorkRequests', 'WorkRequests?kind=1', 'WorkRequests/Create?kind=0', 'WorkRequests/Create?kind=1',
 'AttendanceExplanation', 'MyWork', 'MyWork?view=calendar', 'WorkReports?mode=personal',
 'MyPayslips', 'Notifications']
FORMS = ['Employee/Create', 'EmployeeContract/Create', 'CandidateApplicants/Create', 'Branch/Create',
 'Department/Create', 'Position/Create', 'ContractType/Create', 'AccountManagement/Create',
 'CompanyHolidays/Edit', 'WorkShift/Edit', 'WorkSchedulePattern/Edit', 'LeaveManagement/Type',
 'PayrollComponents/Edit', 'PayrollTemplates/Edit']

async def main():
    session = json.loads((OUT / 'read-session.json').read_text(encoding='utf-8'))
    records, blocked = [], []
    async with async_playwright() as p:
        browser = await p.chromium.launch(channel='msedge', headless=True)
        for actor_index, actor in enumerate(session['actors']):
            context = await browser.new_context(viewport=dict(width=390, height=844))
            response = await context.request.post(session['address'] + '/__system/read-actor',
                headers={'X-Read-Secret': session['secret'], 'Content-Type':'application/json'}, data=json.dumps(actor['Id']))
            assert response.status == 204, 'Cannot establish fixture-local identity'
            page = await context.new_page()
            errors = []
            page.on('pageerror', lambda error: errors.append(str(error)))
            async def guard(route):
                if route.request.method not in ('GET', 'HEAD'):
                    blocked.append(dict(method=route.request.method, path=route.request.url.split(session['address'])[-1]))
                    await route.abort()
                else:
                    await route.continue_()
            await context.route('**/*', guard)
            paths = MANAGEMENT + PERSONAL if not actor['EmployeeID'] else PERSONAL + MANAGEMENT
            for width in (360, 390, 768):
                await page.set_viewport_size(dict(width=width, height=844))
                for path in paths:
                    entry = dict(actor=actor_index, width=width, path='/' + path)
                    errors.clear()
                    try:
                        response = await page.goto(session['address'] + '/' + path, wait_until='networkidle', timeout=45000)
                        if '/AccessDenied' in page.url or response.status in (401, 403):
                            entry['status'] = 'NOT_GRANTED'
                        elif response.status >= 400 or '/Home/Error' in page.url:
                            entry.update(status='FAIL', http=response.status)
                        else:
                            await page.wait_for_timeout(100)
                            metrics = await page.evaluate('''() => {
                                const width=innerWidth;
                                const visible=e=>!!(e.offsetWidth||e.offsetHeight||e.getClientRects().length);
                                const escaped=[...document.querySelectorAll('main *, .main-content *')].filter(e=>{
                                    if(!visible(e)||e.closest('.offcanvas:not(.show),[hidden],.modal:not(.show)'))return false;
                                    const box=e.getBoundingClientRect();
                                    if(box.right<=width+2 && box.left>=-2)return false;
                                    for(let parent=e.parentElement;parent&&parent!==document.body;parent=parent.parentElement){
                                        if(['auto','scroll','hidden','clip'].includes(getComputedStyle(parent).overflowX))return false;
                                    }
                                    return true;
                                }).slice(0,8).map(e=>({tag:e.tagName,id:e.id,classes:typeof e.className==='string'?e.className:''}));
                                return {documentWidth:document.documentElement.scrollWidth,viewport:width,escaped};
                            }''')
                            entry.update(status='PASS' if metrics['documentWidth'] <= width + 2 and not errors else 'FAIL', metrics=metrics, scriptErrors=errors[:])
                            if entry['status'] == 'FAIL' or width == 390:
                                name=f'a{actor_index}-{width}-' + (path or 'home').replace('/', '-').replace('?', '-').replace('=', '-')
                                await page.screenshot(path=str(OUT / (name + '.png')), full_page=True)
                    except Exception as error:
                        entry.update(status='FAIL', error=str(error).split('Call log:')[0][:350])
                    records.append(entry)
                    print(f"{entry['status']} a{actor_index} {width} /{path}", flush=True)
            if actor_index == 0:
                await page.set_viewport_size(dict(width=390, height=844))
                await page.goto(session['address'] + '/Employee')
                menu = page.get_by_role('button', name='Mở menu', exact=True)
                if await menu.is_visible():
                    await menu.click()
                    await page.locator('#sidebar.show').wait_for()
                    await page.keyboard.press('Escape')
                    await page.wait_for_function("!document.querySelector('#sidebar').classList.contains('show')")
                    records.append(dict(actor=actor_index,width=390,path='mobile-menu',status='PASS'))
                for path in FORMS:
                    entry = dict(actor=actor_index, width=390, path='modal:' + path)
                    try:
                        await page.evaluate('(url)=>{void RecordModal.open(url)}', '/' + path)
                        modal = page.locator('#recordModal')
                        fragment = modal.locator('[data-record-fragment]')
                        await fragment.wait_for(state='visible', timeout=15000)
                        metrics = await fragment.evaluate('''e=>{const r=e.getBoundingClientRect();return {left:r.left,right:r.right,width:innerWidth,scroll:e.scrollWidth,client:e.clientWidth}}''')
                        entry.update(status='PASS' if metrics['left']>=-1 and metrics['right']<=391 and metrics['scroll']<=metrics['client']+2 else 'FAIL', metrics=metrics)
                        await page.screenshot(path=str(OUT / ('modal-' + path.replace('/', '-') + '.png')), full_page=True)
                        await modal.locator('.btn-close').first.click()
                        await page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length')
                    except Exception as error:
                        entry.update(status='FAIL', error=str(error).split('Call log:')[0][:250])
                        await page.reload()
                    records.append(entry)
                    print(f"{entry['status']} modal /{path}", flush=True)
            await context.close()
        await browser.close()
    (OUT / 'results.json').write_text(json.dumps(dict(records=records,blocked=blocked), ensure_ascii=False, indent=2), encoding='utf-8')
    counts = {key:sum(row['status']==key for row in records) for key in ('PASS','FAIL','NOT_GRANTED')}
    print(json.dumps(counts), flush=True)
    assert not blocked, 'Unexpected browser mutation was blocked'
    assert counts['FAIL']==0, 'Mobile issues recorded in results.json'

asyncio.run(main())
