"""UI checks on an isolated fixture host only. Synthetic responses never enter runtime catalogs."""
import json
import pathlib
import urllib.parse
from playwright.sync_api import sync_playwright

root = pathlib.Path(__file__).resolve().parents[2]
out = root / 'artifacts/administrative-address'
base = (out / 'ui-url.txt').read_text().strip()
assert base.startswith('http://127.0.0.1:')
checks = []


def check(value, name):
    assert value, name
    checks.append(name)


def choose(editor, level, code):
    select = editor.locator(f'[data-address-level="{level}"]')
    option = select.locator(f'option[value="{code}"]')
    option.wait_for(state='attached')
    control = editor.locator('#' + select.get_attribute('id') + '_combobox')
    control.fill(option.text_content())
    control.locator('..').locator('[role=option]').filter(has_text=option.text_content()).first.click()
    assert select.input_value() == code


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width in (1366, 390):
        context = browser.new_context(viewport={'width': width, 'height': 900}, extra_http_headers={'X-Fixture-User': 'manager'}, service_workers='block')
        page = context.new_page()
        urls, errors = [], []
        page.on('request', lambda r: urls.append(r.url) if '/AdministrativeAddress/' in r.url else None)
        page.on('pageerror', lambda e: errors.append(str(e)))
        page.goto(base+'Employee/Create', wait_until='networkidle')
        page.locator('#documents-tab').click()
        editor = page.locator('[data-address-editor]').first
        new = editor.locator('[data-village-editor=new]')
        old = editor.locator('[data-village-editor=old]')
        check(new.is_visible() and not old.is_visible(), f'{width}: new village visible by default')
        check(not any('level=villages' in u for u in urls), f'{width}: no nationwide village download')
        choose(editor, 'provinces', '01'); choose(editor, 'wards', '00004')
        page.wait_for_function("el=>el.textContent.includes('cấp phép')", arg=new.locator('[data-village-hint]').element_handle())
        new.locator('input[data-village-name]').fill('TEST thôn thủ công')
        editor.locator('[data-address-detail]').fill('  TEST chi tiết giữ nguyên  ')
        check(new.locator('[data-village-code]').input_value() == '' and 'TEST thôn thủ công' in editor.locator('[data-new-preview]').inner_text(), f'{width}: manual village retained separately in preview')
        editor.locator('[data-address-mode]').select_option('old')
        choose(editor, 'old-provinces', '01'); choose(editor, 'old-districts', '001'); choose(editor, 'old-wards', '00016')
        page.wait_for_function('el=>el.options.length>2', arg=editor.locator('[data-address-candidates]').element_handle())
        old.locator('input[data-village-name]').fill('TEST thôn thủ công')
        editor.locator('[data-address-detail]').click()
        page.wait_for_function('el=>el.options.length>2', arg=editor.locator('[data-address-candidates]').element_handle())
        check(editor.locator('[data-address-level=wards]').input_value() == '' and old.locator('[data-village-code]').input_value() == '', f'{width}: manual old village never resolves split by name')
        candidate = editor.locator('[data-address-candidates]')
        control = editor.locator('#' + candidate.get_attribute('id') + '_combobox')
        control.fill('Ba Dinh'); control.press('ArrowDown'); control.press('Enter')
        page.wait_for_function('el=>!!el.value', arg=editor.locator('[data-address-level=wards]').element_handle())
        check(new.locator('input[data-village-name]').input_value() == 'TEST thôn thủ công' and new.locator('[data-village-code]').input_value() == '', f'{width}: keep original village text as manual after selecting new ward')
        new.locator('input[data-village-name]').fill('TEST thôn mới xác nhận tay')
        editor.locator('[data-address-confirmed]').check()
        old.locator('input[data-village-name]').fill('TEST thôn đã sửa')
        check(not editor.locator('[data-address-confirmed]').is_checked() and editor.locator('[data-address-level=wards]').input_value() == '', f'{width}: changing old village clears prior proposal and confirmation')
        check(not errors, f'{width}: no JavaScript errors')
        check(all('TEST' not in urllib.parse.unquote(u) for u in urls), f'{width}: free text never sent to catalog or convert APIs')
        check(page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'), f'{width}: no mobile overflow')
        editor.screenshot(path=str(out/f'village-editor-{width}.png'))
        context.close()

    # A public fixture response tests the optional catalog UI. This data exists only in this test context.
    context = browser.new_context(viewport={'width':1366,'height':1000}, extra_http_headers={'X-Fixture-User':'manager'}, service_workers='block')
    def units(route):
        q = urllib.parse.parse_qs(urllib.parse.urlparse(route.request.url).query)
        level, parent = q.get('level',[''])[0], q.get('parent',[''])[0]
        if level in ('old-villages','villages'):
            rows = []
            if level=='old-villages' and parent=='00016':
                rows=[dict(code='TEST-OLD',fullName='TEST thôn cũ',verified=True)]
            if level=='villages' and parent=='00008':
                rows=[dict(code='TEST-NEW',fullName='TEST thôn mới',verified=True)]
            route.fulfill(json=dict(version='TEST-only',available=True,units=rows))
        else: route.continue_()
    context.route('**/AdministrativeAddress/Units?**', units)
    def convert(route):
        q=urllib.parse.parse_qs(urllib.parse.urlparse(route.request.url).query)
        if q.get('village')==['TEST-OLD']:
            route.fulfill(json=dict(status='VillageUnique',canAutoFill=True,message='TEST verified fixture',candidates=[dict(
                province=dict(code='01',fullName='Thành phố Hà Nội'),ward=dict(code='00008',fullName='Phường Ngọc Hà'),
                village=dict(code='TEST-NEW',fullName='TEST thôn mới'),mapping=dict(note='TEST'),villageMapping=dict(legalReference='TEST fixture reference'))]))
        else: route.continue_()
    context.route('**/AdministrativeAddress/Convert?**',convert)
    page=context.new_page();page.goto(base+'Employee/Create',wait_until='networkidle');page.locator('#documents-tab').click()
    editor=page.locator('[data-address-editor]').first;editor.locator('[data-address-mode]').select_option('old')
    choose(editor,'old-provinces','01');choose(editor,'old-districts','001');choose(editor,'old-wards','00016')
    old=editor.locator('[data-village-editor=old]');new=editor.locator('[data-village-editor=new]')
    page.wait_for_function("el=>el.textContent.includes('Gõ để tìm')",arg=old.locator('[data-village-hint]').element_handle())
    old.locator('input[data-village-name]').fill('thon cu');old.locator('input[data-village-name]').press('ArrowDown');old.locator('input[data-village-name]').press('Enter')
    page.wait_for_function("el=>el.value==='TEST-NEW'",arg=new.locator('[data-village-code]').element_handle())
    check(editor.locator('[data-address-level=wards]').input_value()=='00008', 'verified fixture: village maps split ward and new village')
    check(not editor.locator('[data-address-confirmed]').is_checked(), 'verified fixture: explicit confirmation still required')
    new.locator('input[data-village-name]').fill('TEST manually revised')
    check(new.locator('[data-village-code]').input_value()=='', 'verified fixture: editing selected name removes catalog identity')
    context.close();browser.close()

(out/'village-browser-tests.json').write_text(json.dumps(dict(checks=len(checks),passed=checks,productionBusinessWrites=0,syntheticDataRuntimeImported=False),ensure_ascii=False,indent=2),encoding='utf8')
print(json.dumps(dict(browserChecks=len(checks),viewports=[1366,390])))
