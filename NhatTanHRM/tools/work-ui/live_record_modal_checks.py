"""Read real Development forms in modals. Block every business POST; never write HRM_DB."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
account = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
checks = []
base = os.environ.get('RECORD_TEST_BASE_URL', 'http://localhost:5058')


def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    page = browser.new_page(viewport={'width': 1366, 'height': 900})
    errors, blocked = [], []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(base + '/Account/Login')
    page.locator('[name=UserName],[name=userName]').fill(account['UserName'])
    page.locator('[name=Password],[name=password]').fill(account['Password'])
    page.locator('button[type=submit]').click()
    page.wait_for_url(lambda url: '/Account/Login' not in url)

    def guard(route):
        if route.request.method not in ('GET', 'HEAD'):
            blocked.append(route.request.url)
            route.abort()
        else:
            route.continue_()

    page.route('**/*', guard)
    page.goto(base + '/Employee')
    page.evaluate('window.originalDocument="keep"')
    listing_url = page.url
    forms = ['Employee/Create', 'EmployeeContract/Create', 'CandidateApplicants/Create', 'Branch/Create',
             'Department/Create', 'Position/Create', 'ContractType/Create', 'AccountManagement/Create',
             'CompanyHolidays/Edit', 'WorkShift/Edit', 'WorkSchedulePattern/Edit', 'LeaveManagement/Type',
             'PayrollComponents/Edit', 'PayrollTemplates/Edit']
    for path in forms:
        page.evaluate('(url)=>{void RecordModal.open(url)}', '/' + path)
        fragment = page.locator('#recordModal [data-record-fragment]')
        fragment.wait_for(state='visible')
        check(path + ' real form opens in modal', fragment.locator('form').count() > 0 and page.url == listing_url and page.evaluate('originalDocument') == 'keep')
        check(path + ' keeps CSRF', fragment.locator('[name=__RequestVerificationToken]').count() > 0)
        page.locator('#recordModal .btn-close').click()
        page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length')

    for controller in ['Employee', 'Branch', 'Department', 'Position', 'ContractType', 'AccountManagement', 'WorkShift', 'WorkSchedulePattern', 'PayrollTemplates']:
        response = page.request.get(base + '/' + controller)
        links = page.evaluate('''({html,controller})=>[...new DOMParser().parseFromString(html,"text/html").querySelectorAll("a[href]")].map(a=>a.getAttribute("href")).filter(h=>new RegExp("/"+controller+"/Edit/[0-9a-z-]+$","i").test(h))''', {'html': response.text(), 'controller': controller})
        if not links:
            print('SKIP ' + controller + ' details: no editable existing row in current scope', flush=True)
            continue
        detail_url = links[0].replace('/Edit/', '/Details/')
        response = page.request.get(base + detail_url, headers={'X-Record-Modal': '1'})
        check(controller + ' existing details returns authorized fragment', response.status == 200 and 'data-record-fragment' in response.text() and '<header class="topbar"' not in response.text())

    response = page.request.get(base + '/Attendance/Events')
    events = page.evaluate('''html=>[...new DOMParser().parseFromString(html,"text/html").querySelectorAll("a[href]")].map(a=>a.getAttribute("href")).filter(h=>h.includes("/Attendance/EventDetails/"))''', response.text())
    if events:
        response = page.request.get(base + events[0], headers={'X-Record-Modal': '1'})
        check('Existing attendance event details executes scoped SQL', response.status == 200 and 'data-record-fragment' in response.text())
    else:
        print('SKIP attendance event details: no existing event in scope', flush=True)

    for width in (1366, 390):
        page.set_viewport_size({'width': width, 'height': 900})
        page.evaluate('void RecordModal.open("/CandidateApplicants/Create")')
        modal = page.locator('#recordModal')
        modal.locator('[data-candidate-tabs]').wait_for(state='visible')
        check(f'{width}: applicant has four tabs', modal.locator('[role=tab]').count() == 4)
        modal.locator('#candidate-education-tab').click()
        modal.locator('[data-education-add]').click()
        modal.locator('[data-education-add]').click()
        check(f'{width}: education rows mount inside modal', modal.locator('[data-education-row]').count() == 2)
        modal.locator('[data-education-row]').first.locator('[data-education-remove]').click()
        check(f'{width}: removing row reindexes binding', modal.locator('[name="Educations[0].SchoolName"]').count() == 1 and modal.locator('[name="Educations[1].SchoolName"]').count() == 0)
        modal.locator('#candidate-documents-tab').click()
        modal.locator('[name=Resume]').set_input_files({'name': 'fixture.pdf', 'mimeType': 'application/pdf', 'buffer': b'%PDF RAM only'})
        modal.locator('#candidate-personal-tab').click()
        modal.locator('#candidate-documents-tab').click()
        check(f'{width}: switching tabs retains upload', modal.locator('[name=Resume]').evaluate('(e)=>e.files[0].name') == 'fixture.pdf')
        check(f'{width}: modal fits viewport', page.evaluate('document.documentElement.scrollWidth <= innerWidth+1'))
        page.locator('#recordModal .btn-close').click()
        page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length')
    check('No business POST attempted', not blocked)
    check('No JavaScript errors', not errors)
    browser.close()
output = Path('artifacts/work-ui/live-record-modal-checks.json')
output.write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'{len(checks)} read-only live modal checks passed.')
