"""Shared attendance Razor/modal checks on existing offline preview; never connects SQL."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
out=Path('artifacts/work-acceptance');out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width,height in [(1366,768),(390,844)]:
        page=browser.new_page(viewport={'width':width,'height':height})
        errors=[];page.on('pageerror',lambda error:errors.append(str(error)))
        response=page.goto('http://localhost:5076/PersonalAttendance')
        assert response.status==200, f'Razor HTTP {response.status}'
        cell=page.locator('[data-pa-day="2026-12-01"]')
        cell.click()
        modal=page.locator('#paDetailModal');modal.wait_for(state='visible')
        body=page.locator('#paDetailBody')
        assert 'Công nghỉ phép hưởng lương' in body.inner_text()
        assert '180 phút hợp lệ' in body.inner_text()
        assert body.locator('[data-attendance-event-id]').count()==3
        assert 'Trùng thời điểm' in body.inner_text()
        assert 'Đến muộn 5 phút' not in body.inner_text()
        assert modal.evaluate('(e)=>e.getBoundingClientRect().width<=innerWidth')
        assert not errors,errors
        page.wait_for_timeout(350)
        page.screenshot(path=str(out/f'attendance-shared-{width}.png'),full_page=False)
        body.locator('[data-attendance-event-id]').last.scroll_into_view_if_needed()
        assert body.locator('[data-attendance-event-id]').last.evaluate('(e)=>{const r=e.getBoundingClientRect(),b=e.closest(".modal-body").getBoundingClientRect();return r.top>=b.top-1&&r.bottom<=b.bottom+1}')
        page.locator('#paDetailModal .modal-header [data-bs-dismiss]').click()
        modal.wait_for(state='hidden')
        cell.focus();page.keyboard.press('Enter');modal.wait_for(state='visible')
        print(f'PASS {width}: shared modal, paid leave, raw IDs/duplicates, grace, responsive, keyboard, no JS errors',flush=True)
        page.close()
    browser.close()
