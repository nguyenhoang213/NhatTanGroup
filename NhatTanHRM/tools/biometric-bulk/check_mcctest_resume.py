"""Read an empty test inventory or verify the two explicitly selected common IDs."""
import http.cookiejar,json,os,re,ssl,sys,time,urllib.parse,urllib.request,uuid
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
csrf=token(get('/Employee/Details/1014?tab=biometrics'))
def command(kind,employee,request):
    op=json.loads(post('/EmployeeBiometrics/'+kind,{'employeeId':employee,'deviceId':22,'fingerSlot':0,'clientRequestId':str(request),'activateAttendanceAccess':'false','__RequestVerificationToken':csrf}))
    for attempt in range(50):
        op=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':employee,'id':op['id']})))
        if not op['busy']:break
        time.sleep(1)
    if op['state']!='Completed':raise RuntimeError(json.dumps({'id':op['id'],'state':op['state'],'message':op['message']},ensure_ascii=False))
    return op
mode=sys.argv[1]
if mode=='inventory':
    op=command('ReadUsers',1014,uuid.uuid4())
    users=json.loads(get('/EmployeeBiometrics/InventoryPreview?employeeId=1014&id='+op['id']))
    if users:raise RuntimeError('Test inventory is no longer empty; no resume requested.')
    result={'operationId':op['id'],'count':0}
    Path('artifacts/face-url-transfer/mcctest-empty-inventory.json').write_text(json.dumps(result),encoding='utf-8')
    print(json.dumps(result),flush=True)
elif mode=='verify-results':
    results=[]
    for employee,code in [(1159,'61'),(1160,'62')]:
        profile=json.loads(get('/EmployeeBiometrics/Profile?employeeId='+str(employee)))
        device=next(d for d in profile['devices'] if d['id']==22)
        if device['employeeDeviceCode']!=code or device['identityState']!='UserVerified':raise RuntimeError('Common ID is not verified on MCCTEST.')
        history=json.loads(get('/EmployeeBiometrics/History?employeeId='+str(employee)))
        completed=next((h for h in history if h['deviceId']==22 and h['action']=='SyncUser' and h['state']=='Completed'),None)
        if not completed:raise RuntimeError('No completed native profile verification.')
        results.append({'employeeId':employee,'code':code,'state':'UserVerified','operationId':completed['operationId']})
    Path('artifacts/face-url-transfer/mcctest-resume-verified.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
    print(json.dumps(results),flush=True)
elif mode=='verify':
    for employee,code in [(1159,'61'),(1160,'62')]:
        op=command('SyncUser',employee,uuid.uuid5(uuid.NAMESPACE_URL,f'hrm/mcctest/reopened/2026-12-08/{employee}/{code}'))
        print(json.dumps({'employeeId':employee,'code':code,'state':op['state'],'operationId':op['id']}),flush=True)
    op=command('ReadUsers',1014,uuid.uuid4())
    users=json.loads(get('/EmployeeBiometrics/InventoryPreview?employeeId=1014&id='+op['id']))
    for employee,code in [(1159,'61'),(1160,'62')]:
        if not any(u['code']==code and u['employeeId']==employee and not u['requiresConfirmation'] for u in users):raise RuntimeError('Common ID readback did not match the selected employee.')
    print(json.dumps({'verifiedCommonIds':['61','62'],'deviceUsers':len(users)}),flush=True)
else:raise RuntimeError('Expected inventory, verify, or verify-results mode.')
