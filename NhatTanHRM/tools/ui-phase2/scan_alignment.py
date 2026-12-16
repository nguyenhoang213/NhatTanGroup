"""Measure real filter controls and capture redacted pages on the guarded read-only host."""
import ast,json,os,sys
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path.cwd();session=json.loads((root/'artifacts/ui-review-work/session.json').read_text())
out=root/'docs/UI_REVIEW_PHASE2/alignment-sweep'/sys.argv[1];out.mkdir(parents=True,exist_ok=True)
tree=ast.parse((root/'artifacts/ui-review-work/capture.py').read_text(encoding='utf-8-sig'))
privacy=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='PRIVACY' for t in n.targets))
terms=json.loads((root/'artifacts/ui-review-work/private-redaction.json').read_text())
routes=['MyWork','WorkManagement','Payroll','SalarySettings','PayrollPayments','PayrollReports','PayrollOverview','PayrollTemplates','PayrollComponents','AttendanceClosing','Attendance','ManagedAttendance','WorkSchedule','ExecutiveDashboard','Employee','Employee/Create','EmployeeContract','EmployeeContract/Create','AccountManagement','Branch','Department','Position','ContractType','WorkShift','WorkShift/Edit','AuthorizationV2/Roles']
measure='''() => {
 const visible=e=>{for(let d=e.parentElement;d;d=d.parentElement)if(d.tagName==='DETAILS'&&!d.open&&!d.querySelector(':scope>summary')?.contains(e))return false;const r=e.getBoundingClientRect();return r.width>0&&r.height>0&&getComputedStyle(e).visibility!=='hidden'};
 const roots=[...document.querySelectorAll('main form:not(.payment-record):not(.payment-receipt),main .ac-toolbar,main .ed-filters,main .wm-filter-toolbar')].filter(visible);
 const results=[];
 for(const root of roots){
  if(root.closest('.modal,.table-responsive')||root.querySelector('input[type=password]')||root.querySelectorAll('textarea').length>1)continue;
  const controls=[...root.querySelectorAll('input:not([type=hidden]):not([type=checkbox]):not([type=radio]):not([type=file]):not([type=color]),select,button:not(.btn-close),a.btn,summary,.schedule-view-switch,.wm-view-switch')].filter(visible).map(e=>{const r=e.getBoundingClientRect();return {key:e.id||e.name||e.className||e.tagName,tag:e.tagName,x:r.x,y:r.y,w:r.width,h:r.height};});
  const pairs=[];
  for(let i=0;i<controls.length;i++)for(let j=i+1;j<controls.length;j++){
   const a=controls[i],b=controls[j];
   const overlap=Math.min(a.y+a.h,b.y+b.h)-Math.max(a.y,b.y);
   if(overlap<Math.min(a.h,b.h)*.7||a.w<28||b.w<28)continue;
   if(a.x+a.w>b.x+1&&b.x+b.w>a.x+1)continue;
   if(Math.abs(a.h-b.h)>3||Math.abs((a.y+a.h)-(b.y+b.h))>4)pairs.push([a,b]);
  }
  if(pairs.length)results.push({root:root.id||root.className,pairs});
 }
 return {overflow:document.documentElement.scrollWidth>innerWidth+1,groups:results};
}'''
records=[]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True);ctx=browser.new_context();page=ctx.new_page();page.set_default_timeout(10000)
    current=None
    page.route('**/*',lambda r:r.continue_() if r.request.method in ('GET','HEAD') else r.abort())
    for width in [1537,1366,820,390]:
        page.set_viewport_size({'width':width,'height':900})
        for path in routes:
            actor=next(a for a in session['actors'] if (a['employeeId']is not None if path=='MyWork' else 'SuperAdmin'in a['roles']))
            if current!=actor['label']:
                assert ctx.request.post(session['address']+'/__ui/session',headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['id'])).status==204
                current=actor['label']
            errors=[]
            def onerror(e):errors.append(str(e))
            page.on('pageerror',onerror)
            try:
                response=page.goto(session['address']+'/'+path,wait_until='networkidle',timeout=20000)
                data=page.evaluate(measure);data.update({'width':width,'route':path,'http':response.status,'jsErrors':errors})
                # Snapshot all pages with measurements; no data-entry or business POST.
                if not os.environ.get('ALIGNMENT_MEASURE_ONLY'):
                    page.evaluate(privacy,terms);page.add_style_tag(content='[data-ui-private]{color:transparent!important;background:#e2e8f0!important}img[data-ui-private]{visibility:hidden!important}')
                    file=f'{width}-{path.replace("/","-")}.png';page.screenshot(path=str(out/file),full_page=True);data['image']=file
                records.append(data)
            except Exception as e:records.append({'width':width,'route':path,'error':str(e).split('Call log:')[0]})
            page.remove_listener('pageerror',onerror)
        (out/'results.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
        print(f'Captured {width}px',flush=True)
    browser.close()
(out/'results.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'pages':len(records),'flagged':sum(bool(r.get('groups'))for r in records),'overflow':sum(r.get('overflow',False)for r in records)}))
