"""Read-only ownership and fingerprint-presence check for the requested ID change."""
import http.cookiejar,json,os,re,ssl,time,urllib.parse,urllib.request,uuid
from pathlib import Path
base='https://localhost:7191'
account=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets/8c8f5376-e2f1-41ab-8b37-3802d01ebcc9/secrets.json').read_text(encoding='utf-8-sig'))['AdminAccount']
client=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def get(path):
    with client.open(base+path,timeout=45) as response:return response.read().decode('utf-8')
def post(path,body):
    with client.open(base+path,urllib.parse.urlencode(body).encode(),timeout=45) as response:return response.read().decode('utf-8')
def token(page):return re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"',page).group(1)
post('/Account/Login',{'userName':account['UserName'],'password':account['Password'],'__RequestVerificationToken':token(get('/Account/Login'))})
csrf=token(get('/Employee/Details/1085?tab=biometrics'))
for device in [11,22]:
    op=json.loads(post('/EmployeeBiometrics/Probe',{'employeeId':1085,'deviceId':device,'fingerSlot':1,'clientRequestId':str(uuid.uuid4()),'__RequestVerificationToken':csrf}))
    for attempt in range(30):
        op=json.loads(get('/EmployeeBiometrics/Status?'+urllib.parse.urlencode({'employeeId':1085,'id':op['id']})))
        if not op['busy']:break
        time.sleep(1)
    print(json.dumps({'deviceId':device,'state':op['state'],'message':op['message']},ensure_ascii=False),flush=True)
