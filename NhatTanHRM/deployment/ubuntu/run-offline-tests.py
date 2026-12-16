"""Run explicit offline/RAM suites as the Linux service user in the WSL lab."""
import argparse
import json
import os
from pathlib import Path
import subprocess

repo = Path(__file__).resolve().parents[2]
build = repo / 'artifacts/linux-production'
suites = ('authorization', 'http', 'schedule-http', 'linux', 'biometric', 'attendance',
          'payroll', 'scheduling', 'workspace', 'notifications', 'startup', 'login',
          'history', 'address', 'relatives')
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('suites', nargs='+', choices=list(suites))
args = parser.parse_args()
if os.geteuid() != 0 or 'microsoft' not in Path('/proc/sys/kernel/osrelease').read_text().lower():
    raise SystemExit('Run in the dedicated WSL test distro, with runuser access.')
env = os.environ.copy()
for key in list(env):
    if key.startswith(('ConnectionStrings__', 'Isup__', 'Email__', 'WORK_')):
        env.pop(key)
env.update(TMPDIR='/var/lib/quanlynhansu/ipc', LD_LIBRARY_PATH='/opt/quanlynhansu/native-sdk:/opt/quanlynhansu/native-sdk/HCAapSDKCom',
           Isup__SdkPath='/opt/quanlynhansu/native-sdk', DOTNET_ENVIRONMENT='Development', ASPNETCORE_ENVIRONMENT='Development',
           TZ='Asia/Ho_Chi_Minh', DOTNET_EnableDiagnostics='0')
abi = repo / 'artifacts/isup-linux-probe/linux-reference/libisup_abi_probe.so'
if abi.exists():
    env['ISUP_LINUX_ABI_PROBE'] = str(abi)
report = build / 'offline-results.json'
results = json.loads(report.read_text(encoding='utf-8')) if report.exists() else []
for name in args.suites:
    path = build / 'tests/NhatTanHRM.Tests.dll'
    if not path.is_file():
        raise SystemExit('Publish the test suite first: ' + name)
    log = build / ('offline-' + name + '.log')
    with log.open('w', encoding='utf-8') as output:
        completed = subprocess.run(['runuser', '-u', 'quanlynhansu', '--', '/usr/bin/dotnet', str(path), '--suite', name],
            cwd=repo, env=env, stdout=output, stderr=subprocess.STDOUT, timeout=300)
    rows = log.read_text(encoding='utf-8', errors='replace').splitlines()
    print('\n'.join(rows[-6:]), flush=True)
    results = [result for result in results if result['suite'] != name]
    results.append({'suite': name, 'passed': completed.returncode == 0, 'log': log.name})
    report.write_text(json.dumps(results, indent=2), encoding='utf-8')
    if completed.returncode:
        raise SystemExit(completed.returncode)
