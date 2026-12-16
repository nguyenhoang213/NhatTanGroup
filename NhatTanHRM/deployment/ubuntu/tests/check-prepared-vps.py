"""Dedicated Ubuntu-24.04 WSL deployment rehearsal. No real SQL, device, Windows-service or private source data."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import urllib.request
import urllib.error

repo=Path(__file__).resolve().parents[3]
bundle=repo/'artifacts/vps-deployment/quanlynhansu-linux-x64'
deploy=bundle/'deploy';root=Path('/var/lib/nhattangroup/hrm');app=Path('/opt/nhattangroup/hrm');config=Path('/etc/nhattangroup/hrm')
if os.geteuid()!=0 or 'microsoft' not in Path('/proc/sys/kernel/osrelease').read_text().lower() or 'VERSION_ID="24.04"' not in Path('/etc/os-release').read_text():raise SystemExit('Dedicated Ubuntu-24.04 WSL lab only.')
resume='--resume-synthetic' in sys.argv
fixture=Path(sys.argv[1]).resolve(strict=True)
if root.exists() or app.exists() or config.exists():
    if not resume or not (root/'data/uploads/synthetic.txt').is_file() or (config/'key-protection.pfx').read_bytes()!=(fixture/'private/key-protection.pfx').read_bytes():raise SystemExit('Lab target layout already exists; inspect before reusing it.')
    if any(subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-'+n]).returncode==0 for n in ('web','worker')):raise SystemExit('Lab apps must already be stopped before resuming.')
    (root/'data/uploads/synthetic.txt').write_text('synthetic upload only')
    (config/'common.env').write_text((deploy/'common.env.example').read_text())
checks=[]
def run(args,**kwargs):return subprocess.run([str(x) for x in args],check=True,**kwargs)
def check(name,ok):
    checks.append({'check':name,'passed':bool(ok)})
    (repo/'artifacts/linux-production/prepared-vps-checks.json').write_text(json.dumps(checks,indent=2))
    print(('PASS ' if ok else 'FAIL ')+name,flush=True)
    if not ok:raise RuntimeError(name)
if subprocess.run(['id','hrm'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode:
    run(['useradd','--system','--user-group','--home-dir',root,'--shell','/usr/sbin/nologin','hrm'])
run(['bash',deploy/'install-prepared-vps.sh'])
for name in ('web','worker'):
    run(['bash','-n',deploy/'publish.sh']);run(['bash',deploy/'publish.sh',name,bundle/name])
    check('Initial '+name+' publish does not start it',subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-'+name]).returncode!=0)
run(['systemd-analyze','verify','/etc/systemd/system/nhattangroup-hrm-web.service','/etc/systemd/system/nhattangroup-hrm-worker.service'])
check('Systemd units use hrm and shared TMPDIR with PrivateTmp=false',all('User=hrm' in Path('/etc/systemd/system/nhattangroup-hrm-'+n+'.service').read_text() and 'PrivateTmp=false' in Path('/etc/systemd/system/nhattangroup-hrm-'+n+'.service').read_text() for n in ('web','worker')) and 'TMPDIR='+str(root/'ipc') in (config/'common.env').read_text())
run(['python3',deploy/'import-shared-data.py',fixture/'transfer.tar.gz'])
run(['python3',deploy/'import-shared-data.py',fixture/'transfer.tar.gz'])
check('Import preserves paths and accepts identical files', (root/'data/uploads/synthetic.txt').read_text()=='synthetic upload only')
(root/'data/uploads/synthetic.txt').write_text('changed target fixture')
rejected=subprocess.run(['python3',str(deploy/'import-shared-data.py'),str(fixture/'transfer.tar.gz')],capture_output=True)
check('Import refuses to overwrite changed target files',rejected.returncode!=0 and (root/'data/uploads/synthetic.txt').read_text()=='changed target fixture')
password=(fixture/'fixture-password').read_text()
prompt_fixture="import getpass,runpy,sys; values=iter(sys.stdin.read().splitlines()); getpass.getpass=lambda _:next(values); runpy.run_path(sys.argv[1],run_name='__main__')"
configured=run(['python3','-c',prompt_fixture,deploy/'configure-production.py'],input='synthetic;"SQL\\password$only\n'+password+'\n',text=True,capture_output=True)
check('Private configuration does not echo entered values',password not in configured.stdout+configured.stderr and 'synthetic;"SQL' not in configured.stdout+configured.stderr)
common=(config/'common.env').read_text().replace('127.0.0.1,1433','127.0.0.1,1').replace('Connect Timeout=10','Connect Timeout=1')
(config/'common.env').write_text(common)
run(['bash',deploy/'verify-keyring.sh'])
check('Windows DPAPI master keys work under Linux hrm with certificate protection',True)
check('Data Protection files contain encrypted secrets',all('encryptedSecret' in p.read_text() and 'masterKey' not in p.read_text() for p in (root/'keys').glob('key-*.xml')))
native_env='LD_LIBRARY_PATH='+str(app/'native-sdk')+':'+str(app/'native-sdk/HCAapSDKCom')
run(['runuser','-u','hrm','--','env',native_env,'python3',deploy/'check-native.py',app/'native-sdk','--report',root/'state/native-test.json'])
check('Native SDK is readable but not writable by hrm',subprocess.run(['runuser','-u','hrm','--','test','-w',app/'native-sdk/libHCISUPCMS.so']).returncode!=0)
for part in ('keys','spool','ipc','state','data/PrivateUploads','data/App_Data','data/uploads'):
    run(['runuser','-u','hrm','--','touch',root/part/'permission-fixture'])
check('hrm can use all shared data and IPC directories',True)
sentinel=root/'data/PrivateUploads/permission-fixture'
settings=(config/'common.env').read_bytes()
run(['systemctl','start','nhattangroup-hrm-web'])
try:
    for attempt in range(60):
        try:
            request=urllib.request.Request('http://127.0.0.1:5086/Account/Login',headers={'Host':'one.nhattangroup.vn','X-Forwarded-Proto':'https'})
            with urllib.request.urlopen(request,timeout=2) as response:
                if response.status==200:break
        except urllib.error.HTTPError as response:
            if response.code==503 and 'HRM_DB' in response.read().decode():break
        except Exception:time.sleep(1)
    else:raise RuntimeError('Synthetic Production host did not respond.')
    check('Real Production web runs as hrm, blocks business routes with HTTP 503 while synthetic SQL is unreachable',True)
    run(['bash',deploy/'publish.sh','web',bundle/'web'])
    check('Updating a running Web restarts only Web and preserves data/config',subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-web']).returncode==0 and sentinel.exists() and (config/'common.env').read_bytes()==settings and subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-worker']).returncode!=0)
finally:run(['systemctl','stop','nhattangroup-hrm-web'])
with tempfile.TemporaryDirectory() as temp:
    temp=Path(temp)
    run(['openssl','req','-x509','-newkey','rsa:2048','-nodes','-subj','/CN=one.nhattangroup.vn','-days','1','-keyout',temp/'key.pem','-out',temp/'cert.pem'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    nginx=(deploy/'nginx.conf').read_text().replace('/etc/letsencrypt/live/one.nhattangroup.vn/fullchain.pem',str(temp/'cert.pem')).replace('/etc/letsencrypt/live/one.nhattangroup.vn/privkey.pem',str(temp/'key.pem'))
    (temp/'nginx.conf').write_text('pid '+str(temp/'nginx.pid')+'; error_log stderr; events {} http { '+nginx+' }')
    run(['nginx','-t','-c',temp/'nginx.conf'])
check('Nginx TLS/reverse-proxy configuration validates with a synthetic certificate',True)
check('Both lab app services left stopped; no Worker or device listener started',all(subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-'+n]).returncode!=0 for n in ('web','worker')))
print('Completed isolated deployment checks; no real database, Windows service or device changed.',flush=True)
