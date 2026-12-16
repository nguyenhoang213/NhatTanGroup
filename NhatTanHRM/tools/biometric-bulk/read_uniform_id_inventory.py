"""Read terminal IDs for a company-wide identity plan. No device writes or imports."""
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
csrf=token(get('/Employee/Details/1014?tab=biometrics'))
devices=json.loads(get('/EmployeeBiometrics/Devices?employeeId=1014'))
history=json.loads(get('/EmployeeBiometrics/History?employeeId=1014'))
def read(device):
    summary={'deviceId':device['id'],'deviceName':device['name'],'state':'Offline','users':[]}
    if not device['online']:
        print(json.dumps({k:v for k,v in summary.items() if k!='users'},ensure_ascii=False),flush=True)
        return summary
    prior=next((row for row in history if row['deviceId']==device['id'] and row['action']=='ReadUsers' and row['state']=='Completed'),None)
    op={'id':prior['operationId'],'state':'Completed','busy':False} if prior else json.loads(post('/EmployeeBiometrics/ReadUsers',{'employeeId':1014,'deviceId':device['id'],'clientRequestId':str(uuid.uuid4()),'__RequestVerificationToken':csrf}))
    summary['operationId']=op['id']
    for attempt in range(50):
        op=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':1014,'id':op['id']})))
        if not op['busy']:break
        time.sleep(1)
    summary['state']=op['state']
    if op['state']=='Completed':
        rows=json.loads(get('/EmployeeBiometrics/InventoryPreview?'+urllib.parse.urlencode({'employeeId':1014,'id':op['id']})))
        summary['users']=[{'code':row['code'],'employeeId':row['employeeId'],'conflict':row['requiresConfirmation']} for row in rows]
    print(json.dumps({k:v for k,v in summary.items() if k!='users'}|{'count':len(summary['users'])},ensure_ascii=False),flush=True)
    return summary
with ThreadPoolExecutor(max_workers=3) as pool:inventory=list(pool.map(read,devices))
destination=Path('artifacts/face-url-readback/uniform-id-inventory.json')
destination.write_text(json.dumps({'observedAt':time.time(),'devices':inventory},ensure_ascii=False,indent=2),encoding='utf-8')
