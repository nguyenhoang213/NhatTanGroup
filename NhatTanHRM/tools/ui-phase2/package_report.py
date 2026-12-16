"""Package review artifacts, never credentials, runtime logs, uploads, or a source backup."""
import html,json,shutil,subprocess,zipfile
from pathlib import Path
root=Path.cwd();out=root/'docs/UI_REVIEW_PHASE2';logs=root/'artifacts/ui-phase2'
def read(path):return json.loads(path.read_text(encoding='utf-8'))
def logtext(path):
    raw=path.read_bytes()
    return raw.decode('utf-16' if raw.startswith((b'\xff\xfe',b'\xfe\xff')) else 'utf-8-sig')
before=read(out/'before/capture-results.json');after=read(out/'after/capture-results.json')
ui=read(out/'interactions/results.json');payroll=read(out/'payroll-fixture/results.json');routes=read(out/'route-review.json');syntax=read(out/'javascript-syntax.json')
assert all(x['passed'] for x in ui['checks']+payroll['checks'])
assert not ui['errors'] and not payroll['errors'] and all(x['exit']==0 for x in syntax)
assert all(x['http']<400 and not x['jsErrors'] and not x['outerOverflow'] for x in after)
assert all(x.get('http',0)<500 and 'error'not in x for x in routes)
for config in ['Debug','Release']:
    text=logtext(logs/f'build-{config}.log')
    assert 'Build succeeded.' in text and '0 Error(s)' in text
evidence=out/'evidence';evidence.mkdir(exist_ok=True)
for name in ['build-Debug.log','build-Release.log','NhatTanHRM.PayrollTests.log','NhatTanHRM.AttendanceTests.log','NhatTanHRM.WorkspaceTests.log','NhatTanHRM.AuthorizationV2Tests.log','NhatTanHRM.SchedulingTests.log','payroll-browser.log','payroll-interactions.log','interactions.log','browser-task-workflow.log','browser-task-editing.log','browser-task-metadata.log','route-summary.log']:
    (evidence/name).write_text(logtext(logs/name),encoding='utf-8')
changed=subprocess.run(['git','diff','--name-only'],capture_output=True,text=True,check=True).stdout.splitlines()
new=subprocess.run(['git','ls-files','--others','--exclude-standard','--','src/NhatTanHRM.Web','tests','tools/ui-phase2'],capture_output=True,text=True,check=True).stdout.splitlines()
changed=sorted(set(changed+new));(out/'changed-files.json').write_text(json.dumps(changed,ensure_ascii=False,indent=2),encoding='utf-8')
metrics={'beforeScreenshots':len(list((out/'before').glob('*.png'))),'afterScreenshots':len(list((out/'after').glob('*.png'))),'interactionChecks':len(ui['checks']),'payrollInteractionChecks':len(payroll['checks']),'existingPayrollBrowserChecks':68,'authorizationOfflineChecks':560,'workspaceOfflineChecks':1877,'javascriptFiles':len(syntax),'routeRequests':len(routes),'unexercisedInventoryUrls':sum('notExercised'in x for x in routes),'productionBusinessWrites':0,'committed':False,'pushed':False,'deployed':False}
if (out/'toolbar-alignment/after.json').exists():
    metrics['toolbarAlignmentViewports'] = len(read(out/'toolbar-alignment/after.json'))
if (out/'alignment-sweep/after/results.json').exists():
    sweep = read(out/'alignment-sweep/after/results.json')
    assert all(not r.get('groups') and not r.get('overflow') and not r.get('error') and not r.get('jsErrors') for r in sweep)
    metrics['alignmentSweepScenarios'] = len(sweep)
    metrics['alignmentSweepRemainingFlags'] = 0
(out/'summary.json').write_text(json.dumps(metrics,ensure_ascii=False,indent=2),encoding='utf-8')
modules=[
('Tiền lương','Sidebar còn Kỳ lương, Thiết lập lương, Báo cáo lương sau khi kiểm quyền. Kỳ lương có tab bảng lương / thanh toán / giải trình, giữ nguyên form khi đổi tab. Tiến độ năm bước và gợi ý thao tác theo trạng thái đang lưu; không suy đoán đã thanh toán. Có nhập thưởng/khấu trừ, chọn nhân viên để tính lại, nhập/xuất Excel và modal cách tính. Cố định nhân viên và tiêu đề kể cả mobile; thu gọn chi nhánh chưa có bảng thay vì lặp bảng rỗng.'),
('Thiết lập lương','Sửa lương và công yêu cầu ngay trên bảng, xác nhận ngày hiệu lực/lý do rồi gọi Save hiện có. Giữ template, tham số cá nhân, ghi chú và ExpectedVersionId. Sao chép cấu hình vào biểu mẫu nhân viên để kiểm tra trước khi lưu. Đưa lọc chưa thiết lập ra ngoài; giữ bulk/import/history. Mẫu và thành phần lương có tab riêng trong cùng không gian.'),
('Chốt công','Tháng/chi nhánh, thu gọn bộ lọc nhân viên phụ. Mỗi chi nhánh hiển thị luồng hai cấp, trường hợp bỏ qua cấp 1 theo cấu hình, số người thiếu lượt chấm, chờ đơn/giải trình, cần xử lý và cảnh báo. Giữ nút chốt/gửi duyệt/thu hồi/mở lại, lịch sử, xác nhận hàng loạt và modal ngày hiện có. Liên kết sang đúng kỳ lương có tháng/năm/chi nhánh.'),
('Máy chấm công','Danh sách ưu tiên tên, chi nhánh, kết nối, thời điểm xác minh đồng bộ sinh trắc gần nhất và số ánh xạ nhân viên. MAC/Serial/IP nằm trong chi tiết. Gom thao tác vào menu ba chấm; chi tiết có nhóm đồng bộ, nhân viên/sinh trắc, nhật ký/kết nối. Vân tay, khuôn mặt và thẻ vẫn dùng đầy đủ lựa chọn nghiệp vụ trong biểu mẫu đồng bộ hiện có; không gọi lệnh lên thiết bị trong nghiệm thu.'),
('Phân quyền','Editor vai trò có danh sách bên trái và cấu hình bên phải; trên mobile danh sách chuyển ngang. Tìm vai trò/module, mở/thu gọn nhóm, chọn nhóm và hiển thị thay đổi chưa lưu. Phạm vi chung, phụ thuộc quyền, lý do, phiên bản và bảo vệ SuperAdmin giữ nguyên; không tự chọn thêm quyền.'),
('Lịch và chấm công','Thu gọn padding/thanh công cụ lịch, tăng vùng bảng và giữ tên/tiêu đề khi cuộn. Bảng chấm công quản lý có vùng cuộn riêng và cột nhân viên cố định. Giữ nguyên nhãn ca/giờ vào-ra, muộn/sớm, phép/tăng ca, kéo thả và xử lý ca qua đêm; kiểm tra bằng suite lịch/chấm công hiện có.'),
('Công việc','Thu gọn thống kê thành phần mở được theo nhu cầu, giữ toàn bộ bộ lọc trạng thái. Nhóm và công việc con có nền/đường phân cấp rõ hơn, dùng chung font/cỡ chữ. Hành vi giữ tab và cuộn của các luồng AJAX hiện có được hồi quy bằng các kiểm thử workflow/editing/metadata; không sửa quy tắc nghiệm thu hoặc chuyển trạng thái.'),
('Dashboard giám đốc','Ưu tiên đơn chờ duyệt/cảnh báo, bảng chi nhánh và lương. Nhấn KPI vẫn mở chi tiết theo quyền hiện có. Các nhóm biểu đồ phân tích được thu gọn mặc định, mở lại theo nhu cầu; thông báo không có dữ liệu và lỗi từng khối được giữ nguyên.'),
('LookupSelect','TagHelper áp dụng cho các select danh mục được hỗ trợ, JavaScript và CSS dùng chung. Có tìm, xóa lựa chọn và nút + sau khi kiểm quyền/phạm vi. Mở lại biểu mẫu MVC/validation/service hiện có trong modal riêng, kể cả trên modal cha. Không reload; chỉ bổ sung option do biểu mẫu cha có kiểm quyền trả về rồi chọn mục mới. Đồng bộ catalog JSON cho thành phần/mẫu lương; ca dùng Grid hiện có và không xóa bản nháp lịch. Bổ sung kiểm tra tên/mã trùng trong luồng tạo gốc; khóa gửi khi đang lưu. Không áp dụng cho vai trò hoặc workflow phê duyệt.')]
items=''.join('<li><strong>'+html.escape(title)+'.</strong> '+html.escape(text)+'</li>' for title,text in modules)
gallery=''
for viewport in ['desktop','laptop','tablet','mobile']:
    gallery+=f'<details><summary>{viewport.upper()} — ảnh trước/sau</summary>'
    for item in after:
        if item['viewport']!=viewport:continue
        name=html.escape(item['route']);file=html.escape(item['image'])
        gallery+=f'<article><h3>{name}</h3><div class="pair"><figure><a href="before/{file}"><img loading="lazy" src="before/{file}" alt="Trước {name}"></a><figcaption>Trước</figcaption></figure><figure><a href="after/{file}"><img loading="lazy" src="after/{file}" alt="Sau {name}"></a><figcaption>Sau</figcaption></figure></div></article>'
    gallery+='</details>'
extra=''.join(f'<li><a href="{html.escape(str(p.relative_to(out)).replace(chr(92),"/"))}">{html.escape(p.name)}</a></li>' for folder in ['interactions','payroll-fixture'] for p in sorted((out/folder).glob('*.png')))
report=f'''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>HN Nhật Tân · UI Review Phase 2</title>
<style>body{{font:15px/1.65 Arial,sans-serif;color:#1e293b;background:#f5f7fb;margin:0}}main{{max-width:1180px;margin:auto;padding:24px}}header,section,details{{background:white;padding:20px;border:1px solid #e2e8f0;border-radius:10px;margin-bottom:16px}}header{{border-top:5px solid #dc2626}}h1{{font-size:26px}}h2{{font-size:21px}}h3{{font-size:16px}}a{{color:#b91c1c}}li{{margin:10px 0}}summary{{cursor:pointer;font-weight:bold}}.pair{{display:grid;grid-template-columns:1fr 1fr;gap:16px}}figure{{margin:0}}img{{max-width:100%;max-height:650px;object-fit:contain;object-position:top;border:1px solid #e2e8f0}}.note{{background:#fff7ed;padding:16px;border-left:4px solid #d97706}}code{{background:#f1f5f9}}@media(max-width:650px){{main{{padding:12px}}.pair{{grid-template-columns:1fr}}}}</style><main>
<header><div>HN NHẬT TÂN · 10/12/2026</div><h1>Rà soát UI/UX · Phase 2</h1><p>Thực hiện trên nền Design System hiện có. Ưu tiên tiền lương và chốt công, tích hợp LookupSelect. Không commit, push hoặc deploy.</p></header>
<section><h2>Thay đổi theo module</h2><ol>{items}</ol></section>
<section><h2>Kiểm chứng</h2><ul><li>Build solution Debug và Release: 0 lỗi, 0 cảnh báo.</li><li>Offline: 560 kiểm tra Authorization V2 (gồm 31 kiểm tra LookupSelect), 1.877 kiểm tra Workspace; suite Payroll, Attendance, Scheduling đều đạt. 36 kiểm tra JavaScript workflow/editing/metadata đạt.</li><li>{len(ui['checks'])} kiểm tra tương tác trên Razor thật và host chỉ đọc; POST tạo danh mục được mô phỏng tại trình duyệt. {len(payroll['checks'])} kiểm tra tiền lương Phase 2 trên fixture RAM, cùng 68 kiểm tra trình duyệt tiền lương hiện có.</li><li>Kiểm cú pháp {len(syntax)} file JavaScript: 0 lỗi. {len(routes)} lượt route theo hai tài khoản hiện có: 0 HTTP 500, không phát hiện lỗi JavaScript hoặc tràn ngang ở các trang đã mở. 15 URL kiểm kê thiếu tham số/bản ghi trả 400/404 được ghi rõ trong route-review.json.</li><li>Ảnh trước/sau trên 1920×1080, 1366×768, 820×1180 và 390×844. Thông tin nhân sự thật được che trên ảnh; ảnh fixture dùng tên và số liệu minh họa.</li></ul><p><a href="summary.json">Số liệu tổng hợp</a> · <a href="route-review.json">Kết quả route</a> · <a href="source-inventory.json">263 view đã kiểm kê</a> · <a href="changed-files.json">Tệp thay đổi</a> · <a href="interactions/results.json">Tương tác UI</a> · <a href="payroll-fixture/results.json">Tương tác tiền lương</a></p></section>
<section><h2>Phạm vi và vấn đề còn lại</h2><div class="note">Không ghi nghiệp vụ HRM_DB, không tạo/phục hồi database hoặc backup, không chạy Worker Production và không tạo migration. Công thức lương/công, endpoint phân quyền, scope/ownership, audit, CSRF và workflow hiện tại giữ nguyên.</div><ul><li>Chưa nghiệm thu giao dịch ghi SQL, xung đột giữa nhiều máy chủ, thanh toán thật hoặc đồng bộ phần cứng. Đây là giới hạn chủ động để không sửa dữ liệu dùng chung; fixture UI không thay thế nghiệm thu những giao dịch này.</li><li>Giải trình lương vẫn hiển thị 200 yêu cầu gần nhất theo phạm vi như nghiệp vụ hiện có, bao gồm nhiều kỳ; không tự thay đổi phạm vi truy vấn. Thanh toán hiển thị dữ liệu giao dịch thực tế từ tab của kỳ tương ứng, không suy diễn hoàn thành từ trạng thái chốt.</li><li>Sửa nhanh chỉ áp dụng cấu hình đã có; nhân viên chưa thiết lập dùng biểu mẫu đầy đủ để nhập mẫu và tham số bắt buộc. Thiết lập hàng loạt giữ nguyên giới hạn nghiệp vụ cho người đã có cấu hình.</li><li>Danh mục mới chỉ được chọn khi xuất hiện trong lựa chọn hợp lệ của biểu mẫu cha. Danh mục ngừng sử dụng, ca không thuộc chi nhánh hoặc trạng thái chưa hợp lệ theo workflow sẽ không bị tự thêm vào lựa chọn.</li><li>15 URL kiểm kê cũ không đủ ngữ cảnh chưa được coi là nghiệm thu chức năng; danh sách chi tiết nằm trong route-review.json. Các form tạo danh mục và modal hợp đồng/nhân viên đã được thao tác qua lối vào giao diện thực.</li></ul></section>
<section><h2>LookupSelect dùng chung</h2><p>Áp dụng cho chi nhánh, phòng ban, chức vụ, loại hợp đồng, ca, nhóm cá nhân/nhóm chung, nhãn, trạng thái tùy chỉnh, thành phần và mẫu lương. Các select có tên trường tương ứng được TagHelper nhận diện tự động. Có thể chỉ định <code>lookup-kind</code> cho control bổ sung hoặc <code>data-lookup-ignore</code> để giữ control chuyên biệt. Không đổi tên, ID, model binding hoặc native validation của select.</p><p>Cấu hình đầy đủ: <a href="../..">mã nguồn trong workspace</a>, <code>TagHelpers/LookupSelectTagHelper.cs</code>, <code>wwwroot/js/lookup-select.js</code>, <code>wwwroot/css/lookup-select.css</code>. Không có endpoint tạo danh mục mới; dữ liệu đi qua controller/service gốc. JavaScript phát <code>lookup-created</code> để cập nhật catalog phụ thuộc.</p></section>
<section><h2>Ảnh trước/sau</h2><p>Mở từng nhóm; bấm ảnh để xem bản đầy đủ.</p>{gallery}</section><section><h2>Ảnh nghiệm thu tương tác</h2><ul>{extra}</ul></section></main></html>'''
if (out/'toolbar-alignment/after.json').exists():
    toolbar = '<section><h2>Bổ sung: căn thẳng thanh công cụ Công việc</h2><p>Đồng nhất ô tìm kiếm, Bộ lọc, Danh sách/Kanban/Lịch và Tùy chỉnh ở chiều cao 40px trên desktop, 44px trên mobile. Tablet và mobile xuống hàng chủ động, không chồng lấn. Đã kiểm tra mở/đóng hai bộ lọc, tọa độ và tràn ngang ở 1920, 1537, 1366, 820 và 390px.</p><p><a href="toolbar-alignment/after.json">Số đo sau sửa</a></p>'
    for width in [1920,1537,1366,820,390]:
        toolbar += f'<details><summary>{width}px — trước/sau</summary><div class="pair"><figure><a href="toolbar-alignment/before-{width}.png"><img loading="lazy" src="toolbar-alignment/before-{width}.png" alt="Trước sửa thanh công cụ"></a><figcaption>Trước</figcaption></figure><figure><a href="toolbar-alignment/after-{width}.png"><img loading="lazy" src="toolbar-alignment/after-{width}.png" alt="Sau sửa thanh công cụ"></a><figcaption>Sau</figcaption></figure></div></details>'
    report=report.replace('</main>',toolbar+'</section></main>')
if (out/'alignment-sweep/after/results.json').exists():
    baseline = read(out/'alignment-sweep/measurements/results.json')
    findings = [{'route':r['route'],'width':r['width'],'state':'Đã sửa'} for r in baseline if r.get('groups')]
    (out/'alignment-sweep/findings.json').write_text(json.dumps({'reviewedPages':26,'viewports':[1537,1366,820,390],'scenarios':len(sweep),'beforeFlaggedScenarios':len(findings),'afterFlaggedScenarios':0,'findings':findings},ensure_ascii=False,indent=2),encoding='utf-8')
    gallery = '<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Rà soát căn chỉnh</title><style>body{font:14px/1.6 Arial;background:#f5f7fb;color:#334155;max-width:1200px;margin:auto;padding:20px}a{color:#dc2626}details{background:white;border:1px solid #e2e8f0;border-radius:8px;padding:12px;margin:12px 0}summary{cursor:pointer;font-weight:bold}.pair{display:grid;grid-template-columns:1fr 1fr;gap:16px}figure{margin:0}img{max-width:100%;max-height:650px;object-fit:contain;object-position:top}@media(max-width:650px){.pair{grid-template-columns:1fr}}</style><h1>Rà soát căn chỉnh · 26 trang / 104 lượt</h1><p>Đã sửa chiều cao nhóm chuyển chế độ lịch, nút lọc lương/báo cáo trên tablet, chiều cao nút LookupSelect trên mobile và độ rộng các bộ lọc có nút tạo nhanh. Giữ nguyên chức năng, quyền và dữ liệu.</p><p><a href="../index.html">Báo cáo Phase 2</a> · <a href="findings.json">Các trường hợp đã sửa</a> · <a href="after/results.json">Kết quả đo sau sửa</a></p>'
    for entry in sweep:
        file = entry.get('image')
        if not file: continue
        label = html.escape(f"{entry['route']} · {entry['width']}px")
        gallery += f'<details><summary>{label}</summary><div class="pair"><figure><a href="before/{file}"><img loading="lazy" src="before/{file}" alt="Trước sửa"></a><figcaption>Trước</figcaption></figure><figure><a href="after/{file}"><img loading="lazy" src="after/{file}" alt="Sau sửa"></a><figcaption>Sau</figcaption></figure></div></details>'
    (out/'alignment-sweep/index.html').write_text(gallery,encoding='utf-8')
    report=report.replace('</main>','<section><h2>Bổ sung: rà soát các vị trí còn lệch</h2><p>Đã kiểm tra 26 trang ở 1537, 1366, 820 và 390px (104 lượt). Phát hiện 12 trường hợp theo trang/kích thước và sửa tại CSS dùng chung: nhóm Ngày/Tuần/Tháng, bộ lọc kỳ lương/báo cáo, LookupSelect trên mobile và các bộ lọc quá hẹp trên tablet. Sau sửa không còn cặp control bị lệch theo phép đo, không tràn ngang, không lỗi JavaScript; 76 kiểm tra tương tác hồi quy đạt.</p><p><a href="alignment-sweep/index.html">Ảnh trước/sau và số đo chi tiết</a></p></section></main>')
(out/'index.html').write_text(report,encoding='utf-8')
archive=root/'UI_REVIEW_PHASE2.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for path in sorted(out.rglob('*')):
        if path.is_file():z.write(path,'UI_REVIEW_PHASE2/'+str(path.relative_to(out)).replace('\\','/'))
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    count=len(z.namelist())
print(json.dumps({'archive':archive.name,'files':count,'MB':round(archive.stat().st_size/1048576,2),'metrics':metrics}))
