"""Merge an explicitly uploaded transfer archive, never overwrite differing Production files."""
import argparse
import filecmp
import os
from pathlib import Path
import pwd
import shutil
import subprocess
import tarfile
import tempfile

p=argparse.ArgumentParser(description=__doc__);p.add_argument('archive',type=Path);a=p.parse_args()
if os.geteuid()!=0:p.error('Run with sudo on the target VPS.')
root=Path('/var/lib/nhattangroup/hrm');config=Path('/etc/nhattangroup/hrm')
for app in ('web','worker'):
    if subprocess.run(['systemctl','is-active','--quiet','nhattangroup-hrm-'+app]).returncode==0:p.error('Target apps must be stopped before importing shared data.')
account=pwd.getpwnam('hrm')
with tempfile.TemporaryDirectory(prefix='hrm-import-') as temp:
    stage=Path(temp)
    with tarfile.open(a.archive,'r:gz') as archive:
        for m in archive.getmembers():
            path=Path(m.name)
            if path.is_absolute() or '..' in path.parts or not (m.isfile() or m.isdir()) or path.parts[0] not in ('data','spool','private'):p.error('Unexpected archive member.')
        archive.extractall(stage,filter='data')
    mappings=[(stage/'data',root/'data'),(stage/'spool',root/'spool'),(stage/'private/keys',root/'keys')]
    singles=[(stage/'private/key-protection.pfx',config/'key-protection.pfx'),(stage/'private/key-transfer-probe.txt',config/'key-transfer-probe.txt')]
    pending=[]
    for source,target in mappings:
        if not source.exists():continue
        if target.is_symlink():p.error('Target storage must not be a symlink.')
        for item in source.rglob('*'):
            if item.is_file():pending.append((item,target/item.relative_to(source),0o600))
    pending.extend((s,t,0o640) for s,t in singles)
    for source,target,mode in pending:
        if not source.is_file():p.error('Missing required private transfer material.')
        resolved=target.resolve(strict=False)
        if resolved!=target or not (target.is_relative_to(root) or target.is_relative_to(config)):p.error('Destination traverses a link or leaves target roots.')
        if target.exists() and (not target.is_file() or not filecmp.cmp(source,target,shallow=False)):p.error('Existing file differs; reconcile deliberately: '+str(target))
    for source,target,mode in pending:
        target.parent.mkdir(parents=True,exist_ok=True)
        if not target.exists():shutil.copyfile(source,target)
        os.chmod(target,mode);os.chown(target,0 if target.is_relative_to(config) else account.pw_uid,account.pw_gid)
    for base in (root/'data',root/'spool',root/'keys'):
        for directory,_,_ in os.walk(base):os.chmod(directory,0o700);os.chown(directory,account.pw_uid,account.pw_gid)
print(f'Imported/verified {len(pending)} files. Existing differing files are never overwritten. Services remain stopped.')
