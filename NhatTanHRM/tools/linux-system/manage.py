"""Run Development Linux Web/Worker: loopback SDK smoke test or explicitly scoped LAN device trial."""
import argparse
import json
import os
from pathlib import Path
import signal
import socket
import subprocess
import sys
import time

REPO = Path(__file__).resolve().parents[2]
BUILD = REPO / 'artifacts/isup-linux-probe'
STATE = Path('/opt/quanlynhansu-test/system')
DOTNET = Path('/opt/quanlynhansu-test/dotnet/dotnet')
APPS = {'web': BUILD / 'linux-web/NhatTanHRM.dll',
        'worker': BUILD / 'linux-worker/NhatTanHRM.ISUP.Worker.dll'}

def process_matches(pid, dll):
    try:
        return str(dll).encode() in Path(f'/proc/{pid}/cmdline').read_bytes().split(b'\0')
    except FileNotFoundError:
        return False

def prepare():
    STATE.mkdir(mode=0o700, parents=True, exist_ok=True)
    STATE.chmod(0o700)
    cert = STATE / 'key-protection.pfx'
    if not cert.exists():
        password = STATE / 'certificate-password'
        password.write_text(os.urandom(32).hex(), encoding='ascii')
        password.chmod(0o600)
        subprocess.run(['openssl', 'req', '-x509', '-newkey', 'rsa:3072', '-nodes',
                        '-keyout', str(STATE / 'private.pem'), '-out', str(STATE / 'certificate.pem'),
                        '-days', '90', '-subj', '/CN=NhatTanHRM Linux local trial'],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        (STATE / 'private.pem').chmod(0o600)
        subprocess.run(['openssl', 'pkcs12', '-export', '-inkey', str(STATE / 'private.pem'),
                        '-in', str(STATE / 'certificate.pem'), '-out', str(cert),
                        '-passout', 'file:' + str(password)], check=True)
        cert.chmod(0o600)

def environment():
    env = os.environ.copy()
    for name in list(env):
        if name.startswith(('Isup__', 'ConnectionStrings__', 'Kestrel__', 'ASPNETCORE_')):
            env.pop(name)
    configured = STATE / 'connection-string'
    connection = configured.read_text().strip() if configured.exists() else (
        'Server=tcp:127.0.0.1,1;Database=HRM_DB;User ID=linux_unconfigured;'
        'Password=NotConfigured;Encrypt=True;TrustServerCertificate=True;Connect Timeout=1;ConnectRetryCount=0')
    env.update({
        'DOTNET_ENVIRONMENT': 'Development', 'ASPNETCORE_ENVIRONMENT': 'Development',
        'ASPNETCORE_URLS': 'http://127.0.0.1:5086', 'DOTNET_EnableDiagnostics': '0',
        'ConnectionStrings__DefaultConnection': connection,
        'Isup__KeyProtection__Directory': str(STATE / 'keys'),
        'Isup__KeyProtection__CertificatePath': str(STATE / 'key-protection.pfx'),
        'Isup__KeyProtection__CertificatePassword': (STATE / 'certificate-password').read_text().strip(),
        'Isup__SdkPath': str(BUILD / 'package/runtimes/linux-x64/native'),
        'Isup__ListenAddress': '127.0.0.1', 'Isup__AdvertisedAddress': '127.0.0.1',
        'Isup__CmsPort': '17660', 'Isup__AlarmTcpPort': '17661', 'Isup__AlarmUdpPort': '17661',
        'Isup__AlarmServerType': '2', 'Isup__LinuxSdkTrial': 'true',
        'Isup__BiometricsEnabled': 'false', 'Isup__BiometricTestEnabled': 'false',
        'Isup__BiometricsOnly': 'false', 'Isup__AlarmSpoolDirectory': str(STATE / 'spool'),
    })
    lib = BUILD / 'package/runtimes/linux-x64/native'
    env['LD_LIBRARY_PATH'] = str(lib) + ':' + str(lib / 'HCAapSDKCom')
    document_storage = STATE / 'document-storage-path'
    if document_storage.exists():
        document_path = document_storage.read_text(encoding='utf-8').strip()
        if not Path(document_path).is_absolute():
            raise ValueError('Document storage must be an absolute private path.')
        env['Documents__StoragePath'] = document_path
    smtp = STATE / 'smtp-settings.json'
    if smtp.exists():
        for key, value in json.loads(smtp.read_text(encoding='utf-8')).items():
            if key in ('Host', 'Port', 'UserName', 'Password', 'FromAddress', 'FromName') and value is not None:
                env['Email__Smtp__' + key] = str(value)
    devices = STATE / 'isup-device-settings.json'
    if devices.exists():
        settings = json.loads(devices.read_text(encoding='utf-8'))
        env.update({'Isup__LinuxSdkTrial': 'false', 'Isup__LinuxDeviceTrial': 'true',
                    'Isup__ListenAddress': settings['ListenAddress'],
                    'Isup__AdvertisedAddress': settings['AdvertisedAddress']})
        env['Isup__HistoryPollMinutes']=str(settings.get('HistoryPollMinutes',10))
        if settings.get('BiometricsEnabled',False):
            env.update({'Isup__BiometricsEnabled':'true','Isup__LinuxBiometricTrial':'true'})
            if settings.get('FaceImageBaseUrl'):
                env['Isup__FaceImageBaseUrl']=settings['FaceImageBaseUrl']
                env['Isup__FaceImageListenUrl']='http://'+settings['ListenAddress']+':17662'
        for index, device in enumerate(settings['AllowedDevices']):
            env['Isup__LinuxDeviceAllowedDevices__' + str(index)] = device
        for device, key in settings.get('Devices', {}).items():
            env['Isup__Devices__' + device] = key
        for device, ciphertext in settings.get('Sources', {}).items():
            env['Isup__LinuxDeviceKeySources__' + device] = ciphertext
    return env

def status():
    path = STATE / 'processes.json'
    rows = json.loads(path.read_text()) if path.exists() else {}
    return {name: {'pid': rows.get(name), 'running': bool(rows.get(name) and process_matches(rows[name], dll))}
            for name, dll in APPS.items()}

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=['start', 'stop', 'status'])
    parser.add_argument('--app', choices=['all', 'web', 'worker'], default='all')
    args = parser.parse_args()
    selected = APPS if args.app == 'all' else {args.app: APPS[args.app]}
    if sys.platform != 'linux':
        sys.exit('Run this script inside Linux/WSL.')
    if args.action == 'start':
        for dll in selected.values():
            if not dll.exists():
                sys.exit('Publish output missing: ' + str(dll))
        prepare()
        if any(row['running'] for name, row in status().items() if name in selected):
            sys.exit('A trial process is already running; inspect status first.')
        process_file = STATE / 'processes.json'
        rows = json.loads(process_file.read_text()) if process_file.exists() else {}
        env = environment()
        for name, dll in selected.items():
            logpath = STATE / (name + '.log')
            with logpath.open('wb') as log:
                logpath.chmod(0o600)
                proc = subprocess.Popen([str(DOTNET), str(dll)], cwd=dll.parent, env=env,
                                        stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                                        start_new_session=True)
                rows[name] = proc.pid
            (STATE / 'processes.json').write_text(json.dumps(rows))
        deadline = time.monotonic() + 30
        while time.monotonic() < deadline:
            # Inspect listeners without sending empty connections to the native MQTT server.
            listeners = subprocess.run(['ss', '-H', '-lnt'], capture_output=True, text=True, check=True).stdout.splitlines()
            expected = ([('127.0.0.1', 5086)] if 'web' in selected else []) + ([(env['Isup__ListenAddress'], 17660), (env['Isup__ListenAddress'], 17661)] if 'worker' in selected else [])
            ready = all(any(line.split()[3] == f'{address}:{port}' for line in listeners) for address, port in expected)
            if ready:
                break
            if not all(row['running'] for name, row in status().items() if name in selected):
                sys.exit('A trial process exited; inspect the private Web/Worker logs.')
            time.sleep(.2)
        else:
            sys.exit('Trial ports are not ready after 30 seconds; inspect private logs.')
        print('Started Development Web/Worker trial. SQL configuration present:', (STATE / 'connection-string').exists())
    elif args.action == 'stop':
        for name, row in status().items():
            if name in selected and row['running']:
                os.kill(row['pid'], signal.SIGTERM)
        deadline = time.monotonic() + 20
        while any(row['running'] for name, row in status().items() if name in selected) and time.monotonic() < deadline:
            time.sleep(.2)
    print(json.dumps(status(), indent=2))

if __name__ == '__main__':
    main()
