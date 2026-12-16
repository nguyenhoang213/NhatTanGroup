"""Apply only the two user-selected common IDs to online terminals, profiles only."""
import http.cookiejar,json,os,re,ssl,time,urllib.parse,urllib.request,uuid
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

base='https://localhost:7191'
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
client=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base+path,timeout=45) as response:return response.read().decode('utf-8')
def post(path,body):
    with client.open(base+path,urllib.parse.urlencode(body).encode(),timeout=45) as response:return response.read().decode('utf-8')
def token(html):return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',html).group(1)
post('/Account/Login',{'userName':account['UserName'],'password':account['Password'],'__RequestVerificationToken':token(get('/Account/Login'))})
csrf=token(get('/Employee/Details/1159?tab=biometrics'))
targets=[]
for employee,code in [(1159,'61'),(1160,'62')]:
    profile=json.loads(get('/EmployeeBiometrics/Profile?employeeId='+str(employee)))
    if profile['deviceEmployeeCode']!=code:raise RuntimeError('Selected common ID has not been adopted; no device writes requested.')
    for device in profile['devices']:
        if device['online']:targets.append((employee,code,device['id']))
def sync(target):
    employee,code,device=target
    request=uuid.uuid5(uuid.NAMESPACE_URL,f'hrm/uniform-ids/2026-12-08/{employee}/{code}/{device}')
    op=json.loads(post('/EmployeeBiometrics/SyncUser',{'employeeId':employee,'deviceId':device,'fingerSlot':0,'clientRequestId':str(request),'activateAttendanceAccess':'false','__RequestVerificationToken':csrf}))
    for attempt in range(60):
        op=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':employee,'id':op['id']})))
        if not op['busy']:break
        time.sleep(1)
    result={'employeeId':employee,'commonId':code,'deviceId':device,'operationId':op['id'],'state':op['state']}
    print(json.dumps(result,ensure_ascii=False),flush=True)
    return result
with ThreadPoolExecutor(max_workers=3) as pool:results=list(pool.map(sync,targets))
Path('artifacts/face-url-readback/fixed-id-sync-results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
