"""Delete exactly the eight requested HRM profiles through existing protected actions."""
import html,http.cookiejar,json,os,re,ssl,sys,time,urllib.error,urllib.parse,urllib.request,uuid
from pathlib import Path

targets={1140:'NV000122',1141:'NV000123',1142:'NV000124',1146:'NV000128',1148:'NV000130',1149:'NV000131',1151:'NV000133',1153:'NV000135'}
base='https://localhost:7191'
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
client=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base+path,timeout=45) as response:return response.read().decode('utf-8')
def post(path,body):
    with client.open(base+path,urllib.parse.urlencode(body).encode(),timeout=45) as response:return response.read().decode('utf-8')
def token(html):return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',html).group(1)
post('/Account/Login',{'userName':account['UserName'],'password':account['Password'],'__RequestVerificationToken':token(get('/Account/Login'))})
mode=sys.argv[1]
for employee,code in targets.items():
    if mode=='profiles' and len(sys.argv)>2 and employee<int(sys.argv[2]):continue
    try:page=get('/Employee/Delete/'+str(employee))
    except urllib.error.HTTPError as error:
        if mode=='profiles' and error.code==404:
            print(json.dumps({'employeeCode':code,'state':'AlreadyDeleted'}),flush=True)
            continue
        raise
    if code not in page:raise RuntimeError('Employee identity changed; no deletion requested.')
    if mode=='biometrics':
        profile=json.loads(get('/EmployeeBiometrics/Profile?employeeId='+str(employee)))
        if profile['employeeCode']!=code:raise RuntimeError('Employee code mismatch.')
        records=profile['fingerprints']+([profile['face']] if profile['face'] else [])
        for record in records:
            request=uuid.uuid5(uuid.NAMESPACE_URL,f'hrm/user-requested-employee-deletion/2026-12-08/{employee}/{record["fingerSlot"]}')
            if record['deletionRequested']:
                print(json.dumps({'employeeCode':code,'state':'DeletionAlreadyRequested'}),flush=True)
                continue
            operation=json.loads(post('/EmployeeBiometrics/Delete',{'employeeId':employee,'deviceId':record['sourceDeviceId'],'fingerSlot':record['fingerSlot'],
                'expectedRevision':record['revision'],'deleteAll':'true','clientRequestId':str(request),'__RequestVerificationToken':token(page)}))
            print(json.dumps({'employeeCode':code,'operationId':operation['id'],'state':operation['state']}),flush=True)
    elif mode=='profiles':
        profile=json.loads(get('/EmployeeBiometrics/Profile?employeeId='+str(employee)))
        if profile['face'] or profile['fingerprints']:raise RuntimeError('Biometric data is still present; employee retained.')
        response=post('/Employee/Delete',{'id':employee,'__RequestVerificationToken':token(page)})
        if 'Xóa nhân viên thành công' not in html.unescape(response):raise RuntimeError('Deletion did not report success; inspect employee '+code)
        print(json.dumps({'employeeCode':code,'state':'Deleted'}),flush=True)
    else:raise RuntimeError('Expected biometrics or profiles mode.')
