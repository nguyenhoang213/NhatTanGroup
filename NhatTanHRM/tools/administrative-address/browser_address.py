"""Browser checks against the existing isolated SQL fixture host, never localhost Production."""
import json
import pathlib
from playwright.sync_api import sync_playwright

root = pathlib.Path(__file__).resolve().parents[2]
out = root / 'artifacts/administrative-address'
url = (out / 'ui-url.txt').read_text().strip()
assert url.startswith('http://127.0.0.1:')
checks = []

def check(ok, name):
    if not ok:
        raise AssertionError(name)
    checks.append(name)


def choose(select, value=None, index=None):
    # Native select is kept for MVC binding; its visible combobox is tested separately.
    select.evaluate("(el,args)=>{el.value=args.index===null?args.value:el.options[args.index].value;el.dispatchEvent(new Event('change',{bubbles:true}));}", {'value':value,'index':index})

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width in [1366, 390]:
        context = browser.new_context(viewport={'width': width, 'height': 900}, extra_http_headers={'X-Fixture-User': 'manager'}, service_workers='block')
        page = context.new_page()
        requests = []
        page.on('request', lambda request: requests.append(request.url) if '/AdministrativeAddress/' in request.url else None)
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.goto(url + 'Employee/Create', wait_until='networkidle')
        page.locator('#documents-tab').click()
        editor = page.locator('[data-address-editor]').first
        editor.wait_for(state='visible')
        check(editor.locator('[data-address-mode]').input_value() == 'new', f'{width}: new mode default')
        check(not any('level=wards' in r or 'level=old-wards' in r for r in requests), f'{width}: no nationwide ward download at initial load')
        editor.locator('[data-address-mode]').select_option('old')
        op = editor.locator('[data-address-level="old-provinces"]')
        od = editor.locator('[data-address-level="old-districts"]')
        ow = editor.locator('[data-address-level="old-wards"]')
        page.wait_for_function("el => el.options.length === 64", arg=op.element_handle())
        choose(op, '01')
        od.locator('option[value="001"]').wait_for(state='attached')
        choose(od, '001')
        ow.locator('option[value="00004"]').wait_for(state='attached')
        choose(ow, '00004')
        page.wait_for_function("el => el.value === '00004'", arg=editor.locator('[data-address-level="wards"]').element_handle())
        check(editor.locator('[data-address-level="provinces"]').input_value() == '01', f'{width}: unique complete auto-fill')
        check(not editor.locator('[data-address-confirmed]').is_checked(), f'{width}: confirmation never automatic')
        check('Trúc Bạch' in editor.locator('[data-original-preview]').inner_text(), f'{width}: original address shown')
        editor.locator('[data-address-detail]').fill('  12/3 Đường giữ nguyên  ')
        editor.locator('[data-address-confirmed]').check()
        editor.locator('[data-address-detail]').fill('  12/3 Đường giữ nguyên, tổ 7  ')
        check(not editor.locator('[data-address-confirmed]').is_checked(), f'{width}: edits invalidate confirmation')
        choose(ow, '00016')
        page.wait_for_function("el => el.options.length > 2", arg=editor.locator('[data-address-candidates]').element_handle())
        check(editor.locator('[data-address-level="provinces"]').input_value() == '', f'{width}: split never chooses first destination')
        check(editor.locator('[data-address-candidates]').input_value() == '', f'{width}: split requires explicit choice')
        choose(editor.locator('[data-address-candidates]'), index=1)
        page.wait_for_function("el => !!el.value", arg=editor.locator('[data-address-level="wards"]').element_handle())
        check('12/3 Đường giữ nguyên, tổ 7' in editor.locator('[data-new-preview]').inner_text(), f'{width}: preserves detail in preview')
        search = editor.locator('#' + op.get_attribute('id') + '_combobox')
        search.fill('ha noi')
        check(search.locator('..').locator('[role=option]').count() == 1, f'{width}: accentless dropdown search')
        search.fill('')
        check(page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'), f'{width}: no page overflow')
        editor.screenshot(path=str(out / f'address-editor-{width}.png'))
        # A stale response for province 01 cannot overwrite the ward list for province 04.
        province = editor.locator('[data-address-level="provinces"]')
        choose(province, '01')
        choose(province, '04')
        wards = editor.locator('[data-address-level="wards"]')
        page.wait_for_function("el => el.options.length > 1", arg=wards.element_handle())
        expected = {x['code'] for x in json.loads((root / 'src/NhatTanHRM.Web/Data/AdministrativeAddress/new-wards.json').read_text(encoding='utf8')) if x['provinceCode'] == '04'}
        actual = set(wards.evaluate("el => [...el.options].map(x=>x.value).filter(Boolean)"))
        check(actual == expected, f'{width}: ward dropdown belongs to selected province')
        page.route('**/AdministrativeAddress/Units?**', lambda route: route.abort())
        choose(province, '08')
        page.wait_for_function("el => el.textContent.includes('kết nối')", arg=editor.locator('[data-address-message]').element_handle())
        check(not errors, f'{width}: no JavaScript errors: {errors}')
        check(all('parent=' in r for r in requests if 'level=wards' in r or 'level=old-wards' in r), f'{width}: lazy wards always limited by parent')
        context.close()
    browser.close()
(out / 'browser-tests.json').write_text(json.dumps({'checks': len(checks), 'passed': checks}, ensure_ascii=False, indent=2), encoding='utf8')
print(json.dumps({'browserChecks': len(checks), 'viewports': [1366, 390]}))
