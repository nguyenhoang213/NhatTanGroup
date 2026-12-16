"""Run an explicitly selected audited device diagnostic without printing environment secrets."""
import subprocess
import sys
from manage import BUILD,DOTNET,environment

if len(sys.argv)<3:
    raise SystemExit('Usage: DeviceID Probe/ReadUsers/CardRead/Capture/Discard [slot] [capture ID]')
result=subprocess.run([str(DOTNET),str(BUILD/'linux-device-probe/DeviceFunctionProbe.dll'),*sys.argv[1:]],env=environment(),timeout=85)
raise SystemExit(result.returncode)
