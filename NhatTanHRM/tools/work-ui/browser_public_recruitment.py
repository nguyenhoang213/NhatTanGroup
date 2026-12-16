"""Anonymous recruitment HTTP/UI checks. Successful submission is intercepted; no HRM_DB writes."""
import json
import html
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
base = os.environ.get('RECORD_TEST_BASE_URL', 'http://localhost:5059')
output = Path('artifacts/work-ui/public-recruitment')
output.mkdir(parents=True, exist_ok=True)
checks = []


def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context()
    page = context.new_page()
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    response = page.goto(base + '/tuyen-dung')
    check('Anonymous public form returns 200 without login', response.status == 200 and page.locator('form[action="/tuyen-dung"]').count() == 1)
    check('Public form has no internal status, source, date or ID inputs', page.locator('[name=Id],[name=Status],[name=Source],[name=AppliedOn],[name=RemoveResume],[name=RemoveAvatar],[name=AddressSnapshot]').count() == 0)
    check('Public form retains upload and CSRF', page.locator('form').get_attribute('enctype') == 'multipart/form-data' and page.locator('[name=__RequestVerificationToken]').count() > 0)
    check('Public layout has no employee sidebar', page.locator('aside.sidebar,.topbar').count() == 0)
    check('Public form is not cached', 'no-store' in response.headers.get('cache-control', ''))
    for route in ['CandidateApplicants', 'CandidateApplicants/Create', 'CandidateApplicants/Details/1', 'CandidateApplicants/Resume/1', 'CandidateApplicants/Avatar/1', 'CandidateApplicants/ExportToExcel']:
        response = context.request.get(base + '/' + route, max_redirects=0)
        check(route + ' remains protected anonymously', response.status in (401, 403) or response.status in (301, 302, 303, 307) and '/Account/Login' in response.headers.get('location', ''))
    response = context.request.get(base + '/tuyen-dung/dia-chi?level=provinces')
    check('Anonymous address catalog loads', response.status == 200 and len(response.json()['units']) > 0)
    province = response.json()['units'][0]['code']
    response = context.request.get(base + '/tuyen-dung/dia-chi?level=wards&parent=' + province)
    check('Anonymous ward catalog loads for selected province', response.status == 200 and len(response.json()['units']) > 0)
    response = context.request.get(base + '/tuyen-dung/dia-chi')
    check('Missing address level returns a validation error', response.status == 400)
    # Invalid requests exercise server protection/validation but cannot reach persistence.
    response = context.request.post(base + '/tuyen-dung', form={})
    check('Anonymous POST without CSRF is rejected', response.status == 400)
    token = page.locator('[name=__RequestVerificationToken]').first.input_value()
    response = context.request.post(base + '/tuyen-dung', form={'__RequestVerificationToken': token, 'FullName': '', 'AppliedPosition': '', 'Email': 'invalid'})
    check('Invalid input returns public form with Vietnamese validation', response.status == 200 and 'Nhập họ và tên ứng viên.' in html.unescape(response.text()) and 'Email không đúng định dạng.' in html.unescape(response.text()) and 'action="/tuyen-dung"' in response.text())
    response = context.request.post(base + '/tuyen-dung', multipart={'__RequestVerificationToken': token, 'FullName': 'Upload validation only', 'AppliedPosition': 'Reception', 'Email': 'fixture@example.test', 'Resume': {'name': 'fake.pdf', 'mimeType': 'application/pdf', 'buffer': b'not a document'}})
    check('Invalid file content is rejected before persistence', response.status == 200 and 'Nội dung tệp không khớp' in html.unescape(response.text()))

    for width in (1366, 390):
        page.set_viewport_size({'width': width, 'height': 900})
        page.goto(base + '/tuyen-dung')
        check(f'{width}: public form has four tabs', page.locator('[data-candidate-tabs] [role=tab]').count() == 4)
        page.locator('[name=FullName]').fill('Ứng viên kiểm thử RAM')
        page.locator('[name=AppliedPosition]').fill('Lễ tân')
        page.locator('#candidate-personal-tab').click()
        page.locator('[name=Email]').fill('fixture@example.test')
        page.locator('#candidate-education-tab').click()
        page.locator('[data-education-add]').click()
        page.locator('[name="Educations[0].SchoolName"]').fill('Trường minh họa')
        check(f'{width}: public education list initializes', page.locator('[data-education-row]').count() == 1)
        page.locator('#candidate-documents-tab').click()
        page.locator('[name=Resume]').set_input_files({'name': 'fixture.pdf', 'mimeType': 'application/pdf', 'buffer': b'%PDF- RAM UI fixture'})
        check(f'{width}: no horizontal overflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        page.screenshot(path=str(output / f'form-{width}.png'), full_page=True)

        def intercept(route):
            if route.request.method == 'POST':
                check(f'{width}: successful UI payload retains CSRF and upload', b'__RequestVerificationToken' in route.request.post_data_buffer and b'fixture.pdf' in route.request.post_data_buffer)
                route.fulfill(status=303, headers={'Location': '/tuyen-dung/da-gui'})
            else:
                route.continue_()

        page.route(base + '/tuyen-dung', intercept)
        page.get_by_role('button', name='Gửi hồ sơ ứng tuyển', exact=True).click()
        page.wait_for_url(base + '/tuyen-dung/da-gui')
        check(f'{width}: success opens generic public confirmation', page.get_by_role('heading', name='Đã nhận hồ sơ ứng tuyển').is_visible() and 'Details' not in page.url and '?' not in page.url)
        page.unroute(base + '/tuyen-dung', intercept)
    check('No JavaScript errors on anonymous pages', not errors)
    browser.close()
(output / 'checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'{len(checks)} public recruitment checks passed; no successful business POST reached HRM_DB.')
