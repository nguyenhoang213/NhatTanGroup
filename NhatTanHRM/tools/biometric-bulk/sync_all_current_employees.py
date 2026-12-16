"""Resume one checked bulk request per online terminal; never grant overwrite consent."""
import http.cookiejar,json,os,re,ssl,sys,time,urllib.parse,urllib.request,uuid
from pathlib import Path

sys.stdout.reconfigure(encoding='utf-8')
base='https://localhost:7191'
checkpoint=Path('artifacts/face-url-transfer/all-current-employees-sync.json')
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
client=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base+path,timeout=60) as response:return response.read().decode('utf-8')
def post(path,body):
    with client.open(base+path,urllib.parse.urlencode(body).encode(),timeout=60) as response:return response.read().decode('utf-8')
def token(page):return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',page).group(1)
post('/Account/Login',{'userName':account['UserName'],'password':account['Password'],'__RequestVerificationToken':token(get('/Account/Login'))})
csrf=token(get('/Employee/Details/1085?tab=biometrics'))
state=json.loads(checkpoint.read_text(encoding='utf-8')) if checkpoint.exists() else {'requests':{},'batches':{}}
def save():checkpoint.write_text(json.dumps(state,ensure_ascii=False,indent=2),encoding='utf-8')
if len(sys.argv)>1 and sys.argv[1]=='start':
    devices=json.loads(get('/EmployeeBiometrics/Profile?employeeId=1085'))['devices']
    for device in devices:
        if not device['online'] or ('exclude-test' in sys.argv and device['id']==22):continue
        key=str(device['id'])
        if key in state['batches']:continue
        request=state['requests'].setdefault(key,str(uuid.uuid4()));save()
        result=json.loads(post('/EmployeeBiometrics/StartBulkSync',{'deviceId':key,'clientRequestId':request,'fingerprints':'true','face':'true','cards':'true','__RequestVerificationToken':csrf}))
        state['batches'][key]={'ids':result['ids']};save()
        print(json.dumps({'deviceId':device['id'],'batches':result['ids']},ensure_ascii=False),flush=True)
elif len(sys.argv)>1 and sys.argv[1]=='retry-transient':
    retries=state.setdefault('transientRetries',{})
    for key,batch in state['batches'].items():
        for status in batch.get('statuses',[]):
            for row in status['rows']:
                if row['state']!='Failed' or '\u0111\u1ed3ng th\u1eddi' not in row['message'] or row['kind'] not in ['SyncUser','Sync']:continue
                source=row['operationId']
                if source in retries:continue
                request=str(uuid.uuid5(uuid.NAMESPACE_URL,'hrm/retry-concurrency/'+source))
                result=json.loads(post('/EmployeeBiometrics/'+row['kind'],{'employeeId':row['employeeId'],'deviceId':key,'fingerSlot':row['slot'],'expectedRevision':row['revision'],'clientRequestId':request,'confirmOverwrite':'false','__RequestVerificationToken':csrf}))
                retries[source]={'employeeId':row['employeeId'],'deviceId':int(key),'id':result['id']};save()
                print(json.dumps(retries[source]),flush=True)
elif len(sys.argv)>1 and sys.argv[1]=='status-transient':
    for retry in state.get('transientRetries',{}).values():
        result=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':retry['employeeId'],'id':retry['id']})))
        retry['state']=result['state'];retry['message']=result['message'];save()
        print(json.dumps(retry,ensure_ascii=False),flush=True)
else:
    for key,batch in state['batches'].items():
        statuses=[json.loads(get('/EmployeeBiometrics/BulkSyncStatus?id='+op)) for op in batch['ids']]
        batch['statuses']=statuses;save()
        for status in statuses:print(json.dumps({k:status[k] for k in ['deviceId','deviceName','state','busy','total','completed','waiting','problems','unsupported']},ensure_ascii=False),flush=True)
