"""Existing-account UI smoke; only authentication POST, no business mutation on HRM_DB."""
import json
import os
import pathlib
import sys
import urllib.parse
from playwright.sync_api import sync_playwright

root = pathlib.Path(__file__).resolve().parents[2]
out = root / 'artifacts/administrative-address'
account = json.loads((pathlib.Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
results = []
def choose(select, value):
    select.evaluate("(el,value)=>{el.value=value;el.dispatchEvent(new Event('change',{bubbles:true}));}", value)

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for base in sys.argv[1:]:
        parsed = urllib.parse.urlparse(base)
        assert parsed.hostname in ('localhost', '127.0.0.1') and parsed.port in (7190, 7191)
        context = browser.new_context(ignore_https_errors=True, viewport={'width':1366,'height':900}, service_workers='block')
        page = context.new_page()
        mutations = []
        page.on('request', lambda request: mutations.append(urllib.parse.urlparse(request.url).path) if request.method not in ('GET','HEAD','OPTIONS') else None)
        page.goto(base + '/Account/Login')
        page.locator('input[name="userName"]').fill(account['UserName'])
        page.locator('input[name="password"]').fill(account['Password'])
        with page.expect_navigation(): page.locator('button[type="submit"]').click()
        assert '/Account/Login' not in page.url
        response = page.goto(base + '/Employee/Create', wait_until='networkidle')
        assert response.status == 200
        page.locator('#documents-tab').click()
        editor = page.locator('[data-address-editor]').first
        assert page.locator('[data-address-editor]').count() == 2
        editor.locator('[data-address-mode]').select_option('old')
        op = editor.locator('[data-address-level="old-provinces"]')
        od = editor.locator('[data-address-level="old-districts"]')
        ow = editor.locator('[data-address-level="old-wards"]')
        page.wait_for_function('el=>el.options.length===64',arg=op.element_handle())
        choose(op,'01'); od.locator('option[value="001"]').wait_for(state='attached'); choose(od,'001')
        ow.locator('option[value="00004"]').wait_for(state='attached'); choose(ow,'00004')
        page.wait_for_function("el=>el.value==='00004'",arg=editor.locator('[data-address-level="wards"]').element_handle())
        assert not editor.locator('[data-address-confirmed]').is_checked()
        village = editor.locator('[data-village-editor=new]')
        assert village.is_visible()
        village.locator('[data-village-name]').fill('TEST public UI preview')
        assert village.locator('[data-village-code]').input_value()==''
        assert 'TEST public UI preview' in editor.locator('[data-new-preview]').inner_text()
        village_catalog = page.request.get(base+'/AdministrativeAddress/Units?level=villages&parent=00004').json()
        assert village_catalog['units']==[] and not village_catalog['available']
        # Capture public catalog controls only, never a stored employee address.
        editor.screenshot(path=str(out/f'live-editor-{parsed.port}.png'))
        units = page.request.get(base + '/AdministrativeAddress/Units?level=old-wards&parent=049')
        assert units.status == 200 and units.json()['version'].endswith('.2')
        assert any(x['code']=='01651' and x['fullName']=='Xã Mỹ Hưng' for x in units.json()['units'])
        missing = page.request.get(base + '/AdministrativeAddress/Convert?province=04&district=049&ward=01651').json()
        assert missing['status']=='Missing' and not missing['canAutoFill']
        disputed = page.request.get(base + '/AdministrativeAddress/Convert?province=04&district=049&ward=01615').json()
        assert disputed['status']=='Review' and not disputed['canAutoFill']
        for route in ['/EmployeeAddress?status=unverified','/CandidateApplicants/Create','/Employee/ExportToExcel','/CandidateApplicants/ExportToExcel','/AttendanceClosing?year=2026&month=11']:
            response = page.request.get(base+route)
            assert response.status==200 and '/Account/AccessDenied' not in response.url, route
        page.goto(base+'/Employee',wait_until='domcontentloaded')
        edit = page.locator('a[href*="/Employee/Edit/"]').first
        assert edit.count()==1
        page.goto(urllib.parse.urljoin(base,edit.get_attribute('href')),wait_until='domcontentloaded')
        assert page.locator('[data-address-editor]').count()==2
        assert page.get_by_text('Địa chỉ gốc đã lưu:',exact=False).count()>=1
        assert all(path in ('/Account/Login',) for path in mutations), 'Unexpected business mutation'
        results.append(dict(port=parsed.port,login=True,sharedEditors=True,conversion=True,missingMappingManual=True,
            disputedMappingManual=True,normalizationPage=True,excel=True,attendanceClosing=True,storedOriginalVisible=True,
            manualVillagePreview=True,noUnlicensedVillageCatalog=True,businessPosts=0))
        context.close()
    browser.close()
(out/'live-browser-tests.json').write_text(json.dumps(results,indent=2),encoding='utf8')
print(json.dumps(results))
