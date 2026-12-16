"""Verify salary grouping and exact submitted decimals using the existing RAM preview."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output=Path('artifacts/payroll-ui/salary-format')
output.mkdir(parents=True,exist_ok=True)
checks=[]

def check(name,condition):
    assert condition,name
    checks.append(name)
    print('PASS '+name,flush=True)

with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    page=browser.new_page(viewport={'width':1366,'height':900})
    errors=[]
    page.on('pageerror',lambda error:errors.append(str(error)))
    page.goto('http://localhost:5077/SalarySettings')
    page.locator('.salary-detail').first.click()
    amount=page.locator('#salary-amount')
    amount.wait_for()
    check('Existing amount opens with comma grouping',amount.input_value()=='10,000,000')
    amount.fill('')
    amount.press_sequentially('12345678')
    check('Typing groups digits immediately',amount.input_value()=='12,345,678')
    amount.fill('1234')
    amount.evaluate('(e)=>e.setSelectionRange(2,2)')
    amount.press('Backspace')
    check('Backspace next to separator removes a digit',amount.input_value()=='234')
    amount.fill('1234')
    amount.evaluate('(e)=>e.setSelectionRange(1,1)')
    amount.press('Delete')
    check('Forward delete next to separator removes a digit',amount.input_value()=='134')
    amount.fill('')
    amount.press_sequentially('.56')
    check('Fraction typing retains caret and digits',amount.input_value()=='0.56')
    amount.fill('0')
    check('Zero salary remains valid',amount.evaluate('(e)=>e.checkValidity()'))
    amount.fill('-100')
    check('Negative salary is rejected',not amount.evaluate('(e)=>e.checkValidity()'))
    amount.fill('abc')
    check('Invalid text is rejected without silently changing the amount',not amount.evaluate('(e)=>e.checkValidity()') and amount.input_value()=='abc')
    amount.fill('10000000')
    page.locator('#salary-required').fill('20')
    check('Rate preview uses ungrouped amount','500.000' in page.locator('#salary-rate').input_value())
    amount.fill('9007199254740993.123456789012')
    check('Grouping preserves decimals beyond JavaScript safe integer',amount.input_value()=='9,007,199,254,740,993.123456789012')
    page.locator('#salary-reason').fill('Kiểm tra payload trong RAM')
    page.route('**/SalarySettings/Save',lambda route:route.fulfill(status=400,json={'message':'Chỉ kiểm tra dữ liệu gửi; không lưu.'}))
    with page.expect_request(lambda request:'/SalarySettings/Save' in request.url) as request:
        page.locator('#salary-form button[type="submit"]').click()
    check('Payload is exact decimal text without commas',request.value.post_data_json['monthlySalary']=='9007199254740993.123456789012')
    page.locator('#salary-form .payroll-error:not(.d-none)').wait_for()
    page.unroute('**/SalarySettings/Save')
    page.route('**/SalarySettings/Save',lambda route:route.fulfill(json={'success':True}))
    page.locator('#salary-form button[type="submit"]').click()
    page.locator('#salary-detail-body .salary-detail').wait_for()
    check('Save opens readonly salary details inside existing modal',page.locator('#salary-modal').is_visible() and page.locator('#salary-form').count()==0)
    page.locator('#salary-detail-body .salary-detail').click()
    page.locator('#salary-form').wait_for()
    check('Readonly salary details can reopen permitted editor',page.locator('#salary-amount').is_visible())
    page.screenshot(path=str(output/'desktop.png'),full_page=True)
    page.set_viewport_size({'width':390,'height':844})
    check('Mobile modal has no page overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    check('No JavaScript errors',not errors)
    (output/'checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
    browser.close()
print(f'PASS {len(checks)} salary-format checks; no SQL or salary writes.')
