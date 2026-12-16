"""Reuse Phase 1's view-route inventory against the guarded read-only host."""
import json,os,re
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path.cwd();out=root/'docs/UI_REVIEW_PHASE2';session=json.loads((root/'artifacts/ui-review-work/session.json').read_text())
plan=json.loads((root/'artifacts/ui-after-work/plan.json').read_text())
terms=json.loads((root/'artifacts/ui-review-work/private-redaction.json').read_text())
def safe(s):
    for term in terms:
        if len(term)>3:s=re.sub(re.escape(term),'[ẩn]',s,flags=re.I)
    s=re.sub(r'/\d+(?=/|\?|$)','/{id}',s)
    s=re.sub(r'[a-f0-9]{8}-[a-f0-9-]{27,}','{id}',s,flags=re.I)
    return s
results=[]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for actor in session['actors']:
        ctx=browser.new_context(viewport={'width':1366,'height':768})
        response=ctx.request.post(session['address']+'/__ui/session',headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['id']));assert response.status==204
        page=ctx.new_page();page.set_default_timeout(12000)
        page.route('**/*',lambda r:r.continue_() if r.request.method in ('GET','HEAD') and r.request.url.startswith(session['address']) else r.abort())
        for route in plan:
            path=route.get('path')
            if not path or route.get('missing'):continue
            errors=[]
            def onerror(e):errors.append(safe(str(e)))
            page.on('pageerror',onerror)
            try:
                response=page.goto(session['address']+path,wait_until='networkidle',timeout=20000)
                results.append({'actor':actor['label'],'controller':route['controller'],'action':route['action'],'http':response.status,'jsErrors':errors,'outerOverflow':page.evaluate('document.documentElement.scrollWidth>innerWidth+1')})
            except Exception as e:results.append({'actor':actor['label'],'controller':route['controller'],'action':route['action'],'error':safe(str(e))[:350]})
            page.remove_listener('pageerror',onerror)
        ctx.close()
    browser.close()
(out/'route-review.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
inventory=[{'view':str(path.relative_to(root/'src/NhatTanHRM.Web')).replace('\\','/'),'selects':path.read_text(encoding='utf-8-sig').count('<select')} for path in (root/'src/NhatTanHRM.Web/Views').rglob('*.cshtml')]
(out/'source-inventory.json').write_text(json.dumps(inventory,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'routes':len(results),'http500':sum(r.get('http',0)>=500 for r in results),'jsErrors':sum(len(r.get('jsErrors',[])) for r in results),'overflow':sum(r.get('outerOverflow',False) for r in results),'exceptions':sum('error'in r for r in results),'views':len(inventory)}))
