"""Read the requested sample data through the existing Development web, using local credentials privately."""
import http.cookiejar
import html
import io
import json
from pathlib import Path
import re
import urllib.parse
import urllib.request
import zipfile

repo = Path(__file__).resolve().parents[2]
secret_file = repo.parents[2] / 'AppData/Roaming/Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json'
secrets = json.loads(secret_file.read_text(encoding='utf-8-sig'))
account = secrets.get('AdminAccount') or {'UserName': secrets.get('AdminAccount:UserName'), 'Password': secrets.get('AdminAccount:Password')}
if not account.get('UserName') or not account.get('Password'):
    raise SystemExit('Existing local login configuration is unavailable; no credentials printed.')
base = 'http://127.0.0.1:5086'
client = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def page(path):
    with client.open(base + path, timeout=30) as response:
        text = response.read().decode('utf-8')
        assert response.status == 200 and '/Home/Error' not in response.url, path
        return response.url, text
_, login = page('/Account/Login')
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', login).group(1)
body = urllib.parse.urlencode({'userName':account['UserName'], 'password':account['Password'], '__RequestVerificationToken':token}).encode()
with client.open(urllib.request.Request(base + '/Account/Login', data=body), timeout=30) as response:
    assert response.status == 200 and '/Account/Login' not in response.url
checks = []
for path, needle in [('/Department','HCNS'),('/Department','Tài chính kế toán'),('/Department','Kinh doanh'),
                     ('/ContractType','[TEST]'),('/CandidateApplicants','[TEST]'),('/EmployeeContract','TEST-20261213'),
                     ('/News','[TEST 20261213]'),('/Documents','[TEST]'),('/Documents/Folders','[TEST 20261213]'),
                     ('/Documents?archived=true','[TEST]'),('/Documents/Details/1','v2')]:
    url, text = page(path)
    assert '/Account/AccessDenied' not in url and needle in html.unescape(text), path
    checks.append({'path':path, 'passed':True})
    print('PASS sample data visible: ' + path, flush=True)
verified = json.loads((repo / 'artifacts/sample-data/verified-20261213.json').read_text(encoding='utf-8'))
for path, markers in [
    ('/Documents', ['data-document-branch="5"', 'data-document-department-link="6"', 'Phân loại tài liệu']),
    ('/Documents?branchId=5&departmentId=6', ['name="branchId" value="5"', 'name="departmentId" value="6"', 'HCNS', 'aria-current="page"']),
    ('/Documents?branchId=5&departmentId=7', ['Tài chính kế toán', 'name="departmentId" value="7"']),
    ('/Documents?archived=true&branchId=5&departmentId=8', ['Kinh doanh', '[TEST]', 'name="departmentId" value="8"']),
    ('/Documents?branchId=6', ['Chưa có tài liệu phù hợp.']),
]:
    _, text = page(path)
    assert all(marker in html.unescape(text) for marker in markers), path
    checks.append({'path':path, 'organizationTree':True, 'passed':True})
    print('PASS document organization navigation: ' + path, flush=True)
for file in verified['Files']:
    with client.open(base + '/Documents/Download/' + str(file['Id']), timeout=30) as response:
        data = response.read()
        assert response.status == 200 and len(data) == file['Length']
        assert response.headers.get('Content-Disposition','').startswith('attachment')
        assert response.headers.get('X-Content-Type-Options') == 'nosniff'
        if file['FileName'].endswith(('.xlsx','.docx')):
            with zipfile.ZipFile(io.BytesIO(data)) as package:
                assert package.testzip() is None
    checks.append({'downloadVersionId':file['Id'],'passed':True})
    print('PASS private sample download version ' + str(file['Id']), flush=True)
_, home = page('/')
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', home).group(1)
with client.open(urllib.request.Request(base + '/Account/Logout', data=urllib.parse.urlencode({'__RequestVerificationToken':token}).encode()), timeout=30) as response:
    assert '/Account/Login' in response.url
(repo / 'artifacts/sample-data/live-checks.json').write_text(json.dumps(checks, indent=2), encoding='utf-8')
print('PASS live sample checks complete; no business POST or external messages sent.')
