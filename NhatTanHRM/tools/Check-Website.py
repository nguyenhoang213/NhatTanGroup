"""Read-only smoke check against an existing host; login uses existing local secrets."""
import http.cookiejar
import json
import os
from pathlib import Path
import re
import ssl
import sys
import urllib.parse
import urllib.request

base = sys.argv[1].rstrip('/')
secrets = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))
account = secrets.get('AdminAccount') or {
    'UserName': secrets.get('AdminAccount:UserName'),
    'Password': secrets.get('AdminAccount:Password')
}
if not account.get('UserName') or not account.get('Password'):
    raise RuntimeError('Existing local login configuration is unavailable; credentials are not printed.')
jar = http.cookiejar.CookieJar()
client = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar), urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base + path, timeout=45) as response:
        return response.status, response.url, response.read().decode('utf-8')

status, url, html = get('/Account/Login')
assert status == 200
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', html).group(1)
body = urllib.parse.urlencode({'userName':account['UserName'], 'password':account['Password'], '__RequestVerificationToken':token}).encode()
with client.open(urllib.request.Request(base + '/Account/Login', data=body), timeout=45) as response:
    assert response.status == 200 and '/Account/Login' not in response.url, 'Login failed'
print('PASS existing credentials, antiforgery and authentication cookie')
for path in ['/', '/Employee', '/Branch', '/Department', '/Position', '/ContractType', '/EmployeeContract', '/AccountManagement', '/AuthorizationV2', '/ApprovalInbox']:
    try:
        status, url, html = get(path)
        assert status == 200 and '/Account/Login' not in url and '/Home/Error' not in url, path
        assert '/Account/AccessDenied' not in url, path + ' denied'
        print('PASS GET ' + path)
    except urllib.error.HTTPError as error:
        print('FAIL GET ' + path + ': ' + str(error.code))
        raise
status, url, html = get('/WorkManagement')
assert status == 200 and 'data-work-management-observer' in html and '/Account/AccessDenied' not in url
assert '/WorkManagement' in get('/')[2], 'Admin sidebar has no work management route'
print('PASS unlinked admin sidebar and public work observation')
for path in ['/SystemWork', '/SystemWork?view=kanban', '/SystemWork?view=calendar']:
    status, url, html = get(path)
    assert status == 200 and '/Account/' not in url and 'wm-work-module' in html, path
    assert not re.search(r'>\s*Cá nhân\s*</a>', html), 'Personal tab in global assignment page'
    print('PASS SuperAdmin assignment page ' + path)
status, url, html = get('/SystemWork')
assert '/SystemWork' in get('/')[2], 'Admin sidebar has no assignment page'
workspace = re.search(r'href="/SystemWork(?:/Index)?\?workspaceId=(\d+)', html)
if workspace:
    status, url, html = get('/SystemWork/Create?workspaceId=' + workspace.group(1))
    assert status == 200 and '/Account/' not in url and 'IssuerEmployeeId' in html and 'WorkspaceVersion' in html
    print('PASS assignment form supports system issuer and workspace concurrency')
try:
    client.open(urllib.request.Request(base + '/SystemWork/Create', data=b''), timeout=30)
    raise AssertionError('Assignment endpoint accepted missing CSRF')
except urllib.error.HTTPError as error:
    assert error.code == 400
print('PASS assignment rejects missing CSRF before business mutation')
for path in ['/WorkManagement/Export', '/MyWork', '/WorkReports', '/Workspaces/Create', '/MySchedule']:
    status, url, html = get(path)
    assert status == 200 and '/Account/AccessDenied' in url, path
    print('PASS employee-only boundary for existing unlinked SuperAdmin: ' + path)
try:
    client.open(urllib.request.Request(base + '/Account/Logout', data=b''), timeout=30)
    raise AssertionError('Missing antiforgery token accepted')
except urllib.error.HTTPError as error:
    assert error.code == 400
print('PASS logout rejects missing antiforgery token')
status, url, html = get('/')
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', html).group(1)
with client.open(urllib.request.Request(base + '/Account/Logout', data=urllib.parse.urlencode({'__RequestVerificationToken':token}).encode()), timeout=30) as response:
    assert response.status == 200 and '/Account/Login' in response.url
status, url, html = get('/Employee')
assert '/Account/Login' in url
print('PASS logout and anonymous access boundary; no business POST submitted')
