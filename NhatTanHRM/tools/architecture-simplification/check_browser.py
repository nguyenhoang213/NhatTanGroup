"""Real feature JS and offline HTML fixtures only; no ASP.NET host or database."""
from pathlib import Path
from contextlib import redirect_stdout,redirect_stderr
import runpy,subprocess
root=Path(__file__).resolve().parents[2]
node=root/'artifacts/tools/python-playwright/playwright/driver/node.exe'
for script in list((root/'src/NhatTanHRM.Web/wwwroot/js').glob('work*.js')):
 subprocess.run([str(node),'--check',str(script)],check=True)
for name in ['task-workflow','task-editing','task-create','customization','task-metadata','task-repeating','collaboration','reports']:
 output=root/'artifacts/architecture-simplification'/('browser-'+name+'.txt')
 with output.open('w',encoding='utf-8') as stream,redirect_stdout(stream),redirect_stderr(stream):
  runpy.run_path(str(root/'tests/NhatTanHRM.Tests/Workspace'/('browser-'+name+'.py')),run_name='__main__')
 print(output.read_text(encoding='utf-8').strip().splitlines()[-1],flush=True)
