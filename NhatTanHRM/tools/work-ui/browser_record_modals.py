"""Exercise production modal scripts with intercepted HTTP responses; no HRM_DB access."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root = Path('src/NhatTanHRM.Web/wwwroot')
checks = []


def check(name, condition):
    assert condition, name
    checks.append(name)
    print('PASS ' + name, flush=True)


form = '''<section data-record-fragment data-title="Tạo nhân viên"><form method="post" action="/Employee/Create" enctype="multipart/form-data">
<input name="__RequestVerificationToken" value="fixture-csrf"><label>Tên<input name="Name" required></label>
<input name="Document" type="file"><div class="d-flex justify-content-end gap-2"><a href="/Employee" class="btn btn-light">Hủy</a><button class="btn btn-primary" type="submit">Lưu</button></div><input type="hidden" name="tail-csrf" value="fixture-tail"></form></section>'''
detail = '''<section data-record-fragment data-title="Chi tiết"><div data-page-messages><div class="alert alert-success" data-page-message="success"><span class="page-message-text">Đã cập nhật tài khoản.</span></div></div><p>Đã lưu</p><a href="/Employee/Edit/1">Sửa</a>
<div data-bio-card-panel hidden><form data-card-add hidden><input data-card-number required><div class="d-flex"><button type="submit">Thêm thẻ</button></div></form></div></section>'''

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width in (1366, 390):
        page = browser.new_page(viewport={'width': width, 'height': 900})
        errors, posts, pending = [], [], []
        mode = {'post': 'validation', 'get': 'normal'}
        page.on('pageerror', lambda error: errors.append(str(error)))

        def route(request):
            path = request.request.url.split('fixture.test', 1)[1].split('?', 1)[0]
            if path.startswith(('/js/', '/lib/', '/css/')):
                source = root / path.lstrip('/')
                request.fulfill(path=str(source), content_type='text/css' if path.endswith('.css') else 'application/javascript')
            elif path == '/':
                request.fulfill(content_type='text/html', body='''<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"><link rel="stylesheet" href="/css/record-modal.css"><link rel="stylesheet" href="/css/design-system.css"><link rel="stylesheet" href="/css/modal-layout.css"></head><body class="hrms-ui">
<main class="content"><a href="/Employee/Create" id="open">Thêm</a><p id="filter">Bộ lọc đang giữ</p>
<div class="pa-page"><button data-pa-day="2026-12-01">Ngày công</button><template id="pa-detail-2026-12-01"><button data-explain-url="/AttendanceExplanation/Create">Giải trình</button></template></div></main>
<div class="modal fade" id="paDetailModal" tabindex="-1"><div class="modal-dialog"><div class="modal-content"><h2 id="paDetailModalTitle"></h2><div class="modal-body" id="paDetailBody"></div><div class="modal-footer"><button data-bs-dismiss="modal">Đóng ngày</button></div></div></div></div>
<script src="/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script><script src="/js/page-messages.js"></script><script src="/js/ui-lifecycle.js"></script><script src="/js/record-modal.js"></script>
<script src="/js/personal-attendance.js"></script>
<script>window.savedCount=0;document.addEventListener('record-saved',()=>window.savedCount++);</script></body></html>''')
            elif path == '/AttendanceExplanation/Create' and request.request.method == 'GET':
                request.fulfill(content_type='text/html', body='''<form action="/AttendanceExplanation/Create" data-explanation-form><select data-explanation-type><option value="0">In</option></select><div data-explanation-in></div><div data-explanation-out></div><input type="file"><div data-explanation-preview></div><p data-explanation-error hidden></p><button type="submit">Gửi</button></form>''')
            elif request.request.method == 'POST':
                posts.append(request.request)
                if mode['post'] == 'pending':
                    pending.append(request)
                elif mode['post'] == 'validation':
                    request.fulfill(content_type='text/html', body=form.replace('<form ', '<p class="text-danger">Kiểm tra dữ liệu</p><form '))
                else:
                    request.fulfill(json={'success': True, 'detailUrl': '/Employee/Details/1', 'message': 'Đã cập nhật tài khoản.'})
            elif mode['get'] == 'forbidden':
                request.fulfill(status=403, body='Forbidden')
            elif mode['get'] == 'pending':
                pending.append(request)
            else:
                request.fulfill(content_type='text/html', body=detail if '/Details/' in path else form)

        page.route('http://fixture.test/**', route)
        page.goto('http://fixture.test/')
        page.locator('#open').click()
        modal = page.locator('#recordModal')
        modal.locator('[name=Name]').wait_for()
        check(f'{width}: only one visible save row with Bootstrap flex utilities', modal.get_by_role('button', name='Lưu', exact=True).count() == 1 and modal.locator('[data-record-footer]').count() == 1)
        modal.locator('[name=Name]').fill('Kiểm tra')
        modal.locator('[type=file]').set_input_files({'name': 'proof.txt', 'mimeType': 'text/plain', 'buffer': b'RAM fixture'})
        modal.get_by_role('button', name='Lưu', exact=True).click()
        modal.get_by_text('Kiểm tra dữ liệu').wait_for()
        check(f'{width}: validation rerender retains exactly one save row', modal.get_by_role('button', name='Lưu', exact=True).count() == 1 and modal.locator('[data-record-footer]').count() == 1)
        check(f'{width}: validation keeps selected upload', modal.locator('[type=file]').evaluate('(e)=>e.files[0].name') == 'proof.txt')
        check(f'{width}: POST retains CSRF and multipart upload', 'fixture-csrf' in posts[-1].post_data_buffer.decode() and 'proof.txt' in posts[-1].post_data_buffer.decode())
        modal.locator('[name=Name]').fill('Kiểm tra')
        mode['post'] = 'success'
        modal.get_by_role('button', name='Lưu', exact=True).click()
        modal.get_by_text('Đã lưu', exact=True).wait_for()
        check(f'{width}: save opens readonly details without navigation', page.url == 'http://fixture.test/' and page.evaluate('savedCount') == 1 and modal.locator('form:visible').count() == 0)
        check(f'{width}: hidden card form cannot add a footer to employee details', modal.locator('[data-record-footer]').count() == 0 and modal.get_by_role('button', name='Thêm thẻ', exact=True).count() == 0)
        check(f'{width}: modal JSON and details render a single success at the page top', page.locator('main.content > [data-page-messages] [data-page-message]').count() == 1 and modal.locator('[data-page-messages]').count() == 0)
        modal.get_by_role('link', name='Sửa', exact=True).click()
        modal.locator('[name=Name]').wait_for()
        check(f'{width}: details opens edit in same modal', modal.locator('form').count() == 1 and page.locator('#filter').inner_text() == 'Bộ lọc đang giữ')
        # Close while a write is in flight: still notify the list but never reopen.
        mode['post'] = 'pending'
        modal.locator('[name=Name]').fill('Đóng khi lưu')
        modal.get_by_role('button', name='Lưu', exact=True).click()
        page.wait_for_function('document.querySelector("#recordModal button[type=submit]").disabled')
        page.wait_for_function('document.querySelector("#recordModal [data-record-footer] button").disabled')
        check(f'{width}: footer mirrors the disabled submit state', modal.locator('[data-record-footer] button').is_disabled())
        page.wait_for_timeout(100)
        modal.locator('.btn-close').click()
        modal.wait_for(state='hidden')
        pending.pop().fulfill(json={'success': True, 'detailUrl': '/Employee/Details/1'})
        page.wait_for_function('savedCount === 2')
        check(f'{width}: closing during save does not reopen modal', not modal.is_visible())
        mode['get'] = 'forbidden'
        page.locator('#open').click()
        modal.locator('[data-record-error]').wait_for()
        check(f'{width}: forbidden response shown in place', 'không có quyền' in modal.inner_text() and page.url == 'http://fixture.test/')
        modal.locator('.btn-close').click()
        modal.wait_for(state='hidden')
        mode['get'] = 'normal'
        page.locator('#open').click()
        modal.locator('[name=Name]').wait_for()
        page.wait_for_function('!bootstrap.Modal.getInstance(document.querySelector("#recordModal"))._isTransitioning')
        page.mouse.click(2, 2)
        modal.wait_for(state='hidden')
        page.wait_for_function('document.activeElement === document.querySelector("#open")')
        check(f'{width}: click outside closes and restores opener focus', page.locator('#open').evaluate('(e)=>e===document.activeElement'))
        mode['post'] = 'success'
        page.locator('[data-pa-day]').click()
        page.locator('#paDetailModal [data-explain-url]').click()
        page.locator('#paDetailModal [type=submit]').click()
        modal.get_by_text('Đã lưu', exact=True).wait_for()
        check(f'{width}: personal explanation save opens detail modal', modal.is_visible() and not page.locator('#paDetailModal').is_visible())
        modal.locator('.btn-close').click()
        page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length')
        mode['post'] = 'pending'
        page.locator('[data-pa-day]').click()
        page.locator('#paDetailModal [data-explain-url]').click()
        page.locator('#paDetailModal [type=submit]').click()
        page.wait_for_timeout(100)
        page.wait_for_function('!bootstrap.Modal.getInstance(document.querySelector("#paDetailModal"))._isTransitioning')
        page.evaluate('bootstrap.Modal.getInstance(document.querySelector("#paDetailModal")).hide()')
        page.wait_for_function('!bootstrap.Modal.getInstance(document.querySelector("#paDetailModal"))._isTransitioning')
        pending.pop().fulfill(json={'success': True, 'detailUrl': '/Employee/Details/1'})
        page.wait_for_timeout(250)
        page.locator('[data-pa-day]').click()
        page.wait_for_function('!bootstrap.Modal.getInstance(document.querySelector("#paDetailModal"))._isTransitioning')
        page.evaluate('bootstrap.Modal.getInstance(document.querySelector("#paDetailModal")).hide()')
        page.wait_for_function('!bootstrap.Modal.getInstance(document.querySelector("#paDetailModal"))._isTransitioning')
        check(f'{width}: closed explanation save never installs a stale reopen handler', not modal.is_visible())
        for path in ['/Employee/Create', '/Employee/Edit/1', '/Employee/Resign/1', '/Position/Create', '/Position/Edit/1',
                     '/Branch/Create', '/Branch/Edit/1', '/Department/Create', '/Department/Edit/1',
                     '/ContractType/Create', '/ContractType/Edit/1', '/EmployeeContract/Create', '/EmployeeContract/Edit/1',
                     '/CandidateApplicants/Create', '/CandidateApplicants/Edit/1', '/AccountManagement/Create', '/AccountManagement/Edit/1',
                     '/Account/ChangePassword', '/MyProfile/RequestChange']:
            page.evaluate('path => RecordModal.open(path)', path)
            modal.locator('[name=Name]').wait_for()
            check(f'{width}: {path} shows one action row', modal.get_by_role('button', name='Lưu', exact=True).count() == 1 and
                  modal.locator('[data-record-actions][hidden]').evaluate('(node) => getComputedStyle(node).display') == 'none')
            modal.locator('.btn-close').click()
            modal.wait_for(state='hidden')
            page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length && !document.body.classList.contains("modal-open")')
        for path in ['/Employee/Details/1', '/Position/Details/1', '/ContractType/Details/1']:
            page.evaluate('path => RecordModal.open(path)', path)
            modal.get_by_text('Đã lưu', exact=True).wait_for()
            check(f'{width}: {path} does not promote hidden nested forms', modal.locator('[data-record-footer]').count() == 0)
            modal.locator('.btn-close').click()
            modal.wait_for(state='hidden')
            page.wait_for_function('!document.querySelector("#recordModal .modal-body").children.length && !document.body.classList.contains("modal-open")')
        page.evaluate('html => { const node=document.createElement("section"); node.id="standalone-form"; node.innerHTML=html; document.body.append(node); }', form)
        check(f'{width}: standalone page retains its own action row', page.locator('#standalone-form').get_by_role('button', name='Lưu', exact=True).count() == 1)
        check(f'{width}: no script errors', not errors)
        page.close()
    browser.close()
output = Path('artifacts/work-ui/record-modal-checks.json')
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps(checks, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'{len(checks)} modal checks passed; intercepted HTTP only.')
