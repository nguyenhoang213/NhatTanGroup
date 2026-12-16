"""Read-only screenshots of linked application views. Uses existing guarded review host."""
import ast, json, os, sys, shutil
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT = Path.cwd()
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', shutil.which('node') or r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
OUT = ROOT / 'docs/UI_REVIEW_PHASE2' / sys.argv[1]
OUT.mkdir(parents=True, exist_ok=True)
session = json.loads((ROOT/'artifacts/ui-review-work/session.json').read_text())
terms = json.loads((ROOT/'artifacts/ui-review-work/private-redaction.json').read_text())
tree = ast.parse((ROOT/'artifacts/ui-review-work/capture.py').read_text(encoding='utf-8-sig'))
privacy = next(ast.literal_eval(n.value) for n in tree.body if isinstance(n, ast.Assign) and any(isinstance(t, ast.Name) and t.id == 'PRIVACY' for t in n.targets))
routes = ['Payroll','SalarySettings','PayrollPayments','AttendanceClosing','Attendance','AuthorizationV2/Roles','WorkSchedule','ManagedAttendance','MyWork','WorkManagement','ExecutiveDashboard','Employee','AccountManagement']
results = []
with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    context = browser.new_context()
    actor = next(a for a in session['actors'] if 'SuperAdmin' in a['roles'])
    response = context.request.post(session['address']+'/__ui/session', headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'}, data=json.dumps(actor['id']))
    assert response.status == 204
    page = context.new_page()
    # All writes are blocked in the host as well as in this browser.
    page.route('**/*', lambda route: route.abort() if route.request.method not in ('GET','HEAD') else route.continue_())
    for name, width, height in [('desktop',1920,1080),('laptop',1366,768),('tablet',820,1180),('mobile',390,844)]:
        page.set_viewport_size({'width':width,'height':height})
        for path in routes:
            errors=[]
            def onerror(error): errors.append(str(error))
            page.on('pageerror', onerror)
            response=page.goto(session['address']+'/'+path, wait_until='networkidle')
            page.evaluate(privacy, terms)
            page.add_style_tag(content='[data-ui-private]{color:transparent!important;text-shadow:none!important;background:#e2e8f0!important;border-radius:3px}img[data-ui-private]{visibility:hidden!important}')
            outer=page.evaluate('document.documentElement.scrollWidth > innerWidth + 1')
            filename=f'{name}-{path.replace("/","-")}.png'
            page.screenshot(path=str(OUT/filename),full_page=True)
            results.append({'viewport':name,'route':path,'http':response.status,'outerOverflow':outer,'jsErrors':errors,'image':filename})
            if path=='AuthorizationV2/Roles':
                link=page.locator('a[href*="/AuthorizationV2/Role/"]').first
                if link.count():
                    link.click(); page.wait_for_load_state('networkidle');page.evaluate(privacy, terms)
                    page.add_style_tag(content='[data-ui-private]{color:transparent!important;background:#e2e8f0!important}')
                    page.screenshot(path=str(OUT/f'{name}-AuthorizationEditor.png'),full_page=True)
            page.remove_listener('pageerror',onerror)
    browser.close()
(OUT/'capture-results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'captures':len(results),'httpFailures':sum(r['http']>=400 for r in results),'overflow':sum(r['outerOverflow'] for r in results),'jsErrors':sum(len(r['jsErrors']) for r in results)}))
