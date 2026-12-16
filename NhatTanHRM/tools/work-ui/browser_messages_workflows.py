"""Real Razor fragments from the RAM-only feature preview; browser HTTP interception, no HRM_DB writes."""
import json
import os
from pathlib import Path
from urllib.parse import urlsplit, parse_qs
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root = Path('src/NhatTanHRM.Web/wwwroot')
out = Path('artifacts/isup-linux-probe')
checks = []
def check(name, ok):
    assert ok, name
    checks.append(name)
    print('PASS ' + name, flush=True)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width in (1366, 390):
        context = browser.new_context(viewport={'width': width, 'height': 900})
        preview = 'http://127.0.0.1:6063'
        fragment_response = context.request.get(preview + '/preview/workflows?fragment=1')
        assert fragment_response.status == 200, fragment_response.text()[:300]
        fragment = fragment_response.text()
        resignation_response = context.request.get(preview + '/preview/resign?fragment=1')
        check(f'{width}: resignation confirmation renders the actual protected Razor form', resignation_response.status == 200 and 'Xác nhận nghỉ việc' in resignation_response.text() and '__RequestVerificationToken' in resignation_response.text() and 'name="RowVersion"' in resignation_response.text())
        messages_response = context.request.get(preview + '/preview/messages?fragment=1&error=1')
        assert messages_response.status == 200, messages_response.text()[:300]
        messages = messages_response.text()
        state = {'deny': False, 'readOnly': False}
        requests, posts, errors = [], [], []
        def route(r):
            path = urlsplit(r.request.url).path
            if r.request.method not in ('GET', 'HEAD'):
                posts.append(path); r.abort(); return
            if path == '/Branch/SearchWorkflowApprovers':
                term = parse_qs(urlsplit(r.request.url).query).get('term', [''])[0]
                people = [dict(employeeID=44, name='Nguyễn An', employeeCode='NV44', department='Kế toán', position='Trưởng phòng', branch='Văn phòng'),
                          dict(employeeID=45, name='Trần Bình', employeeCode='NV45', department='Nhân sự', position='Chuyên viên', branch='Chi nhánh 8', willGrantPermissions=True)]
                r.fulfill(json=people if not term else [row for row in people if term in row['employeeCode']]); return
            if path == '/Branch/WorkflowPanel':
                query = parse_qs(urlsplit(r.request.url).query)
                requests.append(query)
                if state['deny']:
                    r.fulfill(status=403, json={'message': 'Bạn không có quyền xem quy trình của chi nhánh này.'}); return
                source = preview + '/preview/approvers?fragment=1&' + urlsplit(r.request.url).query + ('&readOnly=1' if state['readOnly'] else '')
                response = context.request.get(source)
                assert response.status == 200, response.text()[:300]
                r.fulfill(status=200, content_type='text/html; charset=utf-8', body=response.text()); return
            if path.startswith(('/css/', '/js/', '/lib/')):
                r.fulfill(path=str(root / path.lstrip('/'))); return
            r.fulfill(content_type='text/html', body='''<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"><link rel="stylesheet" href="/css/design-system.css"><link rel="stylesheet" href="/css/branch-workflow.css"><link rel="stylesheet" href="/css/mobile-content.css" media="(max-width:767.98px)"></head>
<body class="hrms-ui"><main class="content"><div id="pageMessages" data-page-messages aria-live="polite"></div>''' + fragment + '''</main>
<script src="/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script><script src="/js/page-messages.js"></script><script src="/js/ui-lifecycle.js"></script><script src="/js/mobile-lists.js"></script><script src="/js/branch-workflow.js"></script></body></html>''')
        context.route('http://workflow.test/**', route)
        page = context.new_page()
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.goto('http://workflow.test/Branch/Workflows')
        page.locator('#default-level2').wait_for(state='attached')
        check(f'{width}: standalone workflow renders original Razor controls', page.get_by_role('heading', name='Quy trình duyệt đơn').is_visible() and page.locator('#approval-branch option').count() == 2)
        check(f'{width}: workflow forms preserve CSRF and standalone return route', page.locator('.approval-config-form').evaluate_all("forms => forms.every(form => form.querySelector('[name=__RequestVerificationToken]') && form.querySelector('[name=returnToWorkflows]')?.value === 'true')"))
        options = page.locator('#approval-request-type option').evaluate_all('options => options.map(option => option.value)')
        check(f'{width}: all request types is option zero', options[0] == 'ALL')
        check(f'{width}: request types follow the requested business order', options == ['ALL','WORK_SCHEDULE','LEAVE','OVERTIME','ATTENDANCE_EXPLANATION','PROFILE_CHANGE','ATTENDANCE_CLOSING','PAYROLL'])
        options = [option for option in options if option != 'ALL']
        page.locator('#approval-request-type').select_option(options[0])
        page.wait_for_function('expected => document.querySelector("#approval-workflow-panel [name=requestType]")?.value === expected', arg=options[0])
        check(f'{width}: request-type switch uses existing workflow panel endpoint', requests[-1]['requestType'] == [options[0]])
        check(f'{width}: removed approval flow illustration stays absent', page.locator('.approval-flow-overview').count() == 0)
        page.locator('#approval-request-type').select_option('ALL')
        page.wait_for_function('new URL(location.href).searchParams.get("applyToAll") === "true"')
        check(f'{width}: all request types are preselected for batch configuration', page.locator('#approval-workflow-panel [name=requestTypes]').evaluate_all('inputs => inputs.length > 1 && inputs.every(input => input.checked)'))
        check(f'{width}: all mode identifies the template and retains valid business type', page.locator('#approval-all-types-note').is_visible() and requests[-1]['requestType'] == [options[0]] and page.locator('#approval-workflow-panel [name=requestType]').first.input_value() == options[0])
        check(f'{width}: all mode requests full per-type data', requests[-1]['allRequestTypes'] == ['true'])
        check(f'{width}: grouped rows still include every request type', page.locator('[data-workflow-type]').evaluate_all('rows => rows.flatMap(row => row.dataset.workflowType.split(" ")).length') == len(options))
        check(f'{width}: matching reviewers are grouped and different reviewers stay separate', page.locator('[data-workflow-type]').count() == 2)
        leave = page.locator('[data-workflow-type~=LEAVE]')
        overtime = page.locator('[data-workflow-type~=OVERTIME]')
        check(f'{width}: different request types show their actual reviewers and inheritance', 'HCNS mẫu' in leave.inner_text() and 'Trưởng chi nhánh mẫu' in overtime.inner_text() and 'Riêng nhân viên' in overtime.inner_text())
        check(f'{width}: workflow groups use compact cards with notes collapsed', page.locator('.approval-all-workflows table').count() == 0 and page.locator('.approval-workflow-tags').count() == 2 and page.locator('.approval-workflow-notes[open]').count() == 0)
        check(f'{width}: collapsed groups keep a compact height and hide the full type list', leave.evaluate('(el) => el.getBoundingClientRect().height') <= (140 if width > 767 else 220) and not leave.locator('.approval-workflow-tags').is_visible())
        leave.locator('.approval-workflow-notes summary').click()
        check(f'{width}: branch-only types clearly retain branch configuration', 'Dùng cấu hình chi nhánh' in page.locator('[data-workflow-type~=PAYROLL]').inner_text() and 'PAYROLL' not in leave.locator('.approval-edit').get_attribute('data-request-types'))
        leave.locator('.approval-workflow-notes summary').click()
        page.screenshot(path=str(out / f'workflow-compact-{width}.png'), full_page=True)
        overtime.locator('.approval-edit').click()
        modal = page.locator('#approval-employee-modal')
        modal.wait_for()
        check(f'{width}: editing a type uses that type and its own reviewers', modal.locator('[name=requestType]').input_value() == 'OVERTIME' and modal.locator('#employee-level2').evaluate('s => [...s.selectedOptions].map(o=>o.value).join(",")') == '42' and modal.locator('[name=requestTypes]:checked').evaluate_all('inputs => inputs.map(i=>i.value).join(",")') == 'OVERTIME')
        modal.locator('[data-bs-dismiss=modal]').click()
        modal.wait_for(state='hidden')
        leave.locator('.approval-edit').click()
        modal.wait_for()
        check(f'{width}: editing grouped reviewers selects exactly the editable grouped types', set(modal.locator('[name=requestTypes]:checked').evaluate_all('inputs => inputs.map(input=>input.value)')) == {'LEAVE', 'ATTENDANCE_EXPLANATION', 'PROFILE_CHANGE'})
        modal.locator('[data-bs-dismiss=modal]').click()
        modal.wait_for(state='hidden')
        page.once('dialog', lambda dialog: dialog.accept())
        page.locator('#approval-request-type').select_option(options[0])
        page.wait_for_function('!new URL(location.href).searchParams.has("applyToAll")')
        check(f'{width}: switching back restores the individual type configuration', not page.locator('#approval-all-types-note').is_visible())
        group = page.locator('#default-level2').locator('..').locator('..').locator('..').locator('.approval-request-types-group')
        master = group.locator('.approval-request-types-all')
        check(f'{width}: partial type selection marks select-all indeterminate', master.evaluate('input => input.indeterminate'))
        master.check()
        check(f'{width}: select-all checks every request type', group.locator('[name=requestTypes]').evaluate_all('inputs => inputs.every(input => input.checked)'))
        master.uncheck()
        check(f'{width}: unchecking select-all clears every request type', group.locator('[name=requestTypes]:checked').count() == 0)
        group.locator('[name=requestTypes]').first.check()
        check(f'{width}: selecting one type restores partial state', master.evaluate('input => input.indeterminate && !input.checked'))
        picker = page.locator('#default-level2').locator('..')
        search = picker.locator('.approval-search')
        search.focus()
        picker.get_by_role('checkbox', name='Nguyễn An', exact=False).wait_for()
        check(f'{width}: search results show identity and department', 'NV44' in picker.inner_text() and 'Kế toán' in picker.inner_text() and 'Trưởng phòng' in picker.inner_text())
        picker.get_by_role('checkbox', name='Nguyễn An', exact=False).check()
        search.fill('NV45')
        picker.get_by_role('checkbox', name='Trần Bình', exact=False).wait_for()
        check(f'{width}: reviewers without existing rights show automatic grant information', 'Tự cấp quyền duyệt khi lưu' in picker.inner_text())
        check(f'{width}: new search replaces previous results', picker.get_by_role('checkbox', name='Nguyễn An', exact=False).count() == 0)
        picker.get_by_role('checkbox', name='Trần Bình', exact=False).check()
        check(f'{width}: checkbox selection persists across searches and MVC binding', page.locator('#default-level2').evaluate('s => [...s.selectedOptions].map(o => o.value).sort().join(",")') == '43,44,45')
        picker.get_by_role('button', name='Bỏ chọn Nguyễn An', exact=False).click()
        check(f'{width}: selected chip removes only the chosen person', page.locator('#default-level2').evaluate('s => [...s.selectedOptions].map(o => o.value).sort().join(",")') == '43,45')
        search.fill('missing')
        page.wait_for_function('document.querySelector("#default-level2-results").nextElementSibling.textContent.includes("Không tìm thấy")')
        check(f'{width}: empty results keep existing selections', page.locator('#default-level2').evaluate('s => s.selectedOptions.length') == 2)
        check(f'{width}: mobile picker fits viewport', picker.locator('.approval-search-results').evaluate('el => el.getBoundingClientRect().right <= innerWidth'))
        page.once('dialog', lambda dialog: dialog.dismiss())
        page.locator('#approval-branch').select_option('8')
        check(f'{width}: dirty branch change can be cancelled', page.locator('#approval-branch').input_value() == '7')
        page.once('dialog', lambda dialog: dialog.accept())
        page.locator('#approval-branch').select_option('8')
        page.wait_for_function('new URL(location.href).searchParams.get("id") === "8"')
        check(f'{width}: branch change retains current type and updates page URL', requests[-1]['id'] == ['8'] and requests[-1]['requestType'] == [options[0]])
        state['readOnly'] = True
        page.locator('#approval-branch').select_option('7')
        page.wait_for_function('new URL(location.href).searchParams.get("id") === "7"')
        check(f'{width}: view-only workflows do not expose default save control', page.get_by_role('button', name='Lưu cấu hình mặc định', exact=True).count() == 0)
        state['deny'] = True
        page.locator('#approval-branch').select_option('8')
        page.locator('#approval-workflow-panel [role=alert]').wait_for()
        check(f'{width}: panel errors show the precise server explanation', 'Bạn không có quyền xem quy trình của chi nhánh này.' in page.locator('#approval-workflow-panel').inner_text())

        page.evaluate('html => PageMessages.take(new DOMParser().parseFromString(html,"text/html"))', messages)
        host = page.locator('main.content > [data-page-messages]')
        check(f'{width}: success aliases are deduplicated and errors remain explicit at page top', host.locator('[data-page-message=success]').count() == 1 and host.locator('[data-page-message=danger]').inner_text().strip() == 'Không thể xóa chức vụ: đang có 3 nhân viên sử dụng.')
        page.evaluate('PageMessages.show("Đã cập nhật tài khoản."); PageMessages.show("Đã cập nhật tài khoản.")')
        check(f'{width}: repeated AJAX success replaces the prior notice', host.locator('[data-page-message]').count() == 1)
        page.evaluate('PageMessages.show("Không thể lưu: tên chức vụ đã tồn tại.\\nKiểm tra lại trường Tên chức vụ.", "danger")')
        check(f'{width}: business error content is preserved', 'tên chức vụ đã tồn tại' in host.inner_text())
        page.evaluate('PageMessages.show("<script>window.unsafeMessage=true</script>","danger")')
        check(f'{width}: error text is escaped rather than executed', host.locator('script').count() == 0 and not page.evaluate('!!window.unsafeMessage'))
        host.get_by_role('button', name='Đóng thông báo').click()
        check(f'{width}: notification close works without duplicated alerts', host.locator('[data-page-message]').count() == 0)
        reason = page.evaluate('''async () => PageMessages.responseError(new Response(JSON.stringify({errors:{"Tên chức vụ":["Tên đã tồn tại."]}}),{status:400,headers:{"content-type":"application/json"}}),"Lỗi")''')
        check(f'{width}: validation errors retain field-specific details', reason == 'Tên chức vụ: Tên đã tồn tại.')
        reason = page.evaluate('''async () => PageMessages.responseError(new Response("private stack trace",{status:500,headers:{"content-type":"text/html"}}),"Lỗi")''')
        check(f'{width}: server failures provide a status and next step without raw internals', 'HTTP 500' in reason and 'private stack trace' not in reason)
        check(f'{width}: no real writes or script errors', not posts and not errors)
        context.close()
    browser.close()
(out / 'messages-workflows-checks.json').write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'PASS {len(checks)} message/workflow browser checks; real Razor, RAM fixture only.')
