"""Probation scheduling UI; synthetic Razor host, intercepted business HTTP only."""
import asyncio
import json
from pathlib import Path
from urllib.parse import urlparse, parse_qs
from playwright.async_api import async_playwright

OUT = Path('artifacts/candidate-probation/ui')
OUT.mkdir(parents=True, exist_ok=True)

async def main():
    checks, errors, saved = [], [], []
    state = {'trial': True, 'schedules': []}
    def check(name, ok):
        if not ok:
            raise AssertionError(name)
        checks.append(name)
    async with async_playwright() as p:
        browser = await p.chromium.launch(channel='msedge', headless=True)
        page = await browser.new_page(viewport={'width': 1366, 'height': 900})
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('dialog', lambda dialog: dialog.accept())
        async def api(route):
            request = route.request
            path = urlparse(request.url).path
            if path.endswith('/Grid'):
                people = [dict(id=44, code='NV44', name='Nhân viên chính thức', branchId=7, branchName='Chi nhánh mẫu', isProbation=False),
                          dict(id=45, code='NV45', name='Nhân viên thử việc', branchId=7, branchName='Chi nhánh mẫu', isProbation=state['trial'], probationStart='2026-12-01', probationEnd='2026-12-31')]
                keyword = parse_qs(urlparse(request.url).query).get('keyword', [''])[0]
                if keyword:
                    people = [person for person in people if keyword.lower() in person['name'].lower()]
                result = dict(people=people, shifts=[], schedules=state['schedules'], leaves=[], overtime=[])
            elif path.endswith('/Reviews'):
                result = []
            elif path.endswith('/SaveBatch'):
                check('Trial draft sends CSRF token', bool(request.headers.get('requestverificationtoken')))
                saved.extend(request.post_data_json)
                result = dict(message='Đã lưu lịch nháp')
            else:
                raise AssertionError('Unexpected request: ' + request.url)
            await route.fulfill(status=200, content_type='application/json', body=json.dumps(result))
        await page.route('**/WorkSchedule/**', api)
        await page.goto('http://127.0.0.1:6063/preview/schedule')
        main_grid = page.locator('.schedule-grid').first
        trial_grid = page.locator('#probationScheduleGrid')
        await trial_grid.locator('.schedule-employee-row').wait_for()
        check('Trial section follows main grid on the same page', await page.evaluate("document.querySelector('.schedule-grid').compareDocumentPosition(document.querySelector('#probationScheduleSection')) & Node.DOCUMENT_POSITION_FOLLOWING"))
        check('Main grid excludes probation', await main_grid.locator('.schedule-employee-row').count() == 1 and 'NV44' in await main_grid.inner_text())
        check('Trial grid excludes official employees', await trial_grid.locator('.schedule-employee-row').count() == 1 and 'NV45' in await trial_grid.inner_text())
        check('Both grids share date headings', await main_grid.locator('thead').inner_text() == await trial_grid.locator('thead').inner_text())
        await trial_grid.locator('.schedule-employee-row td button').first.click()
        await page.get_by_role('menuitem', name='Nghỉ', exact=True).click()
        check('Trial cell stages a draft', 'Nghỉ' in await trial_grid.inner_text())
        await page.locator('#scheduleSaveDraft').click()
        await page.wait_for_function("!document.querySelector('#scheduleFilters').inert && document.querySelector('#scheduleSaveDraft').disabled")
        check('Trial draft keeps the same employee ID', len(saved) == 1 and saved[0]['employeeId'] == 45)
        for width in (1366, 390):
            await page.set_viewport_size(dict(width=width, height=900))
            await page.locator('label[for="scheduleViewWeek"]').click()
            await page.wait_for_function("document.querySelector('#probationScheduleGrid').dataset.view === 'week'")
            check(f'Both grids switch together at {width}', await main_grid.get_attribute('data-view') == 'week')
            await trial_grid.locator('.schedule-employee-row td button').first.click()
            box = await page.locator('.schedule-picker-menu').bounding_box()
            check(f'Trial picker stays inside viewport at {width}', box and box['x'] >= 0 and box['x'] + box['width'] <= width + 1 and box['y'] >= 0)
            await page.keyboard.press('Escape')
            await page.screenshot(path=str(OUT / f'schedule-probation-{width}.png'), full_page=True)
        state['trial'] = False
        await page.locator('#scheduleToday').click()
        await page.wait_for_function("document.querySelectorAll('.schedule-grid:not(#probationScheduleGrid) .schedule-employee-row').length === 2")
        check('Promotion moves the same person to main grid', await main_grid.locator('.schedule-employee-row').count() == 2 and await trial_grid.locator('.schedule-employee-row').count() == 0)
        check('Empty trial section has clear text', 'Không có nhân viên thử việc phù hợp' in await trial_grid.inner_text())
        for width in (1366, 390):
            await page.set_viewport_size(dict(width=width, height=900))
            for preview, action in [('probation-convert', 'ConvertToProbation'), ('probation-confirm', 'ConfirmOfficial')]:
                response = await page.goto('http://127.0.0.1:6063/preview/' + preview)
                check(f'{preview} renders at {width}', response.status == 200)
                form = page.locator('form')
                check(f'{preview} keeps POST and CSRF at {width}', await form.get_attribute('method') == 'post' and await form.locator('input[name="__RequestVerificationToken"]').count() == 1)
                check(f'{preview} fits viewport at {width}', await page.evaluate('document.documentElement.scrollWidth <= window.innerWidth'))
                check(f'{preview} routes to {action} at {width}', action in (await form.get_attribute('action')))
                await page.screenshot(path=str(OUT / f'{preview}-{width}.png'), full_page=True)
        check('No browser script errors', not errors)
        await browser.close()
    (OUT / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
    print(f'PASS: {len(checks)} probation browser checks')

asyncio.run(main())
