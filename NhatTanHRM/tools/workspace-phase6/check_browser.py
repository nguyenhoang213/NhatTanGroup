"""Only offline fixtures; no application host/database. Each fixture blocks external networking."""
from pathlib import Path
from contextlib import redirect_stdout,redirect_stderr
import runpy
root=Path(__file__).resolve().parents[2]
for name in ['task-workflow','task-editing','task-create','customization','task-metadata','task-repeating']:
 output=root/'artifacts/workspace-phase6'/('browser-'+name+'.txt')
 with output.open('w',encoding='utf-8') as stream,redirect_stdout(stream),redirect_stderr(stream):
  runpy.run_path(str(root/'tests/NhatTanHRM.Tests/Workspace'/('browser-'+name+'.py')),run_name='__main__')
 print(output.read_text(encoding='utf-8').strip().splitlines()[-1])
