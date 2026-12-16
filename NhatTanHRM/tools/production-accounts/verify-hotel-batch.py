"""Verify the requested batch without logging stored password hashes."""
import json
import subprocess
from pathlib import Path

base = Path('/opt/nhattangroup/staging/accounts-hotels-20261213')
p = subprocess.run(['python3', str(base / 'run.py'), '--verify'], text=True, capture_output=True)
if p.returncode:
    print(p.stdout)
    print(p.stderr)
    raise SystemExit(p.returncode)
report = json.loads(p.stdout)
assert report['Ready'] and report['Existing'] == 89 and report['ToCreate'] == 0
print(json.dumps({k: v for k, v in report.items() if k != 'Accounts'}, ensure_ascii=True))
query = 'SET NOCOUNT ON; SELECT UserName,PasswordHash FROM AspNetUsers FOR JSON PATH;'
p = subprocess.run(['docker', 'exec', '-i', 'sqlserver', 'bash', '-c',
    'export SQLCMDPASSWORD="${MSSQL_SA_PASSWORD:-$SA_PASSWORD}"; exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -d HRM_DB -b -y 0'],
    input=query, text=True, capture_output=True)
if p.returncode:
    raise SystemExit('Unable to read stored hashes for verification.')
payload = p.stdout[p.stdout.index('['):]
stored = {r['UserName']: r.get('PasswordHash') for r in json.loads(''.join(payload.splitlines()))}
expected = json.loads((base / 'password-hashes.json').read_text())
assert len(expected) == 89 and all(stored.get(k) == v for k, v in expected.items())
assert len(set(expected.values())) == 89
print(json.dumps({'StoredPasswordHashesMatched': 89, 'DistinctSaltedHashes': 89, 'TotalAccounts': len(stored)}))
(base / 'password-hashes.json').unlink()
print('Temporary remote hash input removed.')
