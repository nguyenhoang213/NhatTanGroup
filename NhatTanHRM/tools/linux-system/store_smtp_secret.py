"""Copy only existing SMTP user-secrets to the private WSL trial settings, through stdin."""
import json
import os
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2]
secret_id = ET.parse(root / 'src/NhatTanHRM.Web/NhatTanHRM.csproj').getroot().findtext('.//UserSecretsId')
if not secret_id:
    raise SystemExit('The application has no user-secrets identifier.')
source = Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets' / secret_id / 'secrets.json'
data = json.loads(source.read_text(encoding='utf-8-sig'))
nested = data.get('Email', {}).get('Smtp', {})
settings = {key: data.get('Email:Smtp:' + key, nested.get(key))
            for key in ('Host', 'Port', 'UserName', 'Password', 'FromAddress', 'FromName')}
if not all(settings.get(key) for key in ('Host', 'Port', 'UserName', 'Password', 'FromAddress')):
    raise SystemExit('SMTP user-secrets are incomplete; nothing was transferred.')
writer = """import json,os,pathlib,sys
data=json.load(sys.stdin)
path=pathlib.Path('/opt/quanlynhansu-test/system/smtp-settings.json')
path.parent.mkdir(parents=True,exist_ok=True,mode=0o700)
with os.fdopen(os.open(path,os.O_WRONLY|os.O_CREAT|os.O_TRUNC,0o600),'w',encoding='utf-8') as target: json.dump(data,target)
path.chmod(0o600)
"""
result = subprocess.run(['wsl', '-d', 'Ubuntu', '-u', 'root', '--', 'python3', '-c', writer],
                        input=json.dumps(settings), encoding='utf-8', capture_output=True)
if result.returncode:
    raise SystemExit('SMTP settings could not be transferred to WSL; secret values were not logged.')
print('SMTP settings copied to the private Linux trial directory (mode 0600).')
