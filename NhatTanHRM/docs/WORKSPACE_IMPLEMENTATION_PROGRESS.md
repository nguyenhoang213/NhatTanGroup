# Tiến độ nâng cấp module công việc

## Hiện hành sau tái cấu trúc kiến trúc05/12/2026

Workspace Phase0–8 giữ nguyên nghiệp vụ. Đã gỡ signed release/receipt/journal startup, hash gates và readiness flags; không thay bằng framework kích hoạt khác. Sau EF migrations và cấp quyền phù hợp, chức năng hoạt động bình thường. Development/Production cùng HRM_DB, F5 chỉ localhost và không chạy Worker Production. Authorization V2, endpoint/resource guards, scope, privacy/ownership, CSRF, rowversion, audit và ApprovalWorkflow.Enabled được giữ.

Toàn solution/Release build0 lỗi0 cảnh báo; offline2084 PASS, browser96 PASS. Metadata SELECT xác nhận HRM_DB58 history, đúng9 pending Workspace; dữ liệu task5 archived/nhóm3/link1/history19 và grants/audit giữ nguyên. Không có backup/apply/DDL/grant/deploy hoặc DB mới. Production2026.12.04.2 không tương thích nâng schema riêng; cần khoảng bảo trì đồng thời được người dùng xác nhận. Chi tiết và kế hoạch: [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md). Các báo cáo Phase dưới đây là lịch sử nguồn trước refactor.


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Báo cáo Giai đoạn 8 — hoàn tất nguồn, dừng chờ xác nhận

Ngày 05/12/2026. Người dùng xác nhận nguồn GĐ7 và giao GĐ8; công thức D06 đã được đồng ý. Đã đọc lại bộ thiết kế/tiến độ/bàn giao GĐ0–7, tận dụng code hiện có, giữ UI và Authorization V2. Thiết kế hiện hành: [WORKSPACE_PHASE8_DESIGN.md](WORKSPACE_PHASE8_DESIGN.md); tổng trạng thái Phase0–8 và danh sách migration tại [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Các báo cáo phía dưới là lịch sử.

1. **Chức năng:** tổng quan personal/workspace, management report theo assignee/nhóm nguồn/workspace/status/priority; workload/progress/đến hạn/quá hạn/đúng hạn/thời gian lịch/kết quả/quality review; bộ lọc ngày/người/nhóm/status/priority/nguồn, Excel và drilldown. Không KPI/thưởng/lương.
2. **Mã nguồn:** WorkReportsController/Index mở rộng; WorkspaceReportModels/Query/Excel, work-reports.js; MyWork link có guard; Settings MembersCanExport hoạt động. Không sửa hệ thống phân quyền hoặc ISUP/đơn từ/nhân sự.
3. **Quyền:** Report172/Export173 PersonalWorkTasks, WorkReports.Export174 Management; explicit-only/default=false, không grant. Registry263/catalog workspace-8. Workspace/source capability + Private/membership + V2/scopes luôn giao nhau; export mixed denied bị từ chối toàn bộ.
4. **Công thức:** một WorkTaskId/một dòng; workload/progress/time theo authorized leaves trước filters; đúng hạn từ CompletedDueAt snapshot, legacy missing=unknown; reopen bỏ completion hiện hành. Duration là SQL DATEDIFF phút từ tạo UTC tới hoàn tất hiện hành, không giờ công. Review đếm lượt; drilldown task duy nhất, ghi rõ mẫu số.
5. **Query/UI/Excel:** SQL filter/COUNT/AVG/GROUP BY ID/EXISTS/paging, không N+1 theo dòng hoặc cộng cá nhân+chung. Page25, dropdown200 có cảnh báo/giữ selected ngoài cap; Excel10000 cap+1/refuse,3 sheets, text không formula/hyperlink. Giữ wm-* và module navigation.
6. **Migration:** 20261205072202_AddWorkspaceReports chỉ3 permission +4 dependency rows, không bảng/cột/index nghiệp vụ/grants/backfill; Designer/snapshot và SQL offline đã kiểm. Tổng9 workspace migrations nguồn chờ theo bàn giao, chưa tái kiểm HRM_DB. Signed guard vẫn chặn, không bypass.
7. **Build:** toàn NhatTanHRM.slnx (app/Razor/Release CLI/ISUP/test projects) và các regression projects ngoài solution **0 lỗi/0 cảnh báo**. ApprovalWorkflow/Authorization SQL/Phase9 chỉ build.
8. **Kiểm thử:** Workspace1781 + Authorization130 + Scheduling83 + Attendance51 + Notification34 = **2079 PASS offline**; Workspace interceptor0 SQL connections. Browser8 fixtures **96 PASS** (cũ86 + reports10), JS thật/HTML mock/network intercept. Node syntax/diff check qua. Logs/SQL/workbook/inventory: artifacts/workspace-phase8; scripts: tools/workspace-phase8.
9. **Chưa nghiệm thu:** SQL thực thi/plan/performance/concurrency/FK/apply/rollback, HTTP auth/CSRF/IDOR/Razor/responsive/a11y thật, live inbox/push/file+SQL rollback/lease/crash vẫn NOT RUN. Nhiều SELECT không phải snapshot transaction; AsOf chỉ cố định cửa sổ hạn, không giữ dữ liệu/quyền.
10. **Cờ/giới hạn:** thêm ReportingReady=false riêng report, tổng8 readiness flags false; hai worker Enabled=false. Giữ caps GĐ6/GĐ7, query correlated source/leaf cần profiling được duyệt. Không khẳng định quyền admin/hoang2103 đã cấp hoặc module có thể dùng.
11. **Dừng:** không kết nối/ghi HRM_DB, tạo DB, apply/seed/grant, chạy host/bật worker, deploy/restart/commit/push/merge. Người dùng xác nhận GĐ8 trước bước tiếp theo. Không tự kích hoạt module.

## Báo cáo Giai đoạn 7 — hoàn tất nguồn, chưa kích hoạt

Ngày05/12/2026. Đã tiếp tục bàn giao, sửa kiểm tra nonclustered key dùng design-time model, bổ sung fixture Collaboration và hoàn tất kiểm chứng offline. Thiết kế hiện hành: [WORKSPACE_PHASE7_DESIGN.md](WORKSPACE_PHASE7_DESIGN.md). Các báo cáo bên dưới là lịch sử.

- Chức năng: khôi phục task/checklist/tệp giữ dữ kiện; tài liệu chung private; sáu preference với concurrency/audit; notice tập trung và reminder opt-in; UI giữ draft, CSRF/tokens, ngăn submit lặp. Sidebar Công việc giữ readiness/quyền.
- Schema: AddWorkCollaboration thêm4 bảng, permissions170–171 explicit-only; catalog workspace-7/registry endpoint-workspace-7.0,262 declarations. SQL đã sinh offline, chưa apply;8 workspace migrations nguồn pending theo bàn giao, không tái kiểm DB.
- Build app/Razor và6 projects:0 lỗi,0 cảnh báo. Offline1986 PASS: Workspace1688, Authorization130, Scheduling83, Attendance51, Notification34. Workspace0 SQL connections. ApprovalWorkflow build only.
- Browser86 PASS:6 fixtures cũ69 + Collaboration17; JS thật/HTML/fetch mock, network chặn. Node syntax và diff whitespace qua. Logs/inventory ở artifacts/workspace-phase7; scripts ở tools/workspace-phase7.
- Giới hạn: danh sách Collaboration cap100, chưa paging. Chưa nghiệm thu SQL concurrency/HTTP auth/CSRF/Razor/live push/file+SQL rollback. Không đọc/ghi HRM_DB, chạy host, apply/seed/grant, bật worker, restart/deploy, commit/push hoặc sang GĐ8. Bảy readiness flags và hai worker vẫn false.

## Báo cáo Giai đoạn 6 — mã nguồn, chưa nghiệm thu vận hành

**Đã triển khai nguồn GĐ6 theo yêu cầu “tiếp tục giai đoạn 6”. Chưa apply migration, bật writer, nghiệm thu SQL/HTTP/Razor thật hoặc phát hành. Dừng trước GĐ7.** Thiết kế hiện hành tại [WORKSPACE_PHASE6_DESIGN.md](WORKSPACE_PHASE6_DESIGN.md). Các báo cáo GĐ5 trở xuống là lịch sử.

1. **Chức năng:** sao chép cây/source fingerprint/idempotent request; mẫu có immutable versions/hash, lưu phiên bản mới/archive/restore; workflow/acceptance/checklist/progress mới, typed fields/nhãn/dependencies/rules; lịch daily/weekly/monthly/yearly/interval-days, timezone/DST/month-end, catch-up All/Latest/Skip, preview/pause/resume/end/archive/restore. Occurrence ghim policy/version; audit actor/origin/before-after; worker riêng tắt mặc định. Không sửa task nguồn, sidebar/layout, đơn từ hoặc ISUP.
2. **Files:** Models/WorkTaskRepeating + DTO; DbContext.WorkTaskRepeating; BlueprintPolicy/Service, RepeatingService, RecurrencePolicy, RepeatAuditPolicy, RecurringWorker; MyWorkController.Repeating; resolver/registry; CopyTask/Repeating/Schedule/_RepeatFields và work-task-repeating.js; hai migrations/designer/snapshot; tests/scripts/docs. WorkTaskEditor chỉ thêm actor user rõ ràng cho kiểm Assign từ worker; Program chỉ đăng ký worker Production khi được bật. `artifacts/workspace-phase6/files.txt` là toàn working tree, chứa cả GĐ3–GĐ5 chưa commit.
3. **Schema:** sáu bảng mới gồm templates, versions, schedules, occurrences, spawn idempotency và repeat audit; Occurrences thêm nullable version/policy provenance trong migration audit. FK Restrict, unique schedule+UTC slot/version/request/root và checks. Không thêm cột WorkTasks, đổi enum/ID cũ hoặc backfill dữ liệu.
4. **Quyền:** không thêm mã/grant, catalog workspace-4/IDs1–169. Dùng View/Create/SharedView/SharedCreate/Assign, source membership/privacy/audience ceiling từng node và target capabilities/scopes; owner schedules/templates. Registry endpoint-workspace-6.0/**255 declarations** khớp MVC. Mười declaration mới, sáu POST có anti-forgery. Mất quyền không giữ lối đi qua template/version/library/worker/audit.
5. **Migration:** `20261205055059_AddWorkTemplatesAndRecurrence` và `20261205060557_AddWorkRepeatingAudit`, SQL offline tại `artifacts/workspace-phase6/migration.sql`. Tổng bảy workspace migrations nguồn pending theo bàn giao/các lượt này; không tái kiểm DB thật. Sáu readiness flags false, WorkRecurring.Enabled=false. Release/catalog guard, verifier/keys/locks giữ nguyên; không bypass để thử schema.
6. **Build:** app/Razor/Workspace và năm regression projects **0 lỗi, 0 cảnh báo**. ApprovalWorkflow chỉ build, không chạy SQL suite. Migration/script dùng design-time factory, không khởi động host/seeder.
7. **Tests:** Workspace **1.605 PASS**, interceptor **0 SQL connections**; Authorization130/Scheduling83/Attendance51/Notification34 → **1.903 PASS offline**. Browser Workflow11/Edit14/Create7/Customization8/Metadata11/Repeating18 → **69 PASS HTML/fetch mock**, JS thật/network blocked. Node syntax và diff check qua. Logs/builds ở `artifacts/workspace-phase6/`; không cộng lại baseline721 vào1.605.
8. **Chưa kiểm:** apply/rollback/query execution/performance, transaction/crash/FK/rowversion/two-host/lease races; server HTTP auth/CSRF/IDOR/XSS thật; Razor runtime/responsive/a11y/timezone thật; live notification/push. Không gọi model/unique key/mock là nghiệm thu những ca này. Không kết nối hoặc ghi HRM_DB trong GĐ6, không database test. Inventory GĐ4 chỉ là lịch sử, chưa tái xác minh.
9. **Giới hạn:** cây100/8 cấp, JSON1 MB/checklist200; library100 root-authorized candidates/20 version gần nhất,100 lịch mỗi owner,50 occurrence/audit. Sau mốc đã xử lý, version/cadence/đích/người cố định; đổi cần lịch mới. Metadata inactive/cross-space và nguồn có incoming dependency ngoài cây bị chặn, không tự bỏ dữ liệu/quyền. Lịch hiện chỉ owner quản lý; thu hồi quyền/inactive khiến worker pause, không tự chuyển người. Query/lock throughput và nhiều query xác minh scope cần profiling SQL.
10. **Quyết định:** policies mốc bị lỡ/ngày thiếu là lựa chọn trên form; mặc định lịch paused, All catch-up, Skip ngày thiếu. DST gap skip/overlap first; giữ timezone/anchor. Còn approval môi trường SQL/UI, rehearsal crash/two host và signed catalog extension/grants/release/bật writer. Không tự áp DB hoặc chạy nền để lấy PASS.
11. **Tiếp theo:** review và kiểm thử vận hành GĐ6 trong môi trường được phê duyệt; GĐ7 chỉ khi người dùng yêu cầu riêng. Không commit/push/merge/deploy/restart Production/Worker. Bật writer sau này cần cấu hình và restart được duyệt vì đăng ký worker diễn ra lúc startup.

---

### Hồ sơ Giai đoạn 5 (lịch sử)

## Báo cáo Giai đoạn 5 — mã nguồn, chưa nghiệm thu vận hành

**Người dùng yêu cầu “phát triển gd5”. Đã hiện thực nguồn GĐ5 và kiểm chứng offline; chưa áp migration, chưa nghiệm thu SQL/HTTP/Razor thật hoặc phát hành. Không sang GĐ6.** Thiết kế hiện hành: [WORKSPACE_PHASE5_DESIGN.md](WORKSPACE_PHASE5_DESIGN.md). Các báo cáo GĐ4 trở xuống là lịch sử.

1. **Chức năng:** trạng thái tùy chỉnh ánh xạ enum chuẩn; tên/màu ưu tiên; nhãn; 11 kiểu trường, defaults/required snapshot/version/archive/options; phụ thuộc có cycle và cạnh con→cha ngầm; guard begin/progress/review/complete/reopen/archive/move; filter/prefs; Kanban theo trạng thái/người/nhóm; lịch ngày/tuần/tháng theo start/due/span và nhóm chưa có ngày. Giữ một WorkTaskId, workflow GĐ4, sidebar/layout.
2. **Files:** Models/WorkTaskMetadata + ViewModels; DbContext.WorkTaskMetadata; MyWorkController.Metadata/WorkspacesController.Metadata; MetadataPolicy/Service/Query/Display; metadata Razor/JS; migration/designer/snapshot; registry/resolvers; kiểm thử/docs. Danh sách toàn working tree ở `artifacts/workspace-phase5/files.txt`, vẫn bao gồm GĐ3/GĐ4 chưa commit; không phải diff riêng GĐ5.
3. **Schema:** 8 bảng metadata; WorkTasks thêm CustomStatusId nullable và RequiredFieldIdsJson nullable; typed values decimal(18,4)/date/bool/text/employee/options. FK Restrict, unique pairs/names và checks; cùng nguồn/cycle kiểm ở service trong transaction. Không đổi enum cũ hoặc business backfill.
4. **Quyền:** không thêm permission/grant; Configure159 và Edit161 hiện có, trạng thái dùng Progress/Review; membership/privacy/capability/relationship tiếp tục kiểm. Catalog giữ workspace-4/IDs1–169; registry endpoint-workspace-5.0, **245 declarations** khớp discovery; năm endpoints mới, ba POST có anti-forgery.
5. **Migration:** `20261205044945_AddWorkspaceTaskMetadata`; SQL offline tại `artifacts/workspace-phase5/migration.sql`. Tổng năm migrations workspace chưa áp. Thêm MetadataReady=false; cả năm readiness flags false. Guard release đối với các catalog migration cũ vẫn chặn; không đổi signature/verifier/keys/locks.
6. **Build:** app/Razor/Workspace và năm project regression build **0 lỗi, 0 cảnh báo**; ApprovalWorkflow chỉ build. EF migration/script dùng design-time factory, không startup host/seeder.
7. **Tests:** Workspace **721**, Authorization V2 **130**, Scheduling **83**, Attendance **51**, WorkRequestNotification **34** → **1.019 PASS thuần/offline**; interceptor Workspace **0 SQL connection**. Browser mock workflow11/edit14/create7/customization8/metadata11 → **51 PASS**. Node syntax ba JS và git diff --check qua. Logs ở `artifacts/workspace-phase5/`.
8. **Chưa kiểm:** SQL apply/rollback/execution/performance/FK/transactions/rowversion races; server HTTP auth/CSRF/IDOR thật; Razor runtime/visual/mobile/a11y/timezone tích hợp; push/file rollback thật. HTML mock/build không thay nghiệm thu website/SQL. Không truy vấn hoặc ghi HRM_DB trong GĐ5; kiểm kê DB GĐ4 chỉ là dữ liệu lịch sử, không tuyên bố đã tái xác minh.
9. **Giới hạn:** metadata nhãn/trường/trạng thái cấu hình thuộc workspace chung; nguồn cá nhân giữ chức năng chuẩn và dependency trên hai task được phép xem. Field hiện bảng bằng badge trong ô tên, không tạo hệ cột khác. Kanban phân trang25; lịch500; nhóm theo người/nhóm không kéo để tự giao việc. Chuyển nguồn khi đang dùng metadata/dependency bị chặn để giữ dữ liệu. Task bắt buộc field đã archive vẫn điền được theo snapshot. Graph/lock/SQL cần rehearsal hiệu năng.
10. **Quyết định:** 11 kiểu đã chọn và giải thích trong thiết kế do tài liệu cũ không liệt kê. Còn phê duyệt môi trường SQL/UI, signed catalog extension, grant và release thực tế; không tự chọn môi trường hoặc cấp quyền. KPI và recurrence không thuộc GĐ5.
11. **Tiếp theo:** review/kiểm thử thực tế GĐ5 trong môi trường được duyệt hoặc yêu cầu giai đoạn sau riêng. Không commit/push/merge/deploy, không restart Production hoặc ISUP Worker, không sửa module đơn từ/nhân sự.

---

### Hồ sơ Giai đoạn 4 (lịch sử)

## Báo cáo Giai đoạn 4 — mã nguồn chờ kiểm tra

**Đã triển khai nguồn GĐ4 theo cả ba lựa chọn người dùng đã chốt. Chưa apply migration, chưa nghiệm thu SQL/HTTP/Razor thật hoặc phát hành. Dừng trước GĐ5.** Các ghi chép “chờ D04/D05” phía dưới là lịch sử trước câu trả lời đồng ý.

1. **Chức năng:** acceptance/decline/resend; một reviewer/no-self/rating1–5/rework; snapshot rules/checklist/con/result/reasons; extension/transfer/reopen requests + approve/reject/withdraw, personal self-management và shared no-self-approval; controlled reviewer reassignment; guard status/progress/Kanban/Edit/bulk/archive/move; workflow notifications và history facts. Giữ TaskId/details/layout/sidebar/Worker/đơn từ.
2. **Files:** `artifacts/workspace-phase4-files.txt` ghi toàn working tree (còn chứa GĐ3 chưa commit); `workspace-phase4-new-dirty-paths.txt` tách các path mới so với danh sách GĐ3. GĐ4 chính: Models/WorkTaskWorkflow.cs; DTO Workflow; MyWorkController.Workflow; WorkTaskWorkflowPolicy/Service; Editor.Workflow/WorkflowGuards/Reviewer; resolver Workflow; EF workspace mapping/migration/snapshot/catalog/registry; _Workflow/Details/Settings/row/Kanban và JS; policy/browser tests và docs. Các file GĐ3 được cập nhật tích hợp, không reset/commit.
3. **Schema:** một bảng OperationalRequests; WorkTasks+3 và workspace settings+9 cột; original/proposed facts, FK Restrict, pending uniqueness, RowVersion/checks; WorkTaskReview/Rating tái sử dụng. Không duplicate tasks/renumber enum/business backfill.
4. **Quyền:** 7 mã PersonalWorkTasks163–169, DefaultEligible=false, không cấp thật; reviewer reassignment dùng Edit AND Review + Assign/source guards. Catalog workspace-4, registry endpoint-workspace-4.0, 240 declarations khớp discovery; engine giữ nguyên.
5. **Migration:** 20261205033303_AddWorkTaskOperationalRequests, SQL offline đã review; cả bốn migrations workspace chưa áp. Bốn readiness flags false. Release guard catalog vẫn chặn; cần signed extension review riêng, chưa thay package verifier/keys/locks.
6. **Build:** app/Razor/test projects 0 lỗi/0 cảnh báo. Có Release design-time build để tạo migration, không startup/seeder. ApprovalWorkflow project chỉ build.
7. **Tests:** Workspace575 + Auth130 + Scheduling83 + Attendance51 + Notification34 = **873 PASS** thuần/offline; **40 PASS browser component mock**. Workspace interceptor0 SQL connection. Node syntax/diff check qua.
8. **Chưa kiểm:** apply/SQL execution/transactions/concurrency và server HTTP/Razor UI thật, file+SQL rollback, live notification, mobile/a11y/timezone. Danh sách NOT RUN rõ trong WORKSPACE_TEST_PLAN.md; không lấy mock/build làm nghiệm thu thật.
9. **Rủi ro:** global module lock/SQL aggregates chưa đo hiệu năng; EF relationship retirement/FK constraints và two-token races cần rehearsal. Legacy invalid review data phải báo/chốt sửa riêng, không tự chọn reviewer hoặc bỏ open review. Không được bật flags khi HRM_DB thiếu schema; không dùng Down/binary cũ tự động sau dữ liệu mới.
10. **Quyết định:** D04/D05 đã chốt, không còn chờ chọn một/nhiều reviewer. Còn phê duyệt môi trường SQL/UI test, cơ chế catalog extension có ký, danh sách grant và áp migration/phát hành thực tế. D06 báo cáo nâng cao/KPI vẫn chốt ở giai đoạn tương ứng, không tự liên kết thưởng.
11. **Tiếp theo:** người dùng review GĐ4 và quyết định kiểm thử/triển khai riêng. Chưa GĐ5; không commit/push/phát hành, không restart Production hoặc Worker.

Kiểm kê SELECT trước03:12:37/sau03:58:37 UTC ngày05/12/2026: **58 migrations, 5 archived/private tasks, 3 personal groups, 1 link, 19 histories** không đổi; không shared/project cần mapping. Preflight review invalid/missing/duplicate=0; new workflow table/permissions chưa có. Đây là counts/quan hệ, không checksum toàn DB. Không có thao tác ghi HRM_DB.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Bắt đầu Giai đoạn 4 — chờ quyết định nghiệp vụ

**Giai đoạn 4 đã bắt đầu chuẩn bị, chưa hoàn thành.** Đã rà luồng status/progress/review và chỗ cần tích hợp tiếp nhận, gia hạn, chuyển giao, mở lại; đề xuất chi tiết tại [WORKSPACE_PHASE4_DESIGN.md](WORKSPACE_PHASE4_DESIGN.md). D04/D05 đang chờ người dùng chọn reviewer/approver/rules, chưa viết transition phụ thuộc quyết định này. Giữ toàn bộ mã nguồn GĐ3 đang dirty, không reset/commit.

Build nền hiện tại 0 lỗi/0 cảnh báo; 240 kiểm tra workspace cũ PASS, interceptor 0 SQL connection. Đây là baseline GĐ3, **không phải PASS nghiệm thu GĐ4**. SELECT 03:12:37 UTC ngày 05/12/2026 vẫn 58 migrations, 5 archived/private tasks, 3 personal groups, 1 link, 19 histories. Chưa tạo migration GĐ4 hoặc thay schema/quyền thật; không đụng Production/Worker/đơn từ.

---

## Báo cáo Giai đoạn 3 — mã nguồn chờ kiểm tra

**Đã triển khai mã nguồn GĐ3; chưa nghiệm thu vận hành SQL/HTTP/UI thật hoặc phát hành. Dừng trước GĐ4.** Người dùng đã yêu cầu tiếp tục GĐ3; giới hạn không ghi HRM_DB/không tạo DB test vẫn giữ nguyên.

1. **Chức năng:** modal tạo nhanh có chọn nguồn/nhóm và advanced participants/progress; Edit đầy đủ các trường hiện có với quyền theo field; panel sáu mục/fullscreen/AJAX/dirty/conflict/race protection; con nhiều cấp/average/weighted; sửa/archive checklist, sửa/ẩn bình luận, mentions đúng audience, archive file không mất tệp; chuyển nhóm/nguồn cả cây không đổi ID; bulk priority/archive/personal group tối đa100; counters chi tiết và report leaves.
2. **Files:** danh sách đầy đủ tại `artifacts/workspace-phase3-files.txt`. Chính: MyWorkController và partial Editing/Mentions; WorkTaskEditor/Operations/EditingPolicy/TreePolicy/Rollup/HistoryText; DTO/models/StatusText, module mutation filter; catalog/registry/resolver/metadata; Edit/Create/Details/task/bulk/people partials/CSS/JS; migration/designer/snapshot; Workspace policy/browser tests; 5 tài liệu workspace và guide. Không sửa engine V2, Approval Workflow, Scheduling, Attendance, Program, Worker hoặc release verifier/keys.
3. **Bảng/cột:** không bảng mới; thêm IsArchived vào WorkTaskChecklists và WorkTaskAttachments. Task/participant/group/history/file models cũ được tận dụng; enum numeric giữ nguyên.
4. **Quyền:** PersonalWorkTasks.Edit161 và MoveSpace162, DefaultEligible=false, không grant thật; Member Edit phải bật workspace flag và còn đủ V2/ACL. Catalog workspace-3 / registry endpoint-workspace-3.0, 233 declaration khớp MVC.
5. **Migration:** 20261205024857_CompleteWorkTaskEditing + SQL offline review; hai migrations GĐ1/GĐ2 cũng chưa áp. Cả ba readiness flags false. Up chỉ hai cột false default và hai metadata quyền; release guard AuthV2Permissions vẫn chặn, chưa bypass.
6. **Build:** build app/Razor/test projects, final 0 lỗi/0 cảnh báo. ApprovalWorkflow chỉ build; không chạy SQL suite. EF migration được tạo bằng design-time factory, không startup/seeder.
7. **Tests đã chạy:** Workspace240 + Authorization130 + Scheduling83 + Attendance51 + Notification34 = **538 PASS** thuần/offline, 0 SQL connection ở workspace. **29 PASS browser component mock** (Edit14/Create7/Customization8). Node syntax và diff check qua.
8. **Chưa kiểm:** SQL apply/execution/concurrency/rollback, runtime server permissions và website Razor thật, upload filesystem+SQL failure, push/inbox thực tế, responsive/a11y. Chi tiết NOT RUN trong WORKSPACE_TEST_PLAN.md; không coi mock/build là nghiệm thu SQL/UI.
9. **Rủi ro:** query aggregates/provider SQL và throughput module lock chưa được thực thi/đo; data races/EF relationship removals/commit rollback cần SQL rehearsal. Rollup bỏ qua cấu trúc legacy không an toàn, không mở child riêng tư. Source schema chưa có nên không được bật flags để thử trên HRM_DB. Layout/bộ lọc cá nhân không được ghi vào log task chung.
10. **Quyết định còn cần:** điều kiện/môi trường rehearsal SQL/UI và cơ chế catalog extension có ký, danh sách cấp quyền. Trước GĐ4 cần chốt D04 về một/nhiều reviewer/ANY/ALL/thứ tự/tự nghiệm thu/thang điểm cùng các quy tắc acceptance/extension/transfer; GĐ3 giữ workflow hiện có.
11. **Tiếp theo:** người dùng kiểm source GĐ3 và quyết định kiểm thử/triển khai riêng; chưa bắt đầu GĐ4. Không commit/push/phát hành.

Giới hạn theo lộ trình: nhãn/custom fields ở GĐ5, sao chép/mẫu/định kỳ ở GĐ6, restore checklist/file UI và thùng rác ở GĐ7, báo cáo nâng cao ở GĐ8. Không hiển thị chúng như chức năng đã hoạt động. Đổi assignee/review trực tiếp bị khóa sau khi bắt đầu; không thêm workflow mới để né giới hạn này.

SELECT trước 02:32:36 UTC và sau 03:00:13 UTC ngày05/12/2026 đều cho **58 migrations, 5 task archived/private, 3 personal groups, 1 link, 19 histories**, không project/shared group cần chuyển đổi. Không có lệnh ghi HRM_DB; kiểm đếm không thay thế checksum toàn DB. Production/ISUP Worker/đơn từ không bị triển khai hoặc thay đổi.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Báo cáo Giai đoạn 2 — mã nguồn chờ kiểm tra

**Đã triển khai phần mã nguồn GĐ2; chưa nghiệm thu SQL/HTTP/UI thật, chưa apply migration hoặc phát hành. Dừng tại GĐ2.** User yêu cầu tiếp tục GĐ2; không có quyền tạo DB test, ghi fixture HRM_DB hoặc thay Production/Worker.

1. **Chức năng:** thông tin/default view/ngày tạo/chủ sở hữu; tìm thành viên và thống kê theo quyền; cấu hình member/privacy; quản lý nhóm chung/cá nhân (rename/color/order/collapse/archive/restore/progress); kéo thả chuyển nhóm nguồn hoặc overlay cá nhân; cột/order/width/filter/view riêng; before/after logs. Private không cấp ngầm quyền cho owner/manager. TaskId không đổi. Đầy đủ task editing và export vẫn vô hiệu hóa vì thuộc giai đoạn sau.
2. **Files:** danh sách đầy đủ `artifacts/workspace-phase2-files.txt`; các nhóm chính: WorkspacesController/MyWorkController + partial Customization; models/viewmodels/EF mapping; WorkWorkspaceAccess/ConfigurationPolicy/Queries/TablePreferences; catalog/registry/resolvers/manifest; Settings/Create/Index/table partials/CSS/JS; migration/designer/snapshot; WorkspaceTests/browser fixture và 5 tài liệu này. Không sửa Program, approval, ISUP hoặc release tooling.
3. **Schema:** không thêm bảng; 19 cột trên 6 bảng, 2 check privacy. Privacy nullable bảo toàn task cũ. Settings/default/view/preferences/RowVersion cụ thể trong WORKSPACE_DATA_MIGRATION_PLAN.md.
4. **Quyền:** append Configure(159), MoveTask(160), DefaultEligible=false; không cấp quyền tài khoản thật. Catalog workspace-2, registry endpoint-workspace-2.0, 223 declaration khớp discovery.
5. **Migration:** 20261205021728_AddWorkspaceCustomization, SQL offline đã sinh và review default/constraints/additive/no business DML. GĐ1 migration vẫn chưa áp. Source SchemaReady=false và CustomizationReady=false.
6. **Build:** app/Razor và project WorkspaceTests, AuthorizationV2Tests, SchedulingTests, AttendanceTests, WorkRequestNotificationTests, ApprovalWorkflowTests: 0 lỗi/0 cảnh báo. Có bản Release build cho EF design-time; build cuối được lưu log.
7. **Tests:** Workspace155 + Authorization130 + Scheduling83 + Attendance51 + Notification34 = **453 PASS** thuần/offline; thêm **8 PASS component JavaScript trình duyệt giả lập**, không mạng/database. Node syntax/diff check qua.
8. **Chưa kiểm:** SQL apply/execution/transactions/races, server HTTP thật, UI Razor thật/visual/responsive/accessibility và fixture nghiệp vụ. ApprovalWorkflow chỉ build, không chạy suite SQL. Chi tiết ca NOT RUN trong WORKSPACE_TEST_PLAN.md.
9. **Rủi ro:** các aggregate queries mới chỉ được dịch SQL; lock toàn module chưa đo hiệu năng; migration/catalog còn bị release guard chặn; chưa được chứng minh chạy trên SQL schema mới. Component mock không kiểm auth server hoặc tích hợp Razor. Down migration không dùng tùy tiện sau khi có dữ liệu.
10. **Quyết định còn cần:** phê duyệt môi trường/điều kiện rehearsal SQL và cách kiểm giao diện thực, review cơ chế catalog extension trong package có ký và danh sách cấp quyền. Không có quyền tự apply/seed/backfill/grant để nghiệm thu.
11. **Tiếp theo:** người dùng kiểm mã nguồn GĐ2 và quyết định kiểm thử/triển khai riêng; chưa chuyển GĐ3. Không commit/push/phát hành.

SELECT trước/sau HRM_DB ngày 05/12/2026 đều cho 58 migrations; 5 task archived/private, 3 nhóm cá nhân, 1 link, 19 lịch sử, không project/shared group cần chuyển đổi. Bằng chứng `artifacts/workspace-phase2-inventory-before.txt` / `after.txt`; các số đếm không là hash toàn DB. Không có lệnh ghi HRM_DB. Bản đang chạy Production không bị thay đổi.

---

### Hồ sơ giai đoạn trước (để đối chiếu, không là trạng thái mới nhất)

## Báo cáo Giai đoạn 1 — mã nguồn chờ người dùng kiểm tra

**Đã thực hiện phần mã nguồn GĐ1; chưa nghiệm thu vận hành SQL/HTTP/UI và chưa phát hành. Dừng tại GĐ1.** Người dùng đã duyệt kiến trúc và privacy/revoke; chưa cho database test. Không có apply migration hoặc quyền thật nào được thay đổi.

### 1. Chức năng đã triển khai trong mã

| Phạm vi yêu cầu | Hiện thực |
| --- | --- |
| 1–3: workspace, membership, ba vai trò | Owner một cột bắt buộc, Manager/Member ở membership; không phụ thuộc cơ cấu, không role follower |
| 4: quyền | 10 mã append-only, không auto-grant, role và target scope bổ sung guard |
| 5–10: vòng đời | Modal create/edit, lookup nhiều người, add/remove, role, transfer, archive/restore; CSRF, active account/employee, aggregate version và audit |
| 11–12: tab | Sinh từ membership/owner, Cá nhân đầu; ghim/order theo UserId, kéo thả, cuộn/menu đầy đủ; archived qua menu readonly |
| 13–14: nhóm | WorkGroup thuộc workspace; nhóm cá nhân hiện có và bảng nối được giữ; create group, soft archive, không cascade |
| 15–18: tích hợp/Cá nhân | Một WorkTaskId, source/filter/link, tabs quan hệ/nghiệm thu, cây hiển thị không lặp; overlay cá nhân không sửa nhóm nguồn |
| 19: ba tầng | V2 + source membership/privacy + quan hệ/thao tác task; giao ngoài workspace/inactive bị chặn, mất membership không giữ quyền qua Cá nhân/URL/file/notification |
| 20: lịch sử | WorkWorkspaceHistories chứa actor/time/action/before/after, cùng transaction với lifecycle và member/group change |

UI giữ style/sidebar/layout/panel, góc phải chỉ Tạo công việc; + tab chỉ tạo workspace; Tạo nhóm cạnh List/Kanban/Lịch và cuối nhóm. Không hiện tab đơn vị/dự án/chấm công trên trang công việc; không có nút backend giả cho phần giai đoạn sau.

### 2. File thay đổi

Danh sách đầy đủ cho GĐ1 (không tính 10 tệp dirty trước lượt này) tại `artifacts/workspace-phase1-files.txt`:

- `NhatTanHRM.slnx`
- `src/NhatTanHRM.Web/Controllers/MyWorkController.cs`
- `src/NhatTanHRM.Web/Controllers/WorkManagementController.cs`
- `src/NhatTanHRM.Web/Controllers/WorkReportsController.cs`
- `src/NhatTanHRM.Web/Controllers/WorkspacesController.cs`
- `src/NhatTanHRM.Web/Data/ApplicationDbContext.Workspaces.cs`
- `src/NhatTanHRM.Web/Data/ApplicationDbContext.cs`
- `src/NhatTanHRM.Web/Data/AuthorizationV2Model.cs`
- `src/NhatTanHRM.Web/Migrations/20261204183420_AddExplicitWorkspaces.Designer.cs`
- `src/NhatTanHRM.Web/Migrations/20261204183420_AddExplicitWorkspaces.cs`
- `src/NhatTanHRM.Web/Migrations/ApplicationDbContextModelSnapshot.cs`
- `src/NhatTanHRM.Web/Models/ViewModels/WorkManagementViewModels.cs`
- `src/NhatTanHRM.Web/Models/ViewModels/WorkWorkspaceViewModels.cs`
- `src/NhatTanHRM.Web/Models/WorkManagement.cs`
- `src/NhatTanHRM.Web/Models/WorkWorkspace.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationAdministrationDisplayV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationEnforcementFilterV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointRegistryV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.Business.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.MyWork.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.Workspaces.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/endpoint-manifest.json`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/PermissionCatalogV2.cs`
- `src/NhatTanHRM.Web/Services/WorkWorkspaceAccess.cs`
- `src/NhatTanHRM.Web/Services/WorkWorkspaceMutationFilter.cs`
- `src/NhatTanHRM.Web/Views/MyWork/Create.cshtml`
- `src/NhatTanHRM.Web/Views/MyWork/Details.cshtml`
- `src/NhatTanHRM.Web/Views/MyWork/Index.cshtml`
- `src/NhatTanHRM.Web/Views/MyWork/_Calendar.cshtml`
- `src/NhatTanHRM.Web/Views/MyWork/_SharedTasks.cshtml`
- `src/NhatTanHRM.Web/Views/MyWork/_TaskRow.cshtml`
- `src/NhatTanHRM.Web/Views/WorkManagement/Index.cshtml`
- `src/NhatTanHRM.Web/Views/WorkManagement/_TaskTreeRow.cshtml`
- `src/NhatTanHRM.Web/Views/WorkReports/Index.cshtml`
- `src/NhatTanHRM.Web/Views/Workspaces/Create.cshtml`
- `src/NhatTanHRM.Web/Views/Workspaces/Settings.cshtml`
- `src/NhatTanHRM.Web/appsettings.json`
- `src/NhatTanHRM.Web/wwwroot/css/work-management.css`
- `src/NhatTanHRM.Web/wwwroot/js/work-create.js`
- `src/NhatTanHRM.Web/wwwroot/js/work-employee-search.js`
- `src/NhatTanHRM.Web/wwwroot/js/work-management.js`
- `src/NhatTanHRM.Web/wwwroot/js/workspaces.js`
- `docs/WORKSPACE_DATA_MIGRATION_PLAN.md`
- `docs/WORKSPACE_DESIGN.md`
- `docs/WORKSPACE_IMPLEMENTATION_PROGRESS.md`
- `docs/WORKSPACE_PERMISSION_MATRIX.md`
- `docs/WORKSPACE_TEST_PLAN.md`
- `tests/NhatTanHRM.Tests/Workspace/Suite.cs`
- `tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj`

Không commit/push. Các tệp push, duyệt đơn, Development và subscription đã dirty trước được giữ nguyên, không nhận vào phạm vi triển khai workspace.

### 3. Bảng/cột mới

Năm bảng WorkWorkspaces/Members/Settings/Histories/UserPreferences. WorkTasks.WorkspaceId nullable; WorkGroups.WorkspaceId/SortOrder/RowVersion; WorkPersonalGroups.RowVersion. Các FK mới Restrict, unique owner-request/member/user-tab và token đồng thời. Không đổi số enum/bảng cũ.

### 4. Quyền mới

`PersonalWorkspaces.Create` (149), `Edit` (150), `ManageMembers` (151), `ManageRoles` (152), `TransferOwnership` (153), `Archive` (154), `Restore` (155), `CreateGroup` (156), `EditGroup` (157); `Workspaces.AddMember` (158). Không có grant thật hoặc bản ghi Default mới; metadata mới DefaultEligible=false. IDs cũ 1–148 giữ nguyên. Registry 220 declaration khớp MVC discovery, không bỏ check fail-closed.

### 5. Migration

`20261204183420_AddExplicitWorkspaces`, kèm Designer và snapshot. SQL offline tại `artifacts/workspace-phase1-migration.sql`. Chỉ schema additive + 10 hàng metadata, không business DML/backfill/grant. **Chưa áp dụng**. ReleaseCoordinator hiện chặn AuthV2Permissions: cần review riêng cơ chế extension giới hạn trước phát hành, chưa sửa guard.

### 6. Build

Ứng dụng/Razor, WorkspaceTests và các project regression được build với 0 lỗi/0 cảnh báo; ApprovalWorkflowTests build được, không chạy suite SQL. Build tập trung `artifacts/workspace-phase1/build`; không dừng/khởi động host.

### 7. Kết quả kiểm thử

Workspace 82, Authorization V2 130, Scheduling 83, Attendance 51, WorkRequestNotification 34: **380 assertion thuần PASS**. Bốn script JS qua syntax check. Kiểm kê HRM_DB trước/sau vẫn 58 migrations, 5 archived tasks/3 groups/1 link/19 histories và không có shared/project cần mapping. Evidence chỉ đọc không phải fixture thử ghi.

### 8. Chưa kiểm thử

Toàn bộ SQL write/HTTP/UI thực trên schema workspace, race hai kết nối, stale form tại browser, transfer atomicity trên SQL, upload rollback/revoke push thực, migration apply/rehearsal và ApprovalWorkflow SQL end-to-end: **NOT RUN**. Không có môi trường SQL test được cho phép; không tự tạo DB hoặc dùng HRM_DB làm test.

### 9. Rủi ro/giới hạn còn lại

- SchemaReady=false: mã mới chưa hoạt động trên schema HRM_DB cũ; truy cập module công việc sẽ báo chờ triển khai/503 thay vì lỗi cột thiếu. Không bật cờ trước migration và rollout guard đồng bộ các host. Production hiện hữu không bị sửa/restart.
- Các behavior đã có mã nhưng chưa được nghiệm thu SQL/browser; UI mới chưa xác minh responsive/drag-drop/modal thực. Không báo hoàn thành vận hành chỉ vì build/predicate pass.
- Khóa ghi toàn module có thể giảm throughput; chưa đo trên SQL. Chưa có ngoại lệ quản trị Private; owner nghỉ việc cần quy trình bàn giao riêng được duyệt.
- Loại member có trách nhiệm bị chặn; **workflow đề xuất/chấp nhận chuyển giao chưa triển khai** (GĐ4), không có nút giả hoặc lệnh bỏ qua để loại được.
- Restricted privacy, chỉnh cấu hình quyền/trạng thái/field nâng cao, edit task đầy đủ, định kỳ, báo cáo/Excel mới chưa triển khai; không chuyển GĐ2.
- Release allowlist chặn metadata mới; bản này chưa phải package deployable qua cơ chế hiện hành nếu chưa có review extension riêng. Không bypass signature/guard hoặc dùng receipt cũ.

### 10. Quyết định còn cần thiết

Privacy/thu hồi/quyền riêng đã được người dùng xác nhận và hiện thực. Chưa có quyền cho database test hoặc Apply/Restart/Release; giữ nguyên quyết định đó. Những chính sách nhiều reviewer, gia hạn/chuyển giao, công thức báo cáo thuộc giai đoạn sau vẫn chưa được quyết định, không tự mở rộng ở GĐ1.

### 11. Tiếp theo

Dừng để người dùng kiểm tra mã/migration/tài liệu GĐ1. Không chuyển GĐ2. Khi người dùng cho phép nghiệm thu schema mới hoặc triển khai thì làm đúng cổng trong phương án migration, không tự thực hiện.

---

## Hồ sơ Giai đoạn 0 — giữ để đối chiếu lịch sử

Ngày: 05/12/2026. Git HEAD kiểm kê: `559f315`, working tree đã có thay đổi từ các nhiệm vụ trước. **Chỉ Giai đoạn 0 đã thực hiện; Giai đoạn 1–8 chưa bắt đầu.** Các tài liệu là đề xuất, chưa phải tính năng được phát hành.

## 1. Báo cáo Giai đoạn 0 theo 11 mục

### 1. Chức năng/công việc đã hoàn thành

- Đọc module Models/ViewModels, ba controller, services/guard, Razor, ba script và CSS; đối chiếu EF mapping/migrations/snapshot, Authorization V2, notification/push, test thuần và test fixture SQL liên quan.
- Đối chiếu `WORK_MANAGEMENT_GUIDE.md`: phân biệt đoạn lịch sử đã lỗi thời với code/runtime thật, không coi model có sẵn là backend đã hoàn thiện.
- Kiểm kê HRM_DB bằng SELECT, không chạy app/seeder/migration. Ghi schema/FK, 14 bảng nghiệp vụ, 58 migrations và 21 quyền V2 liên quan ở dạng aggregate.
- Lập kiến trúc sử dụng lại WorkTask/WorkGroup/WorkPersonalGroup và bảng nối; không tạo bản sao task, không dựa branch/department để tạo workspace.
- Tích hợp toàn bộ 10 yêu cầu Cá nhân: tổng hợp các nguồn theo quan hệ trực tiếp, cùng Id, dữ liệu đồng nhất, nguồn/filter/link, nhóm cá nhân độc lập, distinct và thu hồi quyền nguồn.
- Đề xuất schema additive, ma trận ba tầng quyền, migration/mapping tách biệt, danh sách test và các quyết định phải được duyệt.

### 2. Tệp thay đổi trong Giai đoạn 0

Chỉ thêm năm tài liệu:

1. [WORKSPACE_DESIGN.md](WORKSPACE_DESIGN.md)
2. [WORKSPACE_IMPLEMENTATION_PROGRESS.md](WORKSPACE_IMPLEMENTATION_PROGRESS.md)
3. [WORKSPACE_PERMISSION_MATRIX.md](WORKSPACE_PERMISSION_MATRIX.md)
4. [WORKSPACE_DATA_MIGRATION_PLAN.md](WORKSPACE_DATA_MIGRATION_PLAN.md)
5. [WORKSPACE_TEST_PLAN.md](WORKSPACE_TEST_PLAN.md)

Evidence nằm dưới `artifacts/`: `workspace-phase0-inventory.sql/.txt`, `workspace-phase0-build.txt`, `workspace-phase0-authorization-tests.txt`, `workspace-phase0-scheduling-build.txt`, `workspace-phase0-scheduling-tests.txt`; build tập trung ở `artifacts/workspace-phase0/build`. Đây là đầu ra kiểm tra, không package production. Không commit/push. Những tệp dirty về duyệt đơn, push, Development và subscription đã có trước được giữ nguyên, không tính là thay đổi của Giai đoạn 0.

### 3. Model và bảng dữ liệu bổ sung

**Chưa thêm model hoặc bảng thực tế.** Thiết kế đề xuất sáu cấu trúc nền tảng WorkWorkspaces, WorkWorkspaceMembers, WorkWorkspaceSettings, WorkWorkspaceHistory, WorkWorkspaceUserPreferences và các cột WorkspaceId trên WorkTask/WorkGroup (năm bảng mới, một nhóm thay đổi cột). Các bảng nâng cao chỉ theo giai đoạn đã mô tả; giữ 14 entity cũ.

### 4. Quyền mới

**Chưa thêm/cấp quyền thực tế.** Đề xuất PersonalWorkspaces.* cho tham gia/tạo/quản trị workspace, Workspaces.AddMember cho lookup/thêm theo scope, các quyền task/config/report khi endpoint thật được triển khai. Append catalog để giữ ID cũ, không grant tự động từ SharedCreate hoặc role Admin. Chi tiết category/dependency/role ở ma trận quyền.

### 5. Migration đã tạo

**Không có migration mới ở Giai đoạn 0.** Đã liệt kê các migration nguồn dự kiến, ràng buộc và điều kiện áp dụng; không thay migration cũ hoặc snapshot. HRM_DB đọc được 58 migrations, cuối AllowSystemWorkflowReassignment.

### 6. Kết quả build

Build ứng dụng thông qua hai project AuthorizationV2Tests và SchedulingTests: đều **0 lỗi, 0 cảnh báo**. Dùng một artifacts path; không khởi động Program web hoặc SQL fixture.

### 7. Kết quả kiểm thử

- AuthorizationV2Tests: **130 checks PASS**, gồm precedence/deny/scopes, model/snapshot và sinh SQL offline; chương trình xác nhận không mở kết nối database.
- SchedulingTests: **83 checks PASS**, gồm bảo vệ xóa cá nhân chỉ creator và kiểm scope quản lý công việc, cùng baseline lịch hiện có.
- SQL inventory: xác nhận 5 task đều archived/private, 3 nhóm cá nhân, 1 link và 19 history. Không có project/member/shared group/shared task/file/review/comment/checklist. Các anomaly đã truy vấn đều 0.
- Rà soát nguồn xác nhận chưa có workspace/member độc lập; không coi các test baseline là nghiệm thu kiến trúc mới.

### 8. Kiểm thử chưa thực hiện

Chưa chạy integration SQL có ghi, fixture HTTP Phase4/9, UI browser, workflow đơn từ SQL, migration apply/rollback, file upload thật, race đa kết nối hoặc worker định kỳ. Chưa có code workspace mới để kiểm nghiệp vụ. Không tạo database test/restore-copy hoặc ghi dữ liệu công việc trên HRM_DB.

### 9. Lỗi và rủi ro còn tồn tại

Danh sách chi tiết tại mục 2 thiết kế: CSS sinh cột Người giao trùng; nút OnHold/chuỗi literal Razor; cập nhật thiếu client RowVersion; query root-only, count con/group và report chưa đồng nhất quyền; tạo nhiều SaveChanges thiếu idempotency; thiếu service tính tiến độ cha và workflow tiếp nhận/gia hạn/chuyển giao; reopen chưa reset CompletedAt. Đây là phát hiện nguồn và giới hạn đã kiểm tra tĩnh, chưa báo đã sửa hoặc xác nhận mọi lỗi qua UI.

Rủi ro chuyển đổi chính: privacy và scope xuyên cơ sở chưa chốt; guard task hiện phân tán; rollback về binary cũ sau khi có membership mới có thể lộ dữ liệu; không có phê duyệt SQL test nên chưa thể nghiệm thu giai đoạn nền tảng. Các số liệu HRM_DB là thời điểm đọc, không phải bảo đảm dữ liệu sẽ giữ nguyên tới ngày triển khai.

### 10. Quyết định cần xác nhận

Các mục D01–D08 ở thiết kế. Cần ưu tiên:

- Ai được xem Private; đề xuất chỉ người liên quan được chỉ định và còn membership, không mặc định mọi quản lý/SuperAdmin.
- Mất membership mất quyền task nguồn chung ở mọi nơi, kể cả Cá nhân; archive workspace là read-only cho thành viên qua danh sách lưu trữ.
- Cách cấp quyền tạo/quản trị/thêm thành viên và scope xuyên cơ sở; không tự copy quyền cũ.
- Duyệt giữ nguyên dữ liệu archived/cá nhân hiện có, không tạo workspace từ tổ chức hoặc project.
- Phương án môi trường SQL integration có ghi (một DB test được duyệt, có vòng đời), tách khỏi HRM_DB.

Nhiều reviewer, tự nghiệm thu, người duyệt gia hạn/chuyển giao, quy tắc bắt buộc và công thức báo cáo cần chốt trước giai đoạn tương ứng. Không tự quyết thay người dùng.

### 11. Công việc tiếp theo

**Dừng để người dùng duyệt thiết kế.** Chỉ sau khi duyệt mới bắt đầu Giai đoạn 1; mọi apply migration, grant/mapping dữ liệu thật, restart hoặc phát hành vẫn cần phê duyệt riêng.

## 2. Kế hoạch triển khai từng giai đoạn sau khi được duyệt

| Giai đoạn | Thứ tự triển khai cụ thể | Tệp/phạm vi dự kiến | Cổng kiểm thử trước bước tiếp |
| --- | --- | --- | --- |
| 1A | Chốt D01–D03, bổ sung entity/map/FK/index + migration nguồn additive | Models workspace riêng, ApplicationDbContext phần module, Migrations/snapshot | Model/snapshot, SQL script review, không DML thật |
| 1B | Access/query service thống nhất, membership owner/manager/member, catalog append, registry endpoints | Services WorkWorkspaceAccess/WorkTaskQuery/WorkWorkspaceService, resolver MyWork/Business, manifest/display | Unit quyền + SQL/HTTP trên DB được duyệt; chặn IDOR/self-promotion/race |
| 1C | Lifecycle create/edit/member/transfer/archive/restore, audit và idempotency | Workspace controller/ViewModels + modal giữ style hiện có | Đúng 1 owner, inactive/duplicate, revoke, không xóa task |
| 1D | Cá nhân tổng hợp, source/filter, personal group overlay, shared tabs ghim/thứ tự và overflow | MyWorkController/ViewModels, Index/partials, JS hiện có | PERS-01–14, scope/count/dedup và đồng nhất command |
| 1E | Preflight/mapping được duyệt rồi gỡ tab đơn vị/project/chấm công khỏi module | Các view module và resolver legacy tương ứng; giữ bảng cũ/sidebar chấm công | Bảo toàn ID/baseline và không lộ task sau cutover |
| 2 | Settings A–D theo khả năng đã có, privacy, groups archive/restore, cấu hình cột/tab, log config | Settings model/view/command, WorkGroup và preference, CSS/JS module | Privacy mọi kênh, không nâng quyền, source/personal overlay, test responsive |
| 3 | Atomic command cho quick/full edit, participant, version, panel/checklist/comment/file, bulk và child progress | MyWork CRUD/command services, model token, panel/tab/row/js | RowVersion stale/race, lỗi file/transaction, cây/cycle/nguồn, bulk guard |
| 4 | Acceptance → review/rework → extension/transfer/reopen, snapshot rules và log | Task state service và request entity/migration | State machine + SQL concurrency; 100% không bypass nghiệm thu |
| 5 | Status/priority metadata, labels, field typed/version, dependency, Kanban/calendar | Metadata entities/services/queries/settings + views | Không phá enum, giữ value, không cycle, không bỏ filter/ACL |
| 6 | Version template/copy rồi recurring schedule/occurrence và worker riêng | Template/recurrence services/models, Program registration giới hạn | Một occurrence/task dù restart/2 host; Dev không chạy writer, không đụng ISUP |
| 7 | Event notification/preferences/reminder, tài liệu chung, thùng rác/restore và audit | Adapter dùng notification hiện có; private file store; archive/restore | Dedup, không spam/leak, revoke ở lúc gửi/đọc, restore không mở ACL cũ |
| 8 | Tổng quan/drilldown/workload/quality/Excel dựa trên AllowedTasks | WorkReports/query/ClosedXML/view mở rộng | Đối chiếu metric bằng tập Id, không cộng trùng cha/con, scope export, formula injection |

Mỗi bước kiểm thử trước khi chuyển bước; mỗi giai đoạn cập nhật 11 mục như trên. Giai đoạn 1 không được nhảy qua privacy tối thiểu hoặc revoke để “ra tab trước”. Không hiện nút/tính năng nâng cao chưa có backend. Không chạy lại build/suite liên tục khi không có thay đổi hoặc phát hiện mới cần kiểm chứng.

## 3. Ràng buộc tích hợp cần giữ khi viết mã sau này

- Registry hiện `endpoint-9.0`, manifest có **207 declaration** và loader kiểm count cố định; thêm endpoint phải cập nhật manifest/version/count và test discovery/coverage tương ứng. Không bỏ kiểm count/fail-closed để route mới chạy được.
- Catalog ID hiện sinh theo thứ tự; chỉ append cuối. Dependency không trộn category; yêu cầu management target và personal action được AND bằng resolver/evaluator, giữ engine.
- Global scope EF đang có đường riêng cho MyWork và WorkManagement/Reports. Chính sách nguồn phải hợp nhất ở service riêng, không tắt global scope cho cả ứng dụng hoặc vô hiệu write guard.
- Audit tự động hiện chỉ sáu entity nhân sự; WorkTaskHistory và workspace history phải được ghi tường minh trong cùng transaction, không giả định SaveChanges tự audit workspace.
- NotificationInbox kiểm destination qua resolver; cập nhật guard dùng chung tại destination để header/open/push cùng thu hồi quyền, không sửa nghiệp vụ duyệt đơn để dùng chung workspace.
- Source/package hash và receipt của Production không áp dụng cho binary mới; phát hành tương lai cần quy trình ký/xác minh hiện có, không thay khóa hoặc bỏ kiểm tra. Không restart Production trong nhiệm vụ Giai đoạn 0.
