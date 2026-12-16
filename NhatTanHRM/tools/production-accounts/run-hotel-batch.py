"""Run only the requested account batch using the existing web environment."""
import os
import subprocess
import sys
from pathlib import Path

base = Path('/opt/nhattangroup/staging/accounts-hotels-20261213')
mode = sys.argv[1]
assert mode in ('--check', '--apply', '--verify')
pid = int(subprocess.check_output(['systemctl', 'show', 'nhattangroup-hrm-web', '--property=MainPID', '--value']))
assert pid > 0
env = os.environ.copy()
env.update(dict(v.split('=', 1) for v in Path(f'/proc/{pid}/environ').read_text().split('\0') if '=' in v))
env['HRM_ACCOUNT_PLAN'] = str(base / 'plan.json')
args = ['dotnet', str(base / 'tool/ProductionAccounts.dll'), mode]
if mode == '--apply':
    args.append(str(base / 'password-hashes.json'))
result = subprocess.run(args, cwd='/opt/nhattangroup/hrm/web', env=env, text=True, capture_output=True)
print(result.stdout)
print(result.stderr)
raise SystemExit(result.returncode)
