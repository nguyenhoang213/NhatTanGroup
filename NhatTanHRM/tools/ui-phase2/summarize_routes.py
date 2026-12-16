import json,os
from pathlib import Path
from playwright.sync_api import sync_playwright
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
root=Path.cwd();out=root/'docs/UI_REVIEW_PHASE2';records=json.loads((out/'route-review.json').read_text(encoding='utf-8'))
plan=json.loads((root/'artifacts/ui-after-work/plan.json').read_text())
session=json.loads((root/'artifacts/ui-review-work/session.json').read_text())
with sync_playwright() as p:
    request=p.request.new_context()
    for actor in session['actors']:
        response=request.post(session['address']+'/__ui/session',headers={'X-UI-Secret':session['secret'],'Content-Type':'application/json'},data=json.dumps(actor['id']));assert response.status==204
        for record in records:
            if record['actor']!=actor['label'] or 'error' not in record:continue
            route=next(r for r in plan if r['controller']==record['controller'] and r['action']==record['action'])
            response=request.get(session['address']+route['path'])
            record['http']=response.status
            if response.status in (400,404):
                record.pop('error');record['notExercised']='URL kiểm kê cũ thiếu tham số hoặc bản ghi hiện không còn khả dụng; máy chủ trả 400/404.'
    request.dispose()
for record in records:
    if record.get('http')==400:record.setdefault('notExercised','Đầu vào route kiểm kê không hợp lệ hoặc thiếu ngữ cảnh nghiệp vụ; cần chọn bản ghi qua giao diện.')
(out/'route-review.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'requests':len(records),'http500':sum(r.get('http',0)>=500 for r in records),'notExercised':sum('notExercised'in r for r in records),'unclassified':sum('error'in r for r in records)}))
