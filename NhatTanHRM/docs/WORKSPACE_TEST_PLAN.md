# Kế hoạch kiểm thử workspace

## Kiểm chứng hiện hành sau tái cấu trúc

Build toàn solution/Release0 lỗi0 cảnh báo. Workspace1779 + Authorization130 + Scheduling83 + Attendance51 + Notification34 + Startup7 =2084 PASS offline; Workspace interceptor0 SQL connections. Browser8 fixtures96 PASS. Giữ tests permission/deny/scopes/private/revoke/workflow/CSRF/dedup/Excel; bỏ assertions về release và phase gates. Thêm checks ordinary EF startup/503 và guard Identity, model/snapshot không có thay đổi schema do refactor.13 file HTTP/business acceptance được chuyển sang ApprovalWorkflowTests và build, không chạy SQL/HTTP fixture. Không tự tạo DB hoặc dùng HRM_DB làm fixture. Script hiện hành tools/architecture-simplification/Invoke-OfflineChecks.ps1 và check_browser.py. SQL execution/concurrency/HTTP/Razor/live push/backup restore/deploy vẫn NOT RUN; các kết quả phía dưới là lịch sử. Xem [báo cáo refactor](ARCHITECTURE_SIMPLIFICATION.md).


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Kết quả hiện hành Giai đoạn 8

Toàn solution NhatTanHRM.slnx và regression projects build **0 lỗi/0 cảnh báo**. Workspace **1781**, Authorization130, Scheduling83, Attendance51, Notification34 → **2079 PASS offline**; Workspace interceptor0 SQL connections. ApprovalWorkflow chỉ build; Authorization SQL/Phase9 chỉ build trong solution, không chạy DB suites. Browser8 fixtures **96 PASS**: workflow11/edit14/create7/customization8/metadata11/repeating18/collaboration17/reports10. Node syntax và git diff --check qua.

WorkspaceReportChecks dùng SQL generation và actual query projection (chỉ thay DateDiff intrinsic bằng managed equivalent cho LINQ-to-objects): report ACL/private/hidden child/revoke, relationship dedup/IDs trùng tên, records-vs-leaves, time/deadline UTC+VN/snapshot/missing/reopen/negative, date nửa mở, department+branch scope, SQL aggregates/5 grouping dimensions/paging/16 metric predicates/review SQL; export capabilities/V2 deny dependency/readiness; reopen workbook chống công thức/hyperlink; migration chỉ metadata/default=false/signed guard/model snapshot. Không bỏ test cũ; test capability Export cũ được đổi từ unsupported sang behavior GĐ8.

browser-reports.py dùng JS thật và HTML fixture, chặn mọi network: invalid/same-day dates, focus/error, disable export stale filter, GET preservation, drilldown và scope filters. Không dùng fixture để khẳng định server authorization hoặc Razor runtime đã nghiệm thu.

Logs/queries/migration/workbook sample ở artifacts/workspace-phase8; scripts tools/workspace-phase8/Invoke-OfflineChecks.ps1 và check_browser.py. **NOT RUN:** SQL execution/actual plan/performance/concurrency/query consistency/rowversion/FK/apply/rollback, HTTP auth/CSRF/IDOR/XSS thật, Razor/responsive/a11y tích hợp, live inbox/push, worker/crash/two-host/file+SQL rollback. Nhiều SELECT không là snapshot transaction, mốc AsOf chỉ cố định cửa sổ hạn. Các kết quả GĐ7 trở xuống là lịch sử.

## Kết quả hiện hành Giai đoạn 7

Build app/Razor và6 test projects0 lỗi/0 cảnh báo. Workspace1688, Authorization130, Scheduling83, Attendance51, Notification34: **1986 PASS offline**; Workspace0 SQL connections. ApprovalWorkflow chỉ build. Browser fixtures workflow11/edit14/create7/customization8/metadata11/repeating18/collaboration17: **86 PASS**; HTML/fetch mock, JS thật, network chặn. Node syntax và git diff --check qua. Chạy lại bằng tools/workspace-phase7/Invoke-OfflineChecks.ps1 và check_browser.py; logs ở artifacts/workspace-phase7. Đã sửa test IsClustered dùng design-time metadata; không bỏ test.

Collaboration fixture kiểm CSRF/token, multipart/file, confirm archive/restore, freeze/submit lặp,409/session/network, lỗi text an toàn, giữ draft và reload. Suite C# kiểm ACL/revocation/restore, path/MIME, preference SQL translation, stale reminder, transaction gate, worker disabled không scope, schema/FK/permissions/signed guard/262 declarations.

**NOT RUN:** SQL concurrency/rowversion/FK/query thực thi và hiệu năng, HTTP authorization/CSRF/IDOR thật, Razor/responsive/a11y tích hợp, live push/inbox, rollback file+SQL, worker thật. Cap100 chưa có paging. Không coi fixture/build/SQL generation là nghiệm thu vận hành. Các kết quả GĐ6 bên dưới là lịch sử.


## Kết quả hiện hành Giai đoạn 6

App/Razor và sáu test projects build0 lỗi/0 cảnh báo. Workspace **1.605 PASS**, interceptor0 SQL connection; Authorization130/Scheduling83/Attendance51/Notification34 → **1.903 PASS offline**. ApprovalWorkflow chỉ build. Browser mock Workflow11/Edit14/Create7/Customization8/Metadata11/Repeating18 → **69 PASS**, HTML tổng hợp/JS thật/fetch mock/network blocked. Không cộng baseline721 lần nữa.

- `WorkTaskRepeatingChecks.cs`: daily/custom/week masks127×interval1/2/3, sequence/latest, month29/30/31/clamp/anchor, leap/century, DST gap/overlap, timezone/invalid rules/end/backlog/grace/cursor; snapshot immutability/privacy ceiling/revoke/child guard/reset/checklist/review/new defaults, typed fields/cross-source/no discard, graph, source request fingerprint, nontransactional persist refusal; disabled runner không resolve SQL scope; migration/SQL/unique/FK/audit/schema/registry255/POST+CSRF.
- `browser-task-repeating.py`: source-group/lookup filters, stale race, safe labels, preview không tạo lịch và giữ version/hash/weekdays/timezone; confirmation; FormData chụp trước freeze, pending chống double-submit,409/expired session giữ draft/key/disabled controls, required fields, chặn external redirect và điều hướng thành công không cảnh báo dirty sai.
- Logs/scripts/SQL ở `artifacts/workspace-phase6/` và `tools/workspace-phase6/`; Node syntax và git diff --check qua. Browser cũ được chạy hồi quy đủ51 ca, không suy ra Razor runtime từ mock.

**NOT RUN:** SQL migration apply/rollback/execution/FK/transaction/rowversion/lease/crash/two-host races/performance; HTTP server auth/CSRF/IDOR/XSS; Razor runtime/visual/mobile/a11y/timezone thực; inbox/push thật và restart recovery. Unique key + policy tests không chứng minh crash/two-host exactly-once trên SQL. Không startup host, tạo/copy DB test hoặc ghi HRM_DB. Sáu readiness flags false, writer false. Các phần GĐ5 trở xuống là lịch sử.

---

## Kết quả hiện hành Giai đoạn 5

App/Razor và sáu test projects build0 lỗi/0 cảnh báo. Workspace **721 PASS**, interceptor0 SQL connection; Authorization130/Scheduling83/Attendance51/Notification34 → **1.019 PASS offline**. ApprovalWorkflow chỉ build, không chạy SQL suite. Browser fixtures Workflow11/Edit14/Create7/Customization8/Metadata11 → **51 PASS HTML/fetch mock**, JS thật, network blocked. Không cộng baseline575 vào721 lần nữa.

- `WorkTaskMetadataChecks.cs`: 11 kiểu/culture/precision/blank-vs-false/UTC/date boundary; option đã lưu trữ, URL scheme, mapping bất biến; graph tự/cycle nhiều bước/10.000 node/cạnh cha-con; không bypass acceptance/review/reopen; calendar span/undated; typed filters dịch SQL; migration8 bảng/2 cột/additive/Restrict; registry245/discovery/POST+CSRF; readiness GĐ4 không bật GĐ5.
- `browser-task-metadata.py`: normalize multiple/date trước snapshot FormData; task version/CSRF/false value; conflict giữ draft/khôi phục controls; custom status gửi canonical+ID; lookup tên/mã an toàn; Kanban gửi custom ID, chống drop trùng và rebind; đổi loại filter xóa giá trị cũ.
- Logs/builds/SQL ở `artifacts/workspace-phase5/`; lệnh tái chạy offline trong `tools/workspace-phase5/Invoke-OfflineChecks.ps1` và `check_browser.py`. Node syntax ba JS, git diff --check đã qua.

**NOT RUN:** SQL apply/rollback/query execution/constraints/transactions/concurrency/races/performance; HTTP server auth/CSRF/IDOR/XSS thật; Razor runtime, responsive/a11y/timezone tích hợp; live notifications/push/file rollback. Không startup host, tạo DB test, ghi HRM_DB hoặc deploy. Không dùng PASS từ pure/mock để đánh dấu các mục này. Báo cáo GĐ4 trở xuống là lịch sử.

---

## Kết quả Giai đoạn 4 — nguồn đã kiểm, SQL/UI thật chưa chạy

| Bộ kiểm tra thực hiện | Kết quả |
| --- | --- |
| Workspace | **575 PASS**, 0 SQL connection: snapshot/legacy compatibility, acceptance/decline/replay, cross-product7×7×4 transition actors, no-self/quality/rework, completion prerequisites, direct-reopen bypass, requester/approver/self exception/private ACL, stale facts/replay, transfer preservation/acceptance reset, reopen facts, reviewer/structure guards, permission explicit grant/deny/default=false, CSRF/registry/model/snapshot/migration SQL/release guard |
| Authorization V2 | **130 PASS**, memory/model/offline SQL |
| Scheduling | **83 PASS**, logic/regression |
| Attendance | **51 PASS**, logic/metadata/offline SQL |
| WorkRequestNotification | **34 PASS**, quyết định/thông báo thuần |
| Browser workflow fixture | **11 PASS**, real JS + synthetic HTML + mock fetch/no network: task token/version, panel refresh, extension payload, pending display, dual decision tokens/conflict draft, transfer/reviewer lookups, mandatory quality field |
| Browser regression fixtures | Edit14/Create7/Customization8 = **29 PASS** |
| Build | App/Razor, Workspace và các project trên; ApprovalWorkflow **build only**. Final0 lỗi/0 cảnh báo; node syntax/diff check |
| SQL SELECT | Counts/migrations cũ giữ nguyên; preflight invalid review cases=0; operational schema/permission rows chưa áp |

Tổng **873 kiểm tra thuần/offline**, **40 kiểm tra browser component mock**. Không đánh đồng synthetic fixture với Razor/HTTP/server authorization thật. Baseline240 trước GĐ4 là một phần suite hiện tại, không cộng lại số baseline vào tổng.

Logs `artifacts/workspace-phase4-*.txt`. C# run DLL trong `artifacts/workspace-phase4/build/bin/NhatTanHRM.WorkspaceTests/debug/`; fixtures `browser-task-workflow.py`, `browser-task-editing.py`, `browser-task-create.py`, `browser-customization.py` tại tests/NhatTanHRM.Tests/Workspace (Python Playwright + Edge headless). Migration SQL sinh offline, không open SQL trong suite.

### NOT RUN / cần phê duyệt riêng

- SQL apply/rollback/rehearsal bốn migrations; thực thi constraints/defaults/indexes/query performance; chưa có database test được phép. Không dùng HRM_DB để thử business writes.
- Server HTTP + account/role/grant/deny thật: task/file/request IDs, CSRF/XSS/IDOR, Private owner/manager denial, active account/member revoke; request/target lookup không rò scope.
- Hai phiên/host đua accept/review/decision/withdraw; quyết định cũ, double-submit, root+request rowversion, status tiến triển trong lúc request chờ; serialized rollback toàn bộ, không tạo duplicate pending/review.
- Snapshot defaults thay đổi giữa create/edit/source move; legacy missing/self reviewer/open review bất nhất và rating invalid; không backfill tự động.
- Pending acceptance qua status/progress/Kanban/result; required checklist/con/result ở submit và review; không thêm child/checklist sau chốt; archive/bulk/group/space không bypass pending requests.
- Transfer inactive assignee/target/module/scope; giữ files/comments/checklist/progress/ID; reset acceptance; private aggregate audience; organizer proposal vẫn cần approver khác ở shared.
- Reviewer reassignment khi pending, inactive/departed old reviewer, retire active legacy Reviewer relationships có audit, không mất submission/history; CAS và old reviewer stale decision bị chặn; member removal sau xử lý trách nhiệm.
- Reopen completed/cancelled, reason/AllowReopen, completion DueAt/time history, giữ progress không tự Complete, vòng review mới không overwrite quality cũ.
- Notification inbox/push/queue/dedup transaction và revoke tại thời điểm giao/nhận; SQL/file upload rollback; timezone/responsive/a11y trên Razor thật.
- ApprovalWorkflow SQL suite/Authorization SQL/Phase9/Backfill suites **không chạy** vì tạo/ghi database; build không chứng minh không có regression SQL.

Không bỏ check an toàn để đạt PASS. Chỉ nghiệm thu vận hành sau phê duyệt môi trường/schema/HTTP/UI phù hợp; GĐ5 chưa bắt đầu.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Bắt đầu Giai đoạn 4 — chờ quyết định nghiệp vụ

Baseline trước GĐ4: build app/WorkspaceTests 0 lỗi/0 cảnh báo; **240 kiểm tra workspace hiện có PASS**, 0 SQL connection trong suite. Logs: `artifacts/workspace-phase4-baseline-build.txt`, `artifacts/workspace-phase4-baseline-tests.txt`. Không phải kiểm thử nghiệp vụ GĐ4. Ca tiếp nhận/review/extension/transfer/reopen mới chưa triển khai/chưa chạy. D04/D05 cần được chọn trước khi biến đề xuất thành assertions. SQL/HTTP/UI thật vẫn NOT RUN; không tạo DB/fixture HRM_DB. Cross-product/đường đi vòng cần kiểm được liệt kê tại [WORKSPACE_PHASE4_DESIGN.md](WORKSPACE_PHASE4_DESIGN.md).

---

## Giai đoạn 3 — kết quả thực tế và ca chưa chạy

| Kiểm tra đã chạy | Kết quả |
| --- | --- |
| Workspace suite | **240 PASS**: ACL/roles/privacy/revoke, editing/field policy, review lock, participant reconcile, averaging/weight/audience-safe aggregate, tree/cycle/depth/size, invalid bulk, CSRF declarations, new permission grant/deny/default=false, snapshot/additive migration/SQL generation, release guard, query translation; interceptor xác nhận **0 kết nối SQL** |
| Authorization V2 | **130 PASS**, memory/model/offline SQL |
| Scheduling | **83 PASS**, quy tắc thuần/regression WorkTaskAccess |
| Attendance | **51 PASS**, logic/metadata/offline SQL |
| WorkRequestNotification | **34 PASS**, quy tắc quyết định và thông báo thuần |
| Browser editing fixture | **14 PASS**: panel/fullscreen/dirty cancel/409 giữ draft/POST token-version, lookup text-safe và giữ selected, refresh context, bulk IDs/versions/error giữ lựa chọn, response race |
| Browser create fixture | **7 PASS**: source switch giữ text/deadline, payload mới, retry giữ idempotency key, disabled UI không mất POST fields, continue đổi request key sau thành công, modal discard cancel, session lỗi không mất draft |
| Browser customization regression | **8 PASS**, fixture GĐ2 với JS thật |
| Build | App/Razor + project Workspace/Authorization/Scheduling/Attendance/Notification; ApprovalWorkflow project **build only**. Build cuối 0 lỗi/0 cảnh báo |
| SQL inventory | SELECT trước/sau cùng số đếm, 58 migrations; không fixture/database mới/ghi dữ liệu thật |

Tổng **538 kiểm tra thuần/offline** và **29 kiểm tra component trình duyệt giả lập**. Browser fixtures chạy Edge headless, HTML tổng hợp, fetch mock và chặn mạng; **không là UI website Razor thật hoặc kiểm chứng auth server/SQL transactions**.

Chạy: build từng project vào `artifacts/workspace-phase3/build`, chạy DLL WorkspaceTests; Python Playwright chạy `browser-task-editing.py`, `browser-task-create.py`, `browser-customization.py` trong `tests/NhatTanHRM.Tests/Workspace`. Cần Edge/Python Playwright; không khởi động web/database. Logs `artifacts/workspace-phase3-*.txt`, SQL `artifacts/workspace-phase3-migration.sql`.

### NOT RUN — không được đánh dấu PASS bởi build/policy/mock

- Apply/rollback/rehearsal 3 migrations trên SQL Server, constraint/default/version, participant orphan handling và query execution/performance. ToQueryString chỉ chứng minh dịch SQL.
- HTTP thật cho đầy đủ grant/deny, creator/assignee/collaborator/follower/reviewer/manager/outsider: trực tiếp ID, file archived/private, CSRF, XSS, IDOR và lỗi model binding.
- Hai phiên/host tranh rowversion; membership/privacy/config thay đổi trong lúc action chờ lock; group/move source race; bulk rollback khi phần tử cuối sai quyền/version/child; không được cập nhật một phần.
- Move source toàn cây: FK/group/version, active account/module access của mọi người, thiếu membership, inactive/historical participant, archived descendants, source project cũ, không copy task hoặc mất link/files/history.
- SQL rollup nhiều tầng/weighted, chuyển privacy/participants, parent đang nghiệm thu/đã xong, thiếu audience, subtree source mismatch; 100% không Completed tự động; báo cáo authorized leaves không lặp parent/child.
- Upload thành công/thất bại/rollback transaction và dọn **chỉ file mới của request**, archive file không xóa; tải sau mất membership; file path/size/type thực tế.
- Mention recipient permission recheck, notification inbox/push delivery sau revoke, dedup/event keys trong SQL; không thay role hoặc mở quyền khi mention.
- UI Razor thật/mobile/a11y, modal source switching/group defaults, inactive/archived saved selections, six detail sections, multiple dirty forms và mất phiên; keyboard/checkbox multi-select.
- ApprovalWorkflow SQL suite và các Authorization SQL/Phase9/Backfill suites: **không chạy**, vì có tạo/ghi database. Không dùng HRM_DB cho fixture và chưa có phê duyệt DB test riêng.

Chỉ nghiệm thu vận hành sau phê duyệt điều kiện test/schema phù hợp. Không tự apply/seed/grant để đạt PASS. Quyết định review nâng cao, acceptance/extension/transfer thuộc GĐ4; nhãn/fields và template/copy chưa được coi là đã kiểm ở GĐ3.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Kết quả và giới hạn Giai đoạn 2

| Kiểm tra đã thực hiện | Kết quả / phạm vi |
| --- | --- |
| Workspace pure/model/offline SQL | **155 PASS**, interceptor xác nhận 0 kết nối: privacy 3 mức/legacy NULL, revoke, capabilities, archive, unsupported flags, preference validation, append-only permission/no grants, V2 deny, registry discovery, snapshot, release guard, SQL translation và SQL generation |
| Authorization V2 | **130 PASS**, memory/model/offline SQL, không startup host |
| Scheduling | **83 PASS**, quy tắc nghiệp vụ thuần và regression WorkTaskAccess |
| Attendance | **51 PASS**, logic/metadata, không chạy SQL ghi |
| WorkRequestNotification | **34 PASS**, quy tắc quyết định/truy cập/thông báo thuần |
| Browser component fixture | **8 PASS**, Edge headless trên HTML giả lập với JavaScript thật; fetch mock, chặn toàn bộ mạng: nhận dạng 9 cột, ẩn cột, width, token/source/version, filters, conflict, move payload và giữ DOM khi lỗi |
| Build | App + Workspace và các project trên, ApprovalWorkflow project: 0 lỗi/0 cảnh báo; Razor được compile |
| JavaScript/diff | node --check cho JS sửa mới; git diff --check |
| HRM_DB SELECT | Đếm trước/sau và migrations không đổi; không ghi hoặc khởi động ứng dụng |

Tổng **453 kiểm tra thuần/offline**, cộng **8 kiểm tra component trình duyệt giả lập**. Không gọi component fixture là kiểm thử giao diện website thật hoặc kiểm thử server quyền truy cập.

Chạy suite C# sau khi build: `dotnet artifacts/workspace-phase2/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite workspace`. Browser fixture: `tests/NhatTanHRM.Tests/Workspace/browser-customization.py`, cần Python Playwright và Edge; không kết nối website/database. Log trong `artifacts/workspace-phase2-*.txt`, migration SQL tại `artifacts/workspace-phase2-migration.sql`.

### Các ca bắt buộc chưa thực hiện — NOT RUN

- Apply/rollback migration trên SQL Server, kiểm constraint/default/RowVersion thực tế, query execution và hiệu năng aggregate/leaf progress. ToQueryString không chứng minh SQL đã chạy thành công.
- HTTP thật với owner/manager/member/outsider, grant/deny, tamper workspace/task/file/role IDs, CSRF và truy cập trực tiếp. Không sử dụng HRM_DB để tạo fixture.
- Tạo/chỉnh workspace, lưu đầy đủ checkbox false, tìm nhân viên, chuyển chủ/member responsibility, thao tác đồng thời giữa 2 phiên/2 host.
- 3 privacy trên danh sách/Cá nhân/search/chi tiết/con/file/notification/report, và mất membership trong lúc có cửa sổ mở; không rò private task trong log/group counts.
- Drag source group: task tree, private child không có quyền, archive child, cycle/depth/size limit; rollback cả cây khi lỗi; không sửa trường khác hoặc tạo bản sao.
- Drag personal overlay giữ source group, archive/restore nhóm có việc giữ link/counter, dữ liệu phát sinh và nhiều thành viên cùng group cấu hình.
- Lưu layout/tab cùng lúc giữa hai trình duyệt; per-user isolation, stale archived group filter, sticky title/header và responsive/accessibility trên trang Razor thật.
- ApprovalWorkflow SQL suite (có tạo/ghi database) và các Authorization SQL/Backfill/Phase9 HTTP suites: **không chạy**. Build không thay thế kiểm thử workflow thực.

Chỉ nghiệm thu vận hành khi người dùng phê duyệt điều kiện kiểm SQL/UI/schema phù hợp. Chưa được tạo database test hoặc apply HRM_DB; không đánh dấu các ca này PASS, không bỏ qua release guard để hoàn thành kiểm thử.

---

### Hồ sơ giai đoạn trước (để đối chiếu, không là trạng thái mới nhất)

## Kết quả Giai đoạn 1 — giới hạn kiểm chứng

Đã triển khai `tests/NhatTanHRM.Tests/Workspace` và thêm vào solution. Suite dùng LINQ in-memory của **predicate đang dùng thật**, metadata EF, SQL translation và interceptor cấm mọi kết nối SQL. Không tạo DB/host hoặc ghi HRM_DB.

| Bộ kiểm tra | Kết quả |
| --- | --- |
| Workspace | **82 PASS**; source ACL/role/removal responsibilities, chuyển chủ bằng hàm nghiệp vụ dùng thật, personal relation dedup/same Id, overlay, SQL translation, FK/version/idempotency index, snapshot/additive migration, không grant, registry discovery, fail-closed schema và inactive account/employee; release guard vẫn chặn catalog metadata |
| Authorization V2 | **130 PASS** trên memory/model/offline SQL |
| Scheduling | **83 PASS**, gồm WorkTaskAccess và regression lịch |
| Attendance | **51 PASS**, gồm tính chấm công và metadata/migration offline; chỉ file tạm trong build output |
| WorkRequestNotification | **34 PASS**, quy tắc quyết định/truy cập/thông báo thuần |
| ApprovalWorkflow project | Build 0 lỗi/0 cảnh báo; **không chạy** suite SQL |
| JavaScript | `node --check` đạt cho workspaces/work-management/work-create/work-employee-search |

Các build đã chạy không lỗi/cảnh báo. Tổng assertion thuần: **380**, không phải 380 kịch bản tích hợp. Evidence `artifacts/workspace-phase1-*-build.txt`, `*-tests.txt`; SQL kiểm tra sinh từ bộ Workspace tại `artifacts/workspace-phase1-migration.sql`.

### Không được đánh dấu PASS tích hợp

| Yêu cầu | Đã kiểm chứng | Còn NOT RUN |
| --- | --- | --- |
| Không quyền/Create, role/deny/inactive | Engine và policy thuần | POST thật qua MVC với SQL/schema mới |
| Private/IDOR/source revoke/Download/notification | Predicate dùng chung, resolver gating, rà mã endpoint | SQL HTTP file/inbox/push và browser |
| Owner transfer/cuối cùng/self-promotion | Owner/role/removal guard thuần, FK/version model | Transaction transfer thật, hai kết nối chạy đua |
| Trách nhiệm assignee/reviewer trước removal | Hàm nghiệp vụ với mọi status, cả archived unfinished | Query SQL/response danh sách việc private và chuyển giao thực tế |
| Không bản sao/overlay/counts | Cùng object/Id, OR/EXISTS predicate, FK bảng nối | Hai browser cập nhật và SQL rowcount, paging/filter/group counts |
| Readonly archived, concurrency | Predicate write và model token/fail-closed | POST stale token thật, rollback tệp, request/lease timeout |
| UI tab/modal/pin/order/group/panel | Razor compile + JS syntax | Render/thao tác responsive/keyboard trên dữ liệu schema mới |
| Migration | Model/snapshot và SQL offline; không data/grant operations | Apply/Down/rehearsal, lock duration/index/constraint thực tế |
| Duyệt đơn | Quy tắc thuần cũ và project build | Sequential approval/notification SQL end-to-end |

Người dùng **chưa cho phép DB test riêng**. Không khởi động F5 để thử ghi, không áp migration cho đủ test, không dùng suite SQL tự tạo DB. Chỉ sau khi có quyết định mới về môi trường mới chạy các dòng NOT RUN. Dừng ở GĐ1; không chuyển GĐ2.

### Lệnh tái lập thuần

```powershell
dotnet build tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --artifacts-path artifacts/workspace-phase1/build -p:NuGetAudit=false --ignore-failed-sources
dotnet artifacts/workspace-phase1/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite workspace
```

Tương tự build/run riêng các project thuần AuthorizationV2Tests, SchedulingTests, AttendanceTests, WorkRequestNotificationTests; không `dotnet run` ứng dụng web và không chạy ApprovalWorkflowTests/Phase9 SQL. Các PERS/WS/UI/FLOW test case GĐ0 bên dưới vẫn là danh sách nghiệm thu, không tự đổi sang PASS bởi build hoặc predicate pass.

---

## Hồ sơ Giai đoạn 0 — giữ để đối chiếu lịch sử

Giai đoạn 0, 05/12/2026. Test case tương lai dưới đây là **kế hoạch, chưa PASS**. Thiết kế tại [WORKSPACE_DESIGN.md](WORKSPACE_DESIGN.md); quyền tại [WORKSPACE_PERMISSION_MATRIX.md](WORKSPACE_PERMISSION_MATRIX.md).

## 1. Phạm vi an toàn và kết quả thực tế Giai đoạn 0

| Kiểm tra đã thực hiện | Kết quả | Giới hạn |
| --- | --- | --- |
| SELECT inventory HRM_DB | Đọc 14 bảng công việc, schema/FK, migration và aggregate quyền; 58 migrations | Không ghi nghiệp vụ; nhiều SELECT không là snapshot toàn DB |
| Build AuthorizationV2Tests và ứng dụng tham chiếu | 0 lỗi, 0 cảnh báo | Không chạy Program web, seeder hoặc migration |
| AuthorizationV2Tests | **130 checks PASS**, in rõ không mở kết nối DB | Bộ memory/model/SQL generation; không test HTTP/SQL write |
| Build SchedulingTests | 0 lỗi, 0 cảnh báo | Dùng cùng thư mục build tập trung |
| SchedulingTests | **83 checks PASS**, gồm WorkTaskAccess creator/managed scope | Không kiểm thử workspace mới hoặc giao diện |
| Đối chiếu model/snapshot bằng bộ thuần | PASS trong AuthorizationV2Tests | Không thay thế việc áp migration thử trên SQL được duyệt |

Lệnh đã chạy, output tại `artifacts/workspace-phase0-*`:

```powershell
dotnet build tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --artifacts-path artifacts/workspace-phase0/build -p:NuGetAudit=false --ignore-failed-sources -v quiet
dotnet artifacts/workspace-phase0/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite authorization
dotnet build tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --artifacts-path artifacts/workspace-phase0/build -p:NuGetAudit=false --ignore-failed-sources -v quiet
dotnet artifacts/workspace-phase0/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite scheduling
```

NuGetAudit=false chỉ tắt truy vấn advisory mạng trong lượt build, không tắt test, validation hay quyền. Không dùng kiểm tra trên HRM_DB để giả lập fixture. Không chạy `BusinessFixture`, các suite SQL/HTTP Phase9 hoặc WorkflowAcceptance: chúng tạo DB/migration/dữ liệu. Test HTTP đã có ở `Phase9Tests/BusinessHttpTests` về tải tài liệu, chống IDOR và nhóm cá nhân được đọc làm nguồn tái sử dụng, không báo là đã chạy lại.

## 2. Môi trường kiểm thử phải được chấp thuận

- Unit: memory fake store, state machine thuần, expression SQL translation, model/snapshot offline, JS DOM/browser fixture không truy cập HRM_DB.
- Integration SQL có ghi: chỉ chạy sau khi người dùng chấp thuận database test cụ thể, đường kết nối và vòng đời. Dùng **một** database được quản lý cho cả đợt, không tự tạo DB theo mỗi case/phiên; guard tên không chấp nhận HRM_DB, kiểm server/database trước mọi write.
- Fixture Id riêng, tài khoản giả và file tạm bên trong root test; không dùng token/cookie/account production. Không chạy web host Program thật để vô tình seeder/background service ghi dữ liệu.
- Test UI có dữ liệu dùng host fixture và authentication giả được kiểm soát trong project test, không bật bypass trên website thật. Chưa có quyền môi trường này thì ghi NOT RUN và dừng cổng giai đoạn cần kiểm tra đó.
- Các smoke HRM_DB nếu cần chỉ SELECT/GET không phát sinh nghiệp vụ; không POST login nếu phát sinh ghi phiên/account, không tạo task thật để thử. Giai đoạn 0 không khởi động app hoặc restart Production/Worker.

## 3. Hợp đồng Cá nhân P01–P10

| Test ID | Tình huống/khẳng định | Liên kết yêu cầu |
| --- | --- | --- |
| PERS-01 | Một việc nguồn cá nhân + việc tại A/B/C, actor có từng quan hệ creator/assignee/collaborator/follower/reviewer; Cá nhân trả đúng tập được phép | P01, P02 |
| PERS-02 | Một task actor đồng thời nhiều vai trò; Tất cả chỉ 1 dòng, Count DISTINCT=1; mỗi tab vai trò phù hợp có 1 | P03, P08 |
| PERS-03 | Tạo việc ở A rồi mở tại Cá nhân/A/List/Kanban/Lịch/Details; tất cả trả cùng WorkTaskId và không có INSERT bản sao | P03 |
| PERS-04 | Từ Cá nhân sửa tiến độ/trạng thái/Result; tại A đọc lại cùng giá trị/version. Làm ngược lại cho comment/checklist/upload | P04 |
| PERS-05 | Hiện cột nguồn đúng Id/tên/icon; lọc A/B/C/null; dropdown không trả workspace không được xem | P05 |
| PERS-06 | Nhấn nguồn hợp lệ chuyển tới tab; đổi URL WorkspaceId khác, xóa membership trước click hoặc khi panel mở đều không truy cập được | P06, P09 |
| PERS-07 | Hai nhân viên đặt cùng task vào nhóm cá nhân khác nhau; WorkTask.WorkGroupId/WorkspaceId/UpdatedAt không đổi; nhóm nguồn và nhóm người kia không đổi | P07 |
| PERS-08 | Trang/bộ lọc/counter/báo cáo không lặp do join membership/participant/group/file; tổng không bằng cộng số tab có giao nhau | P08 |
| PERS-09 | Member bị cấm Comment/Attach/Edit/Assign hoặc V2 Deny; mở từ Cá nhân vẫn bị chặn như từ nguồn | P09 |
| PERS-10 | Task RequiresReview đang InProgress 100%; đổi trạng thái từ Cá nhân/Kanban/bulk không vượt PendingReview; acceptance cũng không bị bỏ qua | P09 |
| PERS-11 | Loại member có task đã hoàn tất, link nhóm và lịch sử participant còn lưu; task biến khỏi Cá nhân, Count, search, file, notification, export; URL trực tiếp bị chặn | P10 |
| PERS-12 | Loại member có task chưa xong thì giao diện chặn, liệt kê đúng việc được xem; xử lý chuyển giao xong mới loại; task private bị che metadata nếu người loại không được xem | P10 |
| PERS-13 | Thu hồi membership đúng lúc POST/Download/push; request kiểm lại quyền nguồn, không dùng sessionStorage/cache preference làm grant | P09, P10 |
| PERS-14 | Việc con có quan hệ trực tiếp nhưng cha không được xem hoặc không phù hợp filter; hiển thị độc lập, không lộ tên/mã/đếm cha/con ngoài quyền | P01, P08, P09 |
| PERS-15 | Thay nhóm cá nhân/task filter khi nguồn archived; read/write theo D02, không tự mở quyền phục hồi | P07, P09 |
| PERS-16 | Re-add member, đổi role, đổi privacy hoặc V2 deny sau khi mở tab; kết quả và cache invalidation đúng policy hiện hành | P09, P10 |

Tập cá nhân được chọn bằng quan hệ trực tiếp AND quyền nguồn. Test phải gọi controller/resolver/filter thật ngoài unit predicate để tránh các bản sao guard đi lệch nhau.

## 4. Giai đoạn 1 — nền tảng

| ID | Nội dung bắt buộc |
| --- | --- |
| WS-01 | Cá nhân mặc định không chèn workspace trong DB; không rename/delete, người không có View bị chặn |
| WS-02 | Tạo workspace đúng một owner; retry cùng idempotency key không trùng; đầu vào màu/icon/tên invalid bị chặn |
| WS-03 | Thành viên nhiều cơ sở; lookup theo tên/mã/branch/department chỉ trong scope V2, account và employee active |
| WS-04 | Member thêm trùng/batch trùng, self-promotion, giả OwnerEmployeeId/Role và direct endpoint đều bị chặn |
| WS-05 | Manager chỉ thêm/loại member thường, không sửa owner/manager khác; V2 deny thắng quyền workspace |
| WS-06 | Transfer owner đồng thời hai request: một thắng, không có 0/2 owner; chủ cũ chuyển vai trò theo lựa chọn |
| WS-07 | Thêm member tab xuất hiện không cần chấp nhận; loại tab biến mất; nhiều workspace/ghim/thứ tự riêng user, không mất tab vì menu overflow |
| WS-08 | Archive/restore không xóa task/file/history; owner/member xem archived đúng D02, không sửa task khi nguồn readonly |
| WS-09 | Không tự tạo workspace theo đơn vị/project; chưa mapping legacy thì chặn cutover thay vì mở public |
| WS-10 | Task/group/child nguồn khác, Id đoán, workspace giả trên form bị chặn; parent-child cùng nguồn kể cả null |
| WS-11 | Giao người ngoài/nhân viên inactive/account inactive bị chặn; assignment và loại member chạy đua không tạo việc giao cho người đã bị loại |
| WS-12 | Giữ nguyên task Id và nhóm cá nhân baseline; không thay quyền tài khoản thật |

GĐ1 nghiệm thu PERS-01–PERS-14 với các quy tắc đã sẵn sàng. Không mở chế độ Public/Restricted/Private có thể chọn nếu guard tương ứng chưa triển khai/kiểm thử. Legacy private giữ quyền cũ, task nguồn chung mới dùng mặc định hạn chế đã được duyệt.

## 5. Giai đoạn 2–3 — settings và thao tác

- SET-01: schema settings allowlist, kiểu/range/length, thiếu flag là deny; manager không tăng quyền của mình hoặc sửa tài khoản V2.
- SET-02: tổ hợp 3 privacy × 3 role × related/unrelated × V2 grant/deny × active/inactive; cùng kết quả List/Search/Details/Children/Counts/File/Notifications/Reports.
- SET-03: archived/rename/reorder/collapse/restore nhóm không cascade task, shared group giống nhau giữa member; cá nhân chỉ thay tổ chức của mình.
- SET-04: lưu tab/cột/độ rộng/thứ tự theo UserId từ principal, chống XSS trong JSON/icon/color; đổi tài khoản cùng trình duyệt không dùng nhầm preference.
- EDIT-01: tạo modal từ nhóm/space/child chọn đúng nguồn/group; lỗi model trả lại đủ select; Enter/Tạo và tiếp tục không gửi trùng.
- EDIT-02: sửa đầy đủ allowlist field; không overposting owner/creator/private/settings; chuyển người/nhóm/nguồn kiểm quyền từng trường.
- EDIT-03: hai trình duyệt cùng RowVersion: request cũ nhận xung đột rõ, không ghi đè, không tạo history/notification/file thừa; tương tự group/checklist/comment.
- EDIT-04: cây 1–8 cấp, depth vượt mức, cycle trực tiếp/gián tiếp, đổi cha đồng thời, cha/con khác workspace bị chặn.
- EDIT-05: Manual/ChildrenAverage/WeightedChildren, weight không hợp lệ, phân quyền con và policy cha; không tiết lộ child progress qua aggregate riêng tư ngoài quyền.
- EDIT-06: bulk mixed quyền/version/status/nguồn; atomic hoặc kết quả từng mục theo hợp đồng được duyệt, không báo thành công toàn bộ khi một mục thất bại.
- FILE-01: loại/size/MIME/path traversal, tên gốc XSS, file giả, download Id ngoài quyền, upload khi archived, write metadata lỗi phải dọn file đã tạo.
- UI-01: giữ sidebar/màu/tiêu đề, chỉ Tạo công việc góc phải; + space/+ group/+ task phân biệt rõ; tab checklist riêng.
- UI-02: sticky header/name, không trùng Người giao, Thao tác không wrap, cấu hình cột; Desktop 1440/1280/1024, tablet 768 và mobile 390/360, keyboard/focus/label.
- UI-03: panel full screen/dirty trên mọi link, Escape/back, lưu tại chỗ giữ filter/scroll; create refresh vẫn kéo thả Kanban được.

## 6. Giai đoạn 4 — vận hành

- FLOW-01: cấu hình tiếp nhận bật/tắt; accept/reject reason và log, chỉ assignee đúng lượt; không Progress trước tiếp nhận.
- FLOW-02: không RequiresReview thì hoàn thành theo quy tắc; RequiresReview bắt buộc Result và reviewer, 100% chưa Completed; không bỏ qua bằng bulk/custom status/Kanban.
- FLOW-03: reviewer accept/rework/rating theo D04; stale review replay, gửi nhiều lần, hai reviewer đồng thời, không tự nghiệm thu trái rule.
- FLOW-04: extension pending không đổi DueAt; reject giữ hạn; approve có old/new/reason/actor/history và version; request trùng/idempotency.
- FLOW-05: transfer kiểm member active + scope, pending không đổi assignee, approve giữ file/comment/checklist/progress; tiếp nhận lại theo settings; race remove member.
- FLOW-06: cancel cần reason; reopen cần quyền/config/reason; CompletedAt và deadline history phản ánh đúng, không nhân bản review cũ.
- FLOW-07: checklist/con chưa xong chặn đúng settings; cập nhật config không âm thầm làm task đang chờ bỏ nghiệm thu.

## 7. Giai đoạn 5–6 — metadata, mẫu, định kỳ

- META-01: status chuẩn giữ numeric enum, custom status không lách accept/review; archive status đang dùng giữ dữ liệu hoặc chặn theo chính sách.
- META-02: priority display/color thay đổi không đổi ý nghĩa chuẩn; label nhiều lựa chọn không nhân bản task count.
- META-03: đủ 11 loại trường, culture số/tiền/ngày/timezone, required/default/order/filter; option/type đổi giữ giá trị cũ, không chuyển dữ liệu âm thầm.
- DEP-01: dependency tự tham chiếu/cycle nhiều bước/race, nguồn khác, predecessor chưa xong chặn start.
- KAN-01: kéo thả đúng quyền/transition/version, thất bại giữ vị trí; group theo assignee hoặc group dùng cùng tập được phép.
- CAL-01: ngày/tuần/tháng, StartAt/DueAt, qua tháng/năm/múi giờ, không deadline, quá hạn; filter không bị mất, không trộn lịch/chấm công.
- TPL-01: template snapshot version, checklist/con/participant/field đầy đủ, source copy chỉ khi được xem; đích phải có quyền tạo/giao, không mang private ACL ngoài nguồn.
- REC-01: ngày/tuần/tháng/năm/custom, lịch ngày 29/30/31, năm nhuận, start/end/timezone; pause/resume, deadline tương đối.
- REC-02: hai worker đồng thời, restart giữa occurrence/task/notification, retry sau timeout: unique occurrence bảo đảm một task, không sót công việc đã tới hạn theo policy catch-up được duyệt.
- REC-03: Development không chạy recurring writer; Production lease/multiple host; không sửa ISUP Worker hoặc dùng shared state của duyệt đơn.

## 8. Giai đoạn 7–8 — thông báo, thùng rác, báo cáo

- NOT-01: mỗi sự kiện yêu cầu có recipient hợp lệ, preference, EventKey unique theo task/event/version/recipient; transaction lỗi không gửi notification mồ côi.
- NOT-02: inbox/header/unread/open/push kiểm quyền hiện tại; thu hồi member, privacy đổi, account inactive đều ẩn; payload push hạn chế dữ liệu nhạy cảm.
- NOT-03: reminder gần hạn/quá hạn không spam cùng mốc; sửa deadline tạo mốc mới có chủ đích; không gửi từ Development trùng Production đối với recurring/reminder.
- BIN-01: task/group/workspace archive/restore giữ tree/file/history; không hard-delete/cascade; restore không làm sống lại quyền đã bị thu hồi.
- AUD-01: owner/member/role/setting/permission/archive/restore/important task đều log before/after/actor/time; audit itself không lộ private task ngoài quyền.
- REP-01: tập được phép dùng chung trước Count/Group/Export; group bằng Id không theo tên; không trộn workspace hoặc lộ thông tin qua filter.
- REP-02: root/leaf và nhiều role/label/group/link không nhân bản; cây có parent + 2 child phải cho metric theo công thức đã chốt, không cộng parent progress thêm lần nữa.
- REP-03: ngày/tuần/tháng/custom, đúng hạn, xử lý TB, rework, nhóm, workload; zero denominator/null deadline/reopen; drilldown ra đúng tập tạo metric.
- XLS-01: xuất theo nguồn/group/assignee/status/date/priority/label, quyền Export riêng; chống công thức từ chuỗi người dùng; file không có dòng/metadata ngoài quyền.

## 9. Cổng hồi quy và nghiệm thu từng giai đoạn

Mỗi giai đoạn: review diff giới hạn module → build → unit → SQL/HTTP nghiệp vụ trên môi trường được duyệt → UI khi có giao diện → security/concurrency → cập nhật báo cáo 11 mục. Chỉ chuyển tiếp khi test trọng yếu đạt hoặc người dùng quyết định rõ giới hạn; build thành công không phải nghiệm thu nghiệp vụ.

Các invariant phải giữ: Authorization V2 engine/precedence/ID cũ, deny/scopes; xử lý duyệt đơn cấp 1/cấp 2 và thông báo đúng lượt; F5 DefaultConnection/localhost/cookie; package signature và development deployment lock; ISUP Worker không sửa/không restart. Các test SQL duyệt đơn chỉ chạy trong fixture được duyệt; hiện NOT RUN.

Trước triển khai thật chạy lại inventory/mapping dry-run, bảo toàn ID/rowcount/hash, file backup/restore rehearsal theo phê duyệt, rồi smoke permission ở package thực. Không dùng HRM_DB để đạt PASS bằng ghi dữ liệu, không tạo database thay thế tự động, không tự phát hành.
