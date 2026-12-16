"""Read-only device capability probe for the failed restaurant face upload."""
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
page=get('/Employee/Details/1159?tab=biometrics')
operation=json.loads(post('/EmployeeBiometrics/Probe',{'employeeId':1159,'deviceId':9,'fingerSlot':0,'clientRequestId':str(uuid.uuid4()),'__RequestVerificationToken':token(page)}))
for attempt in range(25):
    operation=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':1159,'id':operation['id']})))
    if not operation['busy']:
        print(json.dumps({'id':operation['id'],'state':operation['state'],'capabilityMessage':operation['message'].split(' Tên đang lưu')[0]},ensure_ascii=False),flush=True)
        break
    time.sleep(1)
else:raise RuntimeError('Probe still pending; no mutation requested.')
