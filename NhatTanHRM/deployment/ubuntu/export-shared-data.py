"""Explicit migration copy only; never stops Windows or exports SQL. Run from the deployment bundle on Windows."""
import argparse
import getpass
import os
from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--web-root', required=True, type=Path, help='Actual Windows website content root, not repository root')
p.add_argument('--documents', required=True, type=Path, help='Actual Documents:StoragePath')
p.add_argument('--work-request-attachments',type=Path,help='Optional external WorkRequests:AttachmentStoragePath')
p.add_argument('--attendance-explanations',type=Path,help='Optional external legacy AttendanceExplanation:StoragePath')
g=p.add_mutually_exclusive_group(required=True)
g.add_argument('--spool', type=Path, help='Actual Worker Isup:AlarmSpoolDirectory')
g.add_argument('--no-spool', action='store_true', help='Explicitly confirm no pending source spool')
p.add_argument('--output',required=True,type=Path)
a=p.parse_args()
if os.name!='nt':p.error('Run under the Windows account that owns the existing DPAPI key ring.')
web=a.web_root.resolve(strict=True);documents=a.documents.resolve(strict=True)
output=a.output.resolve()
if output.exists():p.error('Output already exists; choose a new explicitly named transfer file.')
if not output.parent.is_dir():p.error('Output parent must exist outside the source directories.')
sources=[(web/'PrivateUploads','data/PrivateUploads'),(web/'App_Data','data/App_Data'),(web/'wwwroot/uploads','data/uploads'),(documents,'data/PrivateUploads/Documents')]
if a.spool:sources.append((a.spool.resolve(strict=True),'spool'))
if a.work_request_attachments:sources.append((a.work_request_attachments.resolve(strict=True),'data/App_Data/WorkRequestAttachments'))
if a.attendance_explanations:sources.append((a.attendance_explanations.resolve(strict=True),'data/App_Data/AttendanceExplanations'))
for src,_ in sources:
    if output.is_relative_to(src.resolve()):p.error('Output must stay outside every source directory.')
password=getpass.getpass('New PFX encryption password (at least 16 characters, retain for Production config): ')
if len(password)<16 or password!=getpass.getpass('Repeat PFX password: '):p.error('Passwords differ or are too short.')
count=0
with tempfile.TemporaryDirectory(prefix='hrm-transfer-',dir=output.parent) as temp:
    stage=Path(temp)
    for src,relative in sources:
        dest=stage/relative;dest.mkdir(parents=True,exist_ok=True)
        if not src.exists():
            print('Absent optional website directory:',src);continue
        for item in src.rglob('*'):
            if item.is_symlink() or item.is_junction():raise SystemExit('Source contains a link; supply its resolved storage directory explicitly: '+str(item))
            if not item.is_file():continue
            target=dest/item.relative_to(src);target.parent.mkdir(parents=True,exist_ok=True)
            if target.exists() and target.read_bytes()!=item.read_bytes():raise SystemExit('Conflicting document sources: '+str(item))
            before=item.stat();shutil.copy2(item,target);after=item.stat()
            if (before.st_size,before.st_mtime_ns)!=(after.st_size,after.st_mtime_ns):raise SystemExit('A source file changed during copying; retry after it settles: '+str(item))
            count+=1
    env=os.environ.copy();env['HRM_TRANSFER_PFX_PASSWORD']=password
    helper=Path(__file__).resolve().parents[1]/'tools/portable-keys/windows/PortableKeys.dll'
    result=subprocess.run(['dotnet',str(helper),'export',str(stage/'private')],env=env,capture_output=True,text=True)
    env.pop('HRM_TRANSFER_PFX_PASSWORD',None);password=None
    if result.returncode:raise SystemExit('Key export failed under this Windows account. No transfer file created; source unchanged. Check account/key access without logging secrets.')
    with tarfile.open(output,'x:gz') as archive:
        for directory in stage.iterdir():archive.add(directory,arcname=directory.name)
print(f'Created private transfer archive: {output}; {count} copied business files. No SQL, Windows service or device changed.')
print('Copy over SSH only. Preserve the PFX password. This is a live snapshot: reconcile changes since the SQL restore before cutover.')
