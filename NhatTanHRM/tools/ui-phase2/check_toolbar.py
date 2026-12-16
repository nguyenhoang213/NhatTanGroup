"""Read-only alignment checks on the actual MyWork Razor/CSS."""
import ast,json,os,sys
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path.cwd();session=json.loads((root/'artifacts/ui-review-work/session.json').read_text())
out=root/'docs/UI_REVIEW_PHASE2/toolbar-alignment';out.mkdir(exist_ok=True)
tree=ast.parse((root/'artifacts/ui-review-work/capture.py').read_text(encoding='utf-8-sig'))
privacy=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='PRIVACY' for t in n.targets))
terms=json.loads((root/'artifacts/ui-review-work/private-redaction.json').read_text());results=[]
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context()
    actor=next(a for a in session['actors'] if a['employeeId'] is not None)
    assert context.request.post(session['address']+'/__ui/session',headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['id'])).status==204
    page=context.new_page();page.route('**/*',lambda r:r.continue_() if r.request.method in ('GET','HEAD') else r.abort())
    for width in [1920,1537,1366,820,390]:
        page.set_viewport_size({'width':width,'height':900})
        page.goto(session['address']+'/MyWork',wait_until='networkidle')
        metrics=page.evaluate('''()=>Object.fromEntries(['.wm-search input','.wm-filter-more>summary','.wm-view-switch','.wm-advanced-panel>summary'].map(s=>{const e=document.querySelector(s),r=e.getBoundingClientRect();return [s,{top:r.top,height:r.height,left:r.left,width:r.width}]}))''')
        metrics['width']=width
        if sys.argv[1]=='after':
            controls=list(metrics.values())[:4]
            assert abs(controls[0]['top']-controls[1]['top'])<=1,(width,metrics)
            assert max(c['height'] for c in controls)-min(c['height'] for c in controls)<=2,(width,metrics)
            if width>=1366:assert max(c['top'] for c in controls)-min(c['top'] for c in controls)<=1,(width,metrics)
            page.locator('.wm-filter-more>summary').click()
            assert page.locator('.wm-filter-fields input[name=assignee]').is_visible()
            page.locator('.wm-filter-more>summary').click()
            page.locator('.wm-advanced-panel>summary').click()
            assert page.locator('.wm-scope-filters').is_visible()
            page.locator('.wm-advanced-panel>summary').click()
        assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),width
        page.evaluate(privacy,terms);page.add_style_tag(content='[data-ui-private]{color:transparent!important;background:#e2e8f0!important}img[data-ui-private]{visibility:hidden!important}')
        page.screenshot(path=str(out/f'{sys.argv[1]}-{width}.png'),full_page=True);results.append(metrics)
    browser.close()
(out/f'{sys.argv[1]}.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps(results))
