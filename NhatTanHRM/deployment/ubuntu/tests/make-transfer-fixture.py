"""Synthetic DPAPI portability fixture only; never reads the application's real key directory."""
import json
import os
from pathlib import Path
import secrets
import subprocess
import tarfile
import uuid

repo=Path(__file__).resolve().parents[3]
root=repo/'artifacts/linux-production'/('synthetic-transfer-'+uuid.uuid4().hex)
root.mkdir()
def run(args,env=None):
    result=subprocess.run(args,env=env,capture_output=True,text=True)
    if result.returncode:raise SystemExit('Synthetic key fixture failed: '+result.stderr)
    print(result.stdout.strip())
run(['dotnet',str(repo/'artifacts/build/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll'),'--suite','portable-keys',str(root/'source')])
before={p.name:p.read_bytes() for p in (root/'source').glob('*')}
password=secrets.token_urlsafe(28)
env=os.environ.copy();env['HRM_TRANSFER_PFX_PASSWORD']=password
run(['dotnet',str(repo/'artifacts/linux-production/portable-keys-windows/PortableKeys.dll'),'export',str(root/'private'),str(root/'source')],env)
assert before=={p.name:p.read_bytes() for p in (root/'source').glob('*')}, 'Export modified its source key ring'
(root/'fixture-password').write_text(password)
(root/'data/uploads').mkdir(parents=True);(root/'data/uploads/synthetic.txt').write_text('synthetic upload only')
(root/'spool').mkdir();(root/'spool/synthetic.jsonl').write_text('synthetic fixture, never replay\n')
with tarfile.open(root/'transfer.tar.gz','w:gz') as tar:
    for name in ('private','data','spool'):tar.add(root/name,arcname=name)
(repo/'artifacts/linux-production/synthetic-transfer-path.txt').write_text(str(root))
print('PASS portable export: synthetic DPAPI keys only; source byte-for-byte unchanged. Fixture:',root)
