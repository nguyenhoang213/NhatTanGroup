"""Explicit user consent: server finger 7 -> Hoang, ID6, Red River only."""
import http.cookiejar,json,os,re,ssl,time,urllib.parse,urllib.request,uuid
from pathlib import Path
base='https://localhost:7191'
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
client=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base+path,timeout=45) as response:return response.read().decode('utf-8')
def post(path,body):
    with client.open(base+path,urllib.parse.urlencode(body).encode(),timeout=45) as response:return response.read().decode('utf-8')
def token(html):return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',html).group(1)
login=get('/Account/Login')
post('/Account/Login',{'userName':account['UserName'],'password':account['Password'],'__RequestVerificationToken':token(login)})
profile=json.loads(get('/EmployeeBiometrics/Profile?employeeId=1014'))
assert profile['employeeCode']=='NV000001'
device=next(row for row in profile['devices'] if row['id']==11)
assert device['employeeDeviceCode']=='6' and device['identityState']=='UserVerified'
finger=next(row for row in profile['fingerprints'] if row['fingerSlot']==7)
assert finger['dataFormat']=='Fingerprint' and not finger['deletionRequested']
revision=finger['revision']
request_id=str(uuid.uuid5(uuid.NAMESPACE_URL,f'NhatTanHRM/20261208/confirmed-server/1014/11/7/{revision}'))
csrf=token(get('/Employee/Details/1014?tab=biometrics'))
operation=json.loads(post('/EmployeeBiometrics/Sync',{'employeeId':1014,'deviceId':11,'fingerSlot':7,'expectedRevision':revision,'clientRequestId':request_id,'confirmOverwrite':'true','__RequestVerificationToken':csrf}))
print(json.dumps({'operationId':operation['id'],'requestId':request_id,'employeeId':1014,'deviceId':11,'deviceEmployeeCode':'6','slot':7,'revision':revision,'state':operation['state']}),flush=True)
previous=None
for attempt in range(60):
    operation=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':1014,'id':operation['id']})))
    if operation['state']!=previous:
        print(json.dumps({'state':operation['state'],'message':operation['message']},ensure_ascii=False),flush=True);previous=operation['state']
    if operation['state']=='Completed':
        verified=json.loads(get('/EmployeeBiometrics/Profile?employeeId=1014'))
        sample=next(row for row in verified['fingerprints'] if row['fingerSlot']==7)
        sync=next(row for row in sample['devices'] if row['deviceId']==11)
        assert sample['revision']==revision and sync['revision']==revision and sync['state']=='Synced' and sync['deviceEmployeeCode']=='6'
        print(json.dumps({'verified':True,'slot':7,'revision':revision,'sourceUnchanged':sample['sourceDeviceId']==finger['sourceDeviceId']}),flush=True)
        break
    if operation['state'] not in ('Queued','Running','Saving','Verifying','WaitingForDevice'):
        raise RuntimeError('Command needs review; no additional operation submitted.')
    time.sleep(1)
else:raise RuntimeError('Command remains pending; replay retains the same request ID.')
