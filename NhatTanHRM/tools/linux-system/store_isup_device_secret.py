"""Transfer only explicitly selected existing Windows device keys to private Linux trial configuration."""
import argparse
import json
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--server-address', required=True)
parser.add_argument('--device', action='append', required=True)
args = parser.parse_args()
root = Path(__file__).resolve().parents[2]
dll = root / 'artifacts/isup-linux-probe/managed-build/bin/IsupKeyExport/release/IsupKeyExport.dll'
result = subprocess.run(['dotnet', str(dll), *args.device], capture_output=True, encoding='utf-8')
if result.returncode:
    raise SystemExit('Selected device key read failed. Secret output was not logged.')
data = json.loads(result.stdout)
if data['Errors']:
    # Keys created on Linux must remain in the Linux key ring. Verify them there,
    # and transfer only keys protected by the existing Windows key ring.
    verifier = """import importlib.util,json,pathlib,subprocess,sys
root=pathlib.Path(sys.argv[1]); spec=importlib.util.spec_from_file_location('trial_manage',root/'tools/linux-system/manage.py')
manage=importlib.util.module_from_spec(spec); spec.loader.exec_module(manage)
result=subprocess.run([str(manage.DOTNET),str(manage.BUILD/'linux-key-check/IsupKeyExport.dll'),'--verify-linux',*sys.argv[2:]],env=manage.environment(),capture_output=True,text=True)
if result.returncode: sys.exit(1)
data=json.loads(result.stdout)
sys.exit(1 if data['Errors'] or data['Missing'] else 0)
"""
    linux_root = '/mnt/' + root.drive[0].lower() + root.as_posix()[2:]
    verified = subprocess.run(['wsl','-d','Ubuntu','-u','root','--','python3','-c',verifier,linux_root,*data['Errors']],capture_output=True)
    if verified.returncode:
        raise SystemExit('Device keys could not be verified on Windows or Linux: ' + ', '.join(data['Errors']))
    print('Existing Linux-protected device keys verified:', ', '.join(data['Errors']))
if data['Missing']:
    raise SystemExit('Active device key missing: ' + ', '.join(data['Missing']))
payload = {'AllowedDevices': args.device, 'Devices': data['Devices'], 'Sources': data['Sources'], 'AdvertisedAddress': args.server_address}
writer = """import json,os,pathlib,sys,subprocess
data=json.load(sys.stdin)
addresses=json.loads(subprocess.check_output(['ip','-j','-4','addr','show','dev','eth0']))
data['ListenAddress']=next(row['local'] for interface in addresses for row in interface['addr_info'] if row['scope']=='global')
path=pathlib.Path('/opt/quanlynhansu-test/system/isup-device-settings.json')
with os.fdopen(os.open(path,os.O_WRONLY|os.O_CREAT|os.O_TRUNC,0o600),'w',encoding='utf-8') as target: json.dump(data,target)
path.chmod(0o600)
"""
stored = subprocess.run(['wsl', '-d', 'Ubuntu', '-u', 'root', '--', 'python3', '-c', writer],
                        input=json.dumps(payload), capture_output=True, encoding='utf-8')
if stored.returncode: raise SystemExit('Private Linux device settings could not be stored. Secret values were not logged.')
print('Existing device keys transferred privately:', ', '.join(data['Devices']) or 'none')
print('Devices requiring web configuration:', ', '.join(data['Missing']) or 'none')
print('HRM_DB and Windows key ciphertext were not changed.')
