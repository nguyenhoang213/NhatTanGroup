"""Inspect all shipped Linux ELF libraries and load CMS/Alarm without Init, listeners or devices."""
import argparse
import ctypes
import json
import os
from pathlib import Path
import platform
import subprocess

p=argparse.ArgumentParser(description=__doc__);p.add_argument('sdk',type=Path);p.add_argument('--report',type=Path);a=p.parse_args()
sdk=a.sdk.resolve(strict=True)
if platform.system()!='Linux' or platform.machine()!='x86_64':p.error('Requires Linux x64.')
rows=[]
for lib in sorted(sdk.rglob('*.so*')):
    if not lib.is_file():continue
    with lib.open('rb') as stream:header=stream.read(20)
    if header[:4]!=b'\x7fELF' or header[4]!=2 or int.from_bytes(header[18:20],'little')!=62:raise SystemExit('Not an ELF x86-64 library: '+str(lib))
    result=subprocess.run(['ldd',str(lib)],capture_output=True,text=True)
    if result.returncode or 'not found' in result.stdout:raise SystemExit('Missing dependency for '+str(lib)+'\n'+result.stdout+result.stderr)
    rows.append({'library':str(lib.relative_to(sdk)),'dependencies':result.stdout.splitlines(),'passed':True})
if not rows:raise SystemExit('No SDK ELF libraries found.')
os.chdir(sdk)
for name,prefix in [('libHCISUPCMS.so','NET_ECMS'),('libHCISUPAlarm.so','NET_EALARM')]:
    lib=ctypes.CDLL(str(sdk/name))
    for symbol in ['Init','Fini','StartListen','StopListen','GetLastError','SetSDKInitCfg','SetSDKLocalCfg','SetLogToFile']:
        getattr(lib,prefix+'_'+symbol)
report={'platform':platform.platform(),'libraries':rows,'cmsAlarmLoad':True,'requiredExports':True,'sdkInitialized':False,'deviceTraffic':False}
if a.report:a.report.resolve().write_text(json.dumps(report,indent=2),encoding='utf-8')
print(f'PASS {len(rows)} ELF x64 libraries: dependencies resolved, CMS/Alarm loaded, required exports found; no SDK Init/listener/device.')
