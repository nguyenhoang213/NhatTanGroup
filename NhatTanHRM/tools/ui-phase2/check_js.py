import json,subprocess
from pathlib import Path
node=r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe'
results=[]
for path in Path('src/NhatTanHRM.Web/wwwroot/js').glob('*.js'):
    run=subprocess.run([node,'--check',str(path)],capture_output=True,text=True,encoding='utf-8',errors='replace')
    results.append({'file':str(path).replace('\\','/'),'exit':run.returncode,'error':run.stderr})
Path('docs/UI_REVIEW_PHASE2/javascript-syntax.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'files':len(results),'failures':sum(r['exit']!=0 for r in results)}))
raise SystemExit(any(r['exit']!=0 for r in results))
