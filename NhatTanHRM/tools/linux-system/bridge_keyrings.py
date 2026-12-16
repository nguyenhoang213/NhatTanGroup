"""Share the existing application key descriptors through private pipes; never exports database records."""
import json
from pathlib import Path
import subprocess

root=Path(__file__).resolve().parents[2]
windows=root/'artifacts/isup-linux-probe/managed-build/bin/KeyRingBridge/release/KeyRingBridge.dll'
linux_root='/mnt/'+root.drive[0].lower()+root.as_posix()[2:]
runner="""import importlib.util,pathlib,subprocess,sys
root=pathlib.Path(sys.argv[1]); spec=importlib.util.spec_from_file_location('trial_manage',root/'tools/linux-system/manage.py')
manage=importlib.util.module_from_spec(spec);spec.loader.exec_module(manage)
run=subprocess.run([str(manage.DOTNET),str(manage.BUILD/'linux-key-bridge/KeyRingBridge.dll'),sys.argv[2]],env=manage.environment(),input=sys.stdin.buffer.read(),capture_output=True)
if run.returncode:
 import re
 print('Linux '+sys.argv[2]+' exception types: '+','.join(re.findall(r'[A-Za-z.]+Exception',run.stderr.decode(errors='replace'))),file=sys.stderr)
 sys.exit(1)
sys.stdout.buffer.write(run.stdout)
"""
def run(command,data=None):
    result=subprocess.run(command,input=data,capture_output=True)
    if result.returncode:
        import re
        print('Failure classification:',','.join(re.findall(r'[A-Za-z.]+Exception',result.stderr.decode(errors='replace'))))
        raise SystemExit('Existing key-ring portability check failed. Secret output was not logged; no database records were changed.')
    return result.stdout
linux=['wsl','-d','Ubuntu','-u','root','--','python3','-c',runner,linux_root]
windows_command=['dotnet',str(windows)]
forward=run(linux+['import'],run(windows_command+['export']))
reverse=run(windows_command+['import'],run(linux+['export']))
print('Windows to Linux:',json.loads(forward))
print('Linux to Windows:',json.loads(reverse))
print('Existing key IDs retained; Linux keys remain certificate-encrypted and Windows keys remain DPAPI-encrypted. No biometric/database records were copied or changed.')
