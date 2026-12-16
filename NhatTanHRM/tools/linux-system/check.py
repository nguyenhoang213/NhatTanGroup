"""Checks for the local Linux Web/Worker trial; never logs credentials."""
import json
import subprocess
import urllib.error
import urllib.request
from manage import APPS, BUILD, DOTNET, REPO, STATE, environment, status

rows = []
def check(ok, name):
    rows.append({'check': name, 'passed': bool(ok)})
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)

env = environment()
abi = BUILD / 'linux-reference/libisup_abi_probe.so'
if abi.exists():
    env['ISUP_LINUX_ABI_PROBE'] = str(abi)
run = subprocess.run([str(DOTNET), str(BUILD / 'tests/NhatTanHRM.Tests.dll'), '--suite', 'linux'],
                     env=env, cwd=REPO, capture_output=True, text=True, timeout=30)
(BUILD / 'linux-compatibility-tests.log').write_text(run.stdout + run.stderr)
check(run.returncode == 0, 'C# Linux compatibility and certificate key protection checks')
current = status()
check(all(row['running'] for row in current.values()), 'Real Linux Web and Worker processes remain running')
sockets = subprocess.run(['ss', '-lntup'], capture_output=True, text=True, check=True).stdout
for port in (5086, 17660, 17661):
    bound = [line for line in sockets.splitlines() if f':{port} ' in line]
    address = '127.0.0.1' if port == 5086 else env['Isup__ListenAddress']
    check(bool(bound) and all(line.split()[4] == f'{address}:{port}' for line in bound),
          f'Port {port} binds its explicitly configured address')
for path in ['/Account/Login', '/Employee', '/EmployeeBiometrics/BulkSync']:
    try:
        response = urllib.request.urlopen('http://127.0.0.1:5086' + path, timeout=5)
    except urllib.error.HTTPError as error:
        response = error
    content = response.read().decode('utf-8')
    if not (STATE / 'connection-string').exists():
        check(response.status == 503 and 'HRM_DB' in content, path + ' reports unavailable HRM_DB without bypassing startup checks')
    else:
        check(response.status in (200, 403), path + ' responds with configured SQL connection')
# Negative environment/listener/biometric cases are exercised as pure option tests
# by LinuxTests; never launch a Production Worker as part of this check.
(BUILD / 'linux-system-checks.json').write_text(json.dumps(rows, ensure_ascii=False, indent=2), encoding='utf-8')
raise SystemExit(0 if all(row['passed'] for row in rows) else 1)
