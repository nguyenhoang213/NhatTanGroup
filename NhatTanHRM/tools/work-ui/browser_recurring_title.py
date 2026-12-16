"""Compare live title previews with server policy, using the RAM-only Razor fixture."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[2]
out=root/'artifacts/recurring-title';out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,yes):
    assert yes,name
    checks.append(name);print('PASS '+name,flush=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1366,390]:
        page=browser.new_page(viewport={'width':width,'height':900});errors=[]
        page.on('pageerror',lambda e:errors.append(str(e)))
        page.goto('http://localhost:5076/MyWork?datePreset=all')
        page.evaluate('''async()=>{const r=await fetch('/MyWork/RecurringUi');document.querySelector('#wmToolsModalBody').innerHTML=await r.text();document.dispatchEvent(new Event('work-tools-updated'));bootstrap.Modal.getOrCreateInstance(document.querySelector('#wmToolsModal')).show()}''')
        page.wait_for_timeout(350)
        form=page.locator('#wmRecurringForm');example=form.locator('[data-recurring-title-example]')
        form.locator('[name="Name"]').fill('Báo cáo hằng ngày')
        check(f'{width}: current-day title preview',example.inner_text()=='Báo cáo hằng ngày · 14/12/2026')
        form.locator('[data-recurring-title-offset-choice]').select_option('-1')
        check(f'{width}: previous reporting day preview',example.inner_text()=='Báo cáo hằng ngày · 13/12/2026')
        cases=[('Day',-1,'{dd}/{MM}','13/12'),('Day',1,'{yyyy}-{MM}-{dd}','2026-12-15'),('Week',-1,'{start:dd/MM}–{end:dd/MM/yyyy}','07/12–13/12/2026'),('Week',1,'Tuần {ww}/{weekYear}','Tuần 52/2026'),('Month',-1,'Tháng {MM}/{yyyy}','Tháng 11/2026'),('Month',1,'{MM}/{yyyy}','01/2027'),('Quarter',1,'Quý {Q}/{yyyy}','Quý 1/2027'),('Year',-1,'{yyyy}','2025')]
        for unit,offset,pattern,expected in cases:
            form.locator('[name="TitlePeriodUnit"]').select_option(unit)
            form.locator('[data-recurring-title-offset-choice]').select_option(str(offset))
            form.locator('[data-recurring-title-format-choice]').select_option(pattern)
            live=example.inner_text()
            check(f'{width}: {unit}/{offset} live format',live=='Báo cáo hằng ngày · '+expected)
            response=page.evaluate('''async()=>{const f=document.querySelector('#wmRecurringForm');const r=await fetch('/MyWork/PreviewRecurring',{method:'POST',body:new FormData(f)});return r.json()}''')
            check(f'{width}: {unit}/{offset} matches server title',response['titles'][0]==live)
        form.locator('[name="TitlePeriodUnit"]').select_option('Month')
        form.locator('[data-recurring-title-offset-choice]').select_option('custom')
        form.locator('[name="TitlePeriodOffset"]').fill('-3')
        form.locator('[data-recurring-title-format-choice]').select_option('custom')
        form.locator('[name="TitleDateFormat"]').fill('Kỳ {MM}/{yyyy}')
        check(f'{width}: custom offset and custom text format',example.inner_text()=='Báo cáo hằng ngày · Kỳ 09/2026')
        form.locator('[name="TitleDateFormat"]').fill('{unknown}')
        check(f'{width}: unknown date token is rejected visibly',bool(form.locator('[data-recurring-title-error]').inner_text()) and not form.locator('[name="TitleDateFormat"]').evaluate('(n)=>n.checkValidity()'))
        form.locator('[name="TitleDateFormat"]').fill('Kỳ {MM}/{yyyy}')
        form.locator('[name="TitlePeriodUnit"]').select_option('None')
        check(f'{width}: opt-out preserves the plain name',example.inner_text()=='Báo cáo hằng ngày')
        form.locator('[name="TitlePeriodUnit"]').select_option('Week')
        form.locator('[data-recurring-title-offset-choice]').select_option('-1')
        form.locator('[data-recurring-title-format-choice]').select_option('{start:dd/MM}–{end:dd/MM/yyyy}')
        page.screenshot(path=str(out/f'title-{width}.png'))
        check(f'{width}: no horizontal overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth'))
        check(f'{width}: no JavaScript exceptions',not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; no HRM_DB opened.')
