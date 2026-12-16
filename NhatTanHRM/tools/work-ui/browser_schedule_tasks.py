"""Render real schedule Razor with RAM fixtures. Never writes to HRM_DB."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output = Path('artifacts/schedule-tasks-ui')
output.mkdir(parents=True, exist_ok=True)
checks = []

def check(name, result):
    assert result, name
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width, height in [(1366, 900), (390, 844)]:
        page = browser.new_page(viewport={'width': width, 'height': height})
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        response = page.goto('http://localhost:5076/MySchedule/Index')
        check(f'{width}: calendar and tasks render', response.status == 200 and page.locator('.personal-calendar-day').count() == 7 and page.locator('#personalScheduleTasks article').count() == 7)
        check(f'{width}: today heading', 'Công việc hôm nay' in page.locator('#personalScheduleTasksTitle').inner_text())
        check(f'{width}: task detail link', '/MyWork/Details/1' in page.locator('#personalScheduleTasks article a').first.get_attribute('href'))
        check(f'{width}: task status, progress and deadline', all(value in page.locator('#personalScheduleTasks').inner_text() for value in ['Đang thực hiện', '20%', '17:00']) and page.locator('#personalScheduleTasks time[datetime="2026-12-09T17:00:00"]').count() == 6)
        check(f'{width}: unscheduled task is clearly labeled', 'Chưa có ngày bắt đầu và hạn hoàn thành' in page.locator('#personalScheduleTasks').inner_text())
        check(f'{width}: task codes are not displayed', 'UI-1' not in page.locator('#personalScheduleTasks').inner_text())
        check(f'{width}: all tasks link keeps day and assigned tab', all(value in page.get_by_role('link', name='Xem tất cả công việc', exact=True).get_attribute('href') for value in ['tab=assigned', 'calendarBasis=span', 'date=2026-12-07']))
        check(f'{width}: no document overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 2'))
        check(f'{width}: calendar displays bounded task titles', page.locator('.personal-calendar-day .personal-calendar-task-detail').count() > 0 and page.locator('.personal-calendar-day').evaluate_all('(days)=>days.every(day=>day.querySelectorAll(".personal-calendar-task-detail").length<=3)'))
        url = page.url
        page.locator('.personal-calendar-task-detail .wm-open-detail').first.click()
        page.locator('#wmDetailPanel').wait_for(state='visible')
        page.locator('#wmDetailBody h2, #wmDetailBody h3, #wmDetailBody h4').first.wait_for()
        check(f'{width}: calendar title opens existing task detail', page.url == url and 'Xuất thẻ' in page.locator('#wmDetailBody').inner_text())
        page.locator('#wmCloseDetail').click()
        page.locator('#wmDetailPanel').wait_for(state='hidden')
        page.evaluate('window.scheduleDocumentToken="keep"')
        page.locator('.personal-calendar-date-link[href*="date=2026-12-09"]').click()
        page.wait_for_function('new URL(location.href).searchParams.get("date")==="2026-12-09"')
        check(f'{width}: selecting day uses AJAX and preserves detail host', page.evaluate('window.scheduleDocumentToken') == 'keep' and page.locator('#wmDetailPanel').count() == 1)
        page.screenshot(path=str(output / f'today-{width}.png'), full_page=True)
        page.goto('http://localhost:5076/MySchedule/Index?date=2026-12-09&view=month&more=1')
        check(f'{width}: selected day heading', '09/12/2026' in page.locator('#personalScheduleTasksTitle').inner_text().replace('-', '/'))
        check(f'{width}: month calendar preserved', page.locator('.personal-calendar-day').count() == 31)
        check(f'{width}: truncation explained', '50 công việc đầu tiên' in page.locator('#personalScheduleTasks').inner_text())
        page.goto('http://localhost:5076/MySchedule/Index?empty=1')
        check(f'{width}: empty task state', 'Không có công việc được giao' in page.locator('#personalScheduleTasks').inner_text())
        page.goto('http://localhost:5076/MySchedule/Index?limited=1')
        check(f'{width}: task section absent without permission', page.locator('#personalScheduleTasks').count() == 0)
        check(f'{width}: schedule remains available', page.locator('.personal-calendar-day').count() == 7)
        check(f'{width}: no JavaScript errors', not errors)
    browser.close()
(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(str(len(checks)) + ' schedule UI checks passed (RAM only).')
