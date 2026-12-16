# Bàn giao Codex — Giai đoạn 8 hoàn tất nguồn

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Cập nhật 05/12/2026. Người dùng đã xác nhận nguồn GĐ7 và giao GĐ8; D06 đã được đồng ý trong phiên. **Dừng sau GĐ8 để người dùng xác nhận. Không tự kích hoạt module hoặc sang giai đoạn khác.**

## Tiếp tục từ đây

Repo C:\Users\hoang\source\repos\NhatTanHRM, PowerShell/.NET10. Đọc AGENTS.md, [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md), [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md), ma trận quyền/migration/test plan và handoff GĐ7/GĐ4 nếu cần lịch sử. GĐ0–3 nằm trong lịch sử các docs chung; GĐ4–8 có thiết kế riêng. Có thay đổi Phase7 docs/browser chưa commit từ trước GĐ8; giữ tất cả, không reset/clean/checkout đè.

Người dùng yêu cầu tự động chạy trong phạm vi đã giao, không hỏi lại quyền thực thi thường lệ. **Vẫn cấm** kết nối/ghi HRM_DB, tạo/copy DB test, apply/seed/grant/backfill/cleanup, chạy host/seeder, bật readiness/worker, deploy/restart Production/ISUP, commit/push/merge. Không chạy SQL/HTTP suites có tạo/ghi DB. F5 DefaultConnection, signed release guard/verifier/keys/locks giữ nguyên. Không spawn agent nếu chưa được yêu cầu rõ.

## Tổng trạng thái Phase0–8

| Phase | Kết quả nguồn |
| --- | --- |
| 0 | Kiểm kê/thiết kế/ma trận quyền/lộ trình và cổng bảo toàn; số liệu DB trong lịch sử chưa tái kiểm |
| 1 | Workspace explicit, owner/membership, V2/source/task ACL, Cá nhân tổng hợp cùng TaskId, transaction/token |
| 2 | Tùy chỉnh, capabilities, privacy, nhóm, preferences và thu hồi quyền |
| 3 | Create/Edit/panel, cây/rollup, comments/checklist/files, bulk và move cùng TaskId |
| 4 | Acceptance, một reviewer/no-self/rating1–5, extension/transfer/reopen, workflow snapshots |
| 5 | Metadata11 kiểu, labels/status/priority, dependency/cycle, Kanban/lịch |
| 6 | Copy/tree/templates immutable versions, recurrence/DST/catch-up/idempotence/audit, worker opt-in |
| 7 | Trash/restore, documents private, preferences/notices/reminder opt-in; người dùng xác nhận hoàn tất nguồn |
| 8 | Personal/workspace overview, reports/workload/progress/status/priority/deadlines/duration/review quality, filters/Excel/drilldown; hoàn tất nguồn và offline |

GĐ1–8 chưa nghiệm thu vận hành SQL/HTTP/Razor thật hoặc phát hành. Build/model/mocks không chứng minh vận hành. GĐ8 không có KPI/thưởng/lương hoặc báo cáo kho dữ liệu mới.

## Mã nguồn GĐ8

- WorkReportsController được mở rộng, Index + Export GET; modes personal/workspace/management. WorkReports/Index giữ CSS wm-*, bảng/card/filter, links drilldown/paging; JS work-reports.js kiểm ngày và chặn export filter cũ. MyWork chỉ thêm link có quyền/readiness/capability.
- WorkspaceReportModels, WorkspaceReportQuery, WorkspaceReportExcel. Task root duy nhất, OR/EXISTS cho quan hệ, SQL COUNT/AVG/GROUP BY theo ID; không JOIN nhân bản hoặc N+1 theo dòng. Leaf trong authorized base trước filters; parent/private child không rò cấu trúc.
- D06: tổng distinct ID; workload/progress/duration theo authorized leaves; đúng hạn CompletedAt UTC+7 so với CompletedDueAt VN; missing snapshot=unknown, không backfill; reopen bỏ completion hiện hành; duration CreatedAtUtc→CompletedAt bằng SQL DATEDIFF(minute), thời gian lịch không phải giờ công. Nghiệm thu đếm mọi lượt của task trong tập filter, điểm accepted hợp lệ1–5; drilldown task có thể ít hơn lượt.
- Filter ngày VN theo created/due/completed, employee assignee, nhóm nguồn, status, priority, workspace và leavesOnly. Group employee/group/workspace/status/priority; nhóm cá nhân overlay không tạo bản sao/số đếm. Page25, dropdown200 có cảnh báo/fallback giữ lựa chọn, Excel cap10000 từ chối vượt, không truncate rows. AsOf giữ cửa sổ hạn24h, không giữ ACL cũ.
- Report172, Export173 thuộc PersonalWorkTasks; WorkReports.Export174 thuộc Management. Report172 phụ thuộc View132, Export173 phụ thuộc View132+Report172; Export174 phụ thuộc WorkReports.View105. DefaultEligible=false, không grant. Catalog workspace-8; registry endpoint-workspace-8.0/**263 declarations**.
- Resolver chọn đúng đường quyền; controller lặp kiểm và giao scopes/capabilities/current ACL. Personal self-path không bị HR query filters cắt sai nhờ scope suspension trong action; management áp ScopeSnapshotV2.Predicate chính thức. Export mixed denied source/scope bị từ chối toàn bộ. Excel text không FormulaA1/hyperlink/external refs; workbook reopened trong tests.
- MembersCanExport hiện được cấu hình ở Settings và AND Report capability/V2, không cấp quyền thật. ReportingReady là gate riêng của report, không thay7 gates của module/writer cũ.

## Migration nguồn chờ (chưa apply)

| Migration | Phase |
| --- | --- |
| 20261204183420_AddExplicitWorkspaces | 1 |
| 20261205021728_AddWorkspaceCustomization | 2 |
| 20261205024857_CompleteWorkTaskEditing | 3 |
| 20261205033303_AddWorkTaskOperationalRequests | 4 |
| 20261205044945_AddWorkspaceTaskMetadata | 5 |
| 20261205055059_AddWorkTemplatesAndRecurrence | 6 |
| 20261205060557_AddWorkRepeatingAudit | 6 |
| 20261205064814_AddWorkCollaboration | 7 |
| 20261205072202_AddWorkspaceReports | 8 |

GĐ8 chỉ3 permission metadata +4 dependency rows, không bảng/cột/index nghiệp vụ hoặc grant. Designer/snapshot khớp model; SQL artifacts/workspace-phase8/migration.sql sinh qua IMigrator offline, chưa chạy. Pending list dựa source/bàn giao; không truy vấn HRM_DB. Lần SELECT lịch sử GĐ4:58 migrations, latest AllowSystemWorkflowReassignment; không coi là trạng thái DB hiện tại.

Giữ8 flags **false**: SchemaReady, CustomizationReady, TaskEditingReady, WorkflowReady, MetadataReady, RepeatingReady, CollaborationReady, ReportingReady. WorkRecurring.Enabled=false, WorkReminders.Enabled=false. Không dùng ef migrations remove hoặc database update để “kiểm tra”, vì có thể nối DB. ReleaseCoordinator vẫn chặn AuthV2Permissions/metadata cần signed extension review; không bypass/Down/drop/binary rollback mù.

## Kiểm chứng cuối

- Build **toàn solution** gồm app/Razor, Release CLI, ISUP Worker và các test projects:0 lỗi/0 cảnh báo. Các regression project ngoài solution cũng build0/0.
- Workspace **1781 PASS**, interceptor0 SQL connections; Authorization130 + Scheduling83 + Attendance51 + WorkRequestNotification34 → **2079 PASS offline**. ApprovalWorkflow chỉ build; Authorization SQL/Phase9 projects chỉ build trong solution.
- Browser8 fixtures: workflow11/edit14/create7/customization8/metadata11/repeating18/collaboration17/reports10 → **96 PASS**, JS thật/HTML mock, network bị intercept. Node syntax và git diff --check qua.
- Tests mới: SQL translation aggregates/groups/paging/metric/reviews; source/membership/privacy/revoke/hidden child; distinct relations/same-name IDs; time boundaries/deadline snapshot/missing/reopen; correct date VN; scoped department pair; export capabilities/deny dependencies/readiness; Excel malicious text/no formulas/hyperlinks; migration-only metadata/default=false/release guard. DateDiff intrinsic được thay duy nhất bằng managed equivalent để chạy projection thật trong LINQ-to-objects, không giả là SQL execution.
- Artifacts/workspace-phase8: build/tests/browser logs, SQL queries và migration, report-fixture.xlsx, files/diff/inventory/docs-read. Tools/workspace-phase8/Invoke-OfflineChecks.ps1 và check_browser.py tái chạy offline. integrate.py **đã chạy**, không chạy lại mù. Python Playwright artifacts/tools/python-playwright, Edge channel msedge. Không khởi động web host để test.

## Chưa nghiệm thu thực tế và giới hạn

SQL query execution/performance/actual plans, rowversion/concurrency/transaction/lease/crash/two-host races/FK/apply/rollback, HTTP auth/CSRF/IDOR/XSS thật, Razor/responsive/a11y runtime, notification/inbox/live push, file+SQL rollback vẫn **NOT RUN**. Không dùng PASS offline để đổi các mục này.

Các báo cáo dùng nhiều SELECT hiện hành, không snapshot transaction toàn trang; dữ liệu thay đổi đồng thời có thể làm counts/list không hoàn toàn khớp cùng một thời điểm. Mốc AsOf chỉ cố định phân loại hạn. SQL source/leaf predicates có correlated EXISTS/OUTER APPLY, chưa profiling trên dữ liệu thật; chưa thêm index khi chưa đo. Personal/common report vẫn bị MembersCanViewReports của nguồn giới hạn. Excel nguồn archived bị từ chối; text cell dài hơn32767 rút ngắn theo giới hạn Excel. Các cap GĐ6/GĐ7 giữ nguyên, không mở rộng ở GĐ8.

Chưa kiểm quyền thực tế admin/hoang2103. Module vẫn chưa bật; không hứa quyền mới đã cấp hoặc có thể sử dụng sau F5. Người dùng sẽ xác nhận kết quả GĐ8 trước bước tiếp theo.
