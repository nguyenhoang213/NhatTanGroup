"""Linked Razor + payroll scripts against the existing RAM-only payroll fixture."""
import json,os
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
out=Path('docs/UI_REVIEW_PHASE2/payroll-fixture');out.mkdir(parents=True,exist_ok=True)
checks=[];errors=[]
def check(name,value):
    checks.append({'name':name,'passed':bool(value)});print(('PASS 'if value else 'FAIL ')+name,flush=True);assert value,name
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width in [1920,1366,820,390]:
        page=browser.new_page(viewport={'width':width,'height':900});page.on('pageerror',lambda e:errors.append(str(e)));requests=[]
        page.on('request',lambda req:requests.append(req.post_data_json) if req.method=='POST' and req.url.endswith('/SalarySettings/Save') else None)
        page.goto('http://localhost:5077/SalarySettings',wait_until='networkidle')
        row=page.locator('tr[data-employee="1"]');config=json.loads(row.get_attribute('data-salary-config'))
        row.locator('[data-salary-inline]').click();row.locator('[data-salary-amount]').fill(str(12000000+width));row.locator('[data-salary-days]').fill('27')
        row.locator('[data-salary-inline-save]').click();modal=page.locator('#salary-inline-modal.show')
        check(f'{width}: inline edit requires effective date and reason',modal.locator('#salary-inline-reason').get_attribute('required') is not None)
        modal.locator('#salary-inline-from').fill('2027-01-01');modal.locator('#salary-inline-reason').fill('Nghiệm thu UI trong bộ nhớ')
        modal.locator('[type=submit]').evaluate('(b)=>{b.click();b.click()}');modal.wait_for(state='hidden')
        row=page.locator('tr[data-employee="1"]')
        check(f'{width}: inline save refreshes salary row',str(12000000+width)==json.loads(row.get_attribute('data-salary-config'))['monthlySalary'])
        check(f'{width}: rapid double click sends one save',len(requests)==1)
        check(f'{width}: salary values remain exact strings',requests[0]['monthlySalary']==str(12000000+width) and requests[0]['requiredDays']=='27')
        check(f'{width}: template and personal parameters retained',requests[0]['templateVersionId']==config['templateVersionId'] and requests[0]['parameters']==config['parameters'])
        row.locator('[data-salary-inline]').click();row.locator('[data-salary-amount]').fill('1');row.locator('[data-salary-inline-cancel]').click()
        check(f'{width}: cancel restores saved salary',row.locator('[data-salary-amount]').input_value()==str(12000000+width))
        row.locator('[data-salary-copy]').click();row.locator('.salary-detail').first.click()
        page.locator('#salary-modal.show [data-salary-paste]').click()
        check(f'{width}: copy fills existing business editor',page.locator('#salary-amount').input_value().replace(',','')==str(12000000+width) and page.locator('#salary-required').input_value()=='27')
        page.locator('#salary-modal .btn-close').click();page.locator('#salary-modal').wait_for(state='hidden')
        page.screenshot(path=str(out/f'salary-{width}.png'),full_page=True)
        page.goto('http://localhost:5077/Payroll',wait_until='networkidle');commands=[]
        page.on('request',lambda req:commands.append(req.post_data_json) if req.method=='POST' and req.url.endswith('/Payroll/Calculate') else None)
        page.locator('[data-payroll-select]').first.check();page.locator('[data-selected="true"]').click()
        check(f'{width}: selected employee scope explained','1 nhân viên' in page.locator('#payroll-command-message').inner_text())
        page.locator('#payroll-command-form [type=submit]').click();page.locator('#payroll-command-modal').wait_for(state='hidden')
        check(f'{width}: selected calculation sends explicit employee IDs',commands[-1]['employeeIds']==[1])
        grid=page.locator('.payroll-scroll').first
        grid.evaluate('(e)=>{e.scrollLeft=500;e.scrollTop=20}')
        check(f'{width}: employee column remains sticky',page.locator('tbody .payroll-sticky').first.evaluate('(e)=>getComputedStyle(e).position')=='sticky')
        check(f'{width}: table header remains sticky',page.locator('.payroll-grid thead').first.evaluate('(e)=>getComputedStyle(e).position')=='sticky')
        page.locator('.payroll-detail-open').first.click();page.locator('#payroll-detail-modal.show #payroll-detail-data').wait_for()
        check(f'{width}: salary calculation detail opens',page.locator('#payroll-detail').inner_text().find('Công')>=0)
        page.screenshot(path=str(out/f'payroll-detail-{width}.png'),full_page=True)
        check(f'{width}: no outer overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
        check(f'{width}: no JavaScript errors',not errors);page.close()
    browser.close()
(out/'results.json').write_text(json.dumps({'checks':checks,'errors':errors,'fixture':'RAM only, production controllers not invoked'},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'checks':len(checks),'errors':len(errors)}))
