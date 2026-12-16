"""Write initial private systemd configuration interactively; never echo or hardcode credentials."""
import getpass
import ipaddress
import os
from pathlib import Path
import pwd

if os.geteuid()!=0:raise SystemExit('Run sudo python3 configure-production.py on the VPS.')
root=Path('/etc/nhattangroup/hrm');gid=pwd.getpwnam('hrm').pw_gid
path=root/'common.env'
content=path.read_text()
if 'REPLACE_LOCALLY' not in content:raise SystemExit('Existing configured file retained. Edit locally with sudoedit; this initializer never overwrites live configuration.')
sql=getpass.getpass('SQL password for hrm_app: ')
pfx=getpass.getpass('Password of imported key-protection.pfx: ')
if not sql or not pfx:raise SystemExit('Passwords cannot be empty.')
def quote(value):
    if '\n' in value or '\r' in value or '\x00' in value:raise SystemExit('Invalid multiline credential.')
    return '"'+value.replace('\\','\\\\').replace('"','\\"')+'"'
connection='Server=tcp:127.0.0.1,1433;Database=HRM_DB;User ID=hrm_app;Password="'+sql.replace('"','""')+'";Encrypt=True;TrustServerCertificate=True;Connect Timeout=10;Application Name=NhatTanHRM'
lines=[]
for line in content.splitlines():
    if line.startswith('ConnectionStrings__DefaultConnection='):line='ConnectionStrings__DefaultConnection='+quote(connection)
    elif line.startswith('Isup__KeyProtection__CertificatePassword='):line='Isup__KeyProtection__CertificatePassword='+quote(pfx)
    lines.append(line)
path.write_text('\n'.join(lines)+'\n');os.chmod(path,0o640);os.chown(path,0,gid)
print('common.env configured privately; no application started. Worker remains disabled pending explicit commissioning.')
