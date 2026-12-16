"""Offline HTML/fetch fixtures only; no application host/database."""
from pathlib import Path
from contextlib import redirect_stdout, redirect_stderr
import runpy
import subprocess

root = Path(__file__).resolve().parents[2]
node = root / 'artifacts/tools/python-playwright/playwright/driver/node.exe'
subprocess.run([str(node), '--check', str(root / 'src/NhatTanHRM.Web/wwwroot/js/work-collaboration.js')], check=True)
for name in ['task-workflow', 'task-editing', 'task-create', 'customization', 'task-metadata', 'task-repeating', 'collaboration']:
 output = root / 'artifacts/workspace-phase7' / ('browser-' + name + '.txt')
 with output.open('w', encoding='utf-8') as stream, redirect_stdout(stream), redirect_stderr(stream):
  runpy.run_path(str(root / 'tests/NhatTanHRM.Tests/Workspace' / ('browser-' + name + '.py')), run_name='__main__')
 print(output.read_text(encoding='utf-8').strip().splitlines()[-1], flush=True)
