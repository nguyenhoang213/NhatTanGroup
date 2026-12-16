> Cập nhật 05/12/2026: GĐ5–GĐ6 đã có mã nguồn; GĐ7 đang làm dở. Đọc [bàn giao GĐ7](CODEX_HANDOFF_WORKSPACE_PHASE7.md) trước khi tiếp tục. Nội dung GĐ4 bên dưới là lịch sử.

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Checkpoint hiện hành đã tới GĐ8 nguồn/offline: [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Nội dung GĐ4/GĐ7 phía dưới là lịch sử, không thay thế trạng thái mới.

# Bàn giao Codex — module công việc sau Giai đoạn 4

Cập nhật: 05/12/2026. Yêu cầu cuối của người dùng: **“bàn giao lại cho codex sau đi”**. Không phải yêu cầu triển khai Giai đoạn 5 hoặc phát hành.

## 1. Trạng thái tiếp tục

- Repo: `C:\Users\hoang\source\repos\NhatTanHRM`; PowerShell; đọc `AGENTS.md` và các yêu cầu người dùng trước khi sửa.
- Kiểm tra Git tại lúc bàn giao: branch `main`, HEAD `13c05f2` — `Complete Authorization V2 and Phase 9 production cleanup`. **Có 72 path dirty/untracked trước khi thêm tài liệu này**. Không dùng HEAD cũ trong hội thoại để reset.
- GĐ1–GĐ4 đã triển khai **mã nguồn**, chưa nghiệm thu SQL/HTTP/UI Razor thật, chưa phát hành. GĐ3 và GĐ4 còn nhiều thay đổi chưa commit; không reset/clean/checkout đè hoặc bỏ untracked files.
- Người dùng đã được báo kết quả GĐ4, dừng trước GĐ5. Chờ yêu cầu tiếp theo; không tự sang GĐ5, commit, push, merge hoặc deploy.
- GĐ4 không còn chờ D04/D05: người dùng đã trả lời **“chọn cả 3 đề xuất”**. Các mục “đang chờ” ở phần lịch sử tài liệu đã cũ; đọc phần đầu mới nhất.

## 2. Giới hạn bắt buộc còn hiệu lực

- Development/F5 dùng `DefaultConnection` trực tiếp tới Hoang/HRM_DB; không ép DevelopmentConnection/package ký cho F5. Localhost Development HTTPS7190/HTTP5058; Production7189/5057. Giữ cookie Development tách Production, nền/push theo cấu hình hiện có; không tự bật lại.
- **Không apply migration, database update, seed, cleanup, backfill, xóa bảng/dữ liệu hoặc thay quyền tài khoản thật. Không tạo/copy database test/thay thế. Không chạy SQL tests ghi nghiệp vụ lên HRM_DB.** Có thể tạo migration và sinh SQL offline khi nhiệm vụ cho phép.
- Không startup host chỉ để test vì có thể kích seeder. Dùng unit/model/SQL generation/browser fixture không network/database.
- Không thay/dừng ISUP Worker. Không sửa module đơn từ/Approval Workflow hoặc module nhân sự khác để chữa module công việc.
- Giữ UI/sidebar/layout/màu/panel hiện có; tận dụng code, không dựng lại module hoặc Authorization V2.
- Không restart Production/phát hành; giữ verifier/package signature/keys/locks. Dừng Debug trước triển khai nếu sau này được yêu cầu triển khai.
- Không tự phục hồi cảnh báo dữ liệu thật trên giao diện; người dùng đã yêu cầu bỏ.
- Không spawn agent trừ khi người dùng hoặc hướng dẫn áp dụng yêu cầu rõ. Không cần plugin/skill ngoài cho công việc repo hiện tại.

Thông tin Production cũ để nhận diện, **chưa tái kiểm trong GĐ3/GĐ4**: package `2026.12.04.2`, binary-only, release folder `C:\Users\hoang\AppData\Local\NhatTanHRM\Releases\2026.12.04.2`, hash `5E48A34A18A074F0FBAD2F4A5A07B38576A1E8D625BD7F93589DD6BF3668376E`. Không dùng PID cũ; phải đọc lại nếu cần. Code workspace mới chưa được triển khai vào package đó.

## 3. Các quyết định đã chốt

- Cá nhân là query tổng hợp các task trực tiếp liên quan từ mọi nguồn; **cùng WorkTaskId**, không copy. WorkPersonalGroupTask là overlay riêng, không đổi WorkGroup nguồn. Mất membership thu hồi cả Cá nhân/URL/file/search/report/notification.
- Public: member đủ quyền; Restricted: người liên quan + owner/manager; Private: chỉ người được chỉ định còn đủ quyền/membership. Owner/manager/SuperAdmin không tự có quyền nội dung Private.
- Loại member phải xử lý trách nhiệm assignee/reviewer chưa kết thúc trước. Không suy workspace/membership từ phòng ban hoặc chi nhánh.
- Một reviewer, không assignee tự nghiệm thu, đánh giá1–5 sao khi chấp nhận; rework có nhận xét và quay InProgress.
- Request gia hạn do assignee; chuyển giao do assignee hoặc organizer đủ quyền (để xử lý người nghỉ việc); reopen do creator/assignee/organizer. Shared: creator/owner/manager đủ quyền quyết định, **khác requester**. Personal: creator được tự quản request của task mình tạo; không có ngoại lệ tự nghiệm thu.
- Defaults acceptance/review off; checklist/con/result/cancel reason/reopen on; deadline/description off. Defaults mới chỉ lấy khi tạo, không áp lại lên task cũ.
- Snapshot completion rules, 100% không tự Completed; trạng thái/progress/Kanban/bulk không đi vòng qua acceptance/review/reopen.

## 4. Code hiện tại cần hiểu

- `WorkWorkspaceAccess`: membership/ReadPredicate/Personal/Writable/Reportable; source ACL dùng trước paging/count. Task Privacy nullable giữ fallback Visibility cũ.
- `WorkWorkspaceConfigurationPolicy`: flags member +9 defaults quy trình; From/Apply hiện copy mọi bool trùng tên giữa settings/DTO. Không bật Export chưa triển khai.
- `WorkTaskEditor` + partial Operations/Workflow/WorkflowGuards/Reviewer: Edit theo field, target/module/Assign scope, tree/source move/bulk, validation reviewer, pending-request guards, reassign reviewer có reason/audit.
- `WorkTaskEditingPolicy`, `WorkTaskTreePolicy`: logic thuần, tree8 tầng/1.000 task, privacy-safe progress audience.
- `WorkTaskRollup`: derived progress dưới lên trong request transaction, không đổi Status; bỏ parent pending review/closed và child audience không an toàn.
- `WorkTaskWorkflowPolicy`: snapshot/legacy rules, acceptance, transition, completion, approver/self exception, requests/staleness, approved fact mutations, reviewer/structure/review-record guards.
- `WorkTaskWorkflowService`: accept/resend/request/approve/reject/withdraw + recipient checks/notifications; giữ deadline/assignee cho tới khi duyệt. Dùng cả task và request RowVersion.
- `WorkTaskOperationalRequest`: một bảng cho Extension/Transfer/Reopen, một Pending/task, original/proposed facts, requester/decision audit, RowVersion. FK Restrict và checks payload/status.
- `WorkTaskReview` cũ được giữ; Rating dùng lại. Không tạo lại ApprovalInstance/engine đơn từ. Reviewer reassignment giữ pending submission, retire các active participant Reviewer cũ của task bằng command có audit, không cleanup DB hàng loạt.
- `WorkWorkspaceMutationFilter`: Serializable + application lock `QuanLyNhanSu.Workspaces.Mutations`; bump task version khi thay detail/**operational request**, rollback cùng transaction. Upload rollback chỉ dọn file **mới của chính request**.
- Resolver MyWork/Workflow/WorkTaskEditing/Workspaces nối vào engine hiện có. ChangeStatus resolver và controller dùng chung policy, không giữ bảng transition cũ thứ hai.
- MyWorkController partial Editing/Mentions/Workflow; `_Workflow.cshtml` trong panel Tổng quan, six sections/fullscreen/draft/conflict/race protection. Task lookup/reviewer lookup dùng IDs trong option, nhãn tên/mã; không nhập ID kỹ thuật trên UI.
- `work-management.js`, `work-task-editing.js`, `work-create.js`, `workspace-customization.js`: delegation/AJAX, freeze controls sau khi chụp FormData, giữ draft khi lỗi, quality selector/Kanban prompt, loại direct reopen. Không thay sidebar/layout.

Giới hạn chủ động: không tạo child/sửa checklist ở PendingReview/Completed/Cancelled; cần return/reopen trước. Không archive/move tổ chức với request mở; không vô hiệu nghiệm thu mandatory bằng Edit. Transfer không trùng reviewer, giữ progress/result/files/comments/checklist/history/ID, reset acceptance người mới nếu snapshot yêu cầu.

## 5. Database và migrations chưa áp

SELECT cuối `2026-12-05 03:58:37 UTC`: **HRM_DB58 migrations**, latest `20261204081048_AllowSystemWorkflowReassignment`; **5 task archived/private, 3 personal groups, 1 link, 19 histories**. Project/shared group0; task reviews/checklists/comments/attachments/participants0. Không có write HRM_DB trong các lượt workspace.

Preflight SELECT03:58:36 UTC: invalid legacy Rating=0; active missing/self reviewer=0; duplicate open review groups=0; PendingReview không đúng1 open review=0; quyền163–169 đã áp=0; bảng OperationalRequests chưa tồn tại. Đây là counts/quan hệ, không checksum toàn DB; phải kiểm lại dữ liệu phát sinh trước deploy.

| Migration nguồn pending | Nội dung chính |
| --- | --- |
| `20261204183420_AddExplicitWorkspaces` | 5 bảng workspace, nguồn task/group, concurrency/idempotency, permissions149–158 |
| `20261205021728_AddWorkspaceCustomization` | defaults/privacy/capabilities/prefs/group collapse, permissions159–160 |
| `20261205024857_CompleteWorkTaskEditing` | checklist/attachment IsArchived, permissions161–162 |
| `20261205033303_AddWorkTaskOperationalRequests` | 1 bảng requests, WorkTasks+3/settings+9 cột, constraints, permissions163–169 |

`appsettings.json` đã kiểm tại bàn giao: **SchemaReady=false, CustomizationReady=false, TaskEditingReady=false, WorkflowReady=false**. Không bật để né thiếu schema; workspace nguồn mới trả503 trước query các cột mới.

Catalog `workspace-4`, registry `endpoint-workspace-4.0`, **240 declarations** khớp discovery. 7 quyền GĐ4: Accept163, RequestExtension164, DecideExtension165, RequestTransfer166, DecideTransfer167, RequestReopen168, DecideReopen169. Tất cả mới explicit-only/DefaultEligible=false. ReassignReviewer dùng Edit AND Review + Assign/source checks, không có grant tự động.

**ReleaseCoordinator.MigrationManifest vẫn chặn AuthV2Permissions**. Tất cả migrations catalog mới cần review cơ chế signed extension giới hạn IDs149–169/default=false trước phát hành. Không sửa/bypass guard hoặc chạy SQL thủ công; source approval không là approval áp DB. Không dùng Down/drop/binary cũ để rollback mù sau khi có dữ liệu mới.

## 6. Kiểm chứng đã làm và chưa làm

- Build cuối app/Razor/Workspace:0 lỗi,0 cảnh báo; các project regression dưới đây cũng0/0. ApprovalWorkflow **build only**, không chạy suite tạo/ghi SQL.
- Workspace **575 PASS**, interceptor0 SQL connection; AuthV2 **130**, Scheduling **83**, Attendance **51**, WorkRequestNotification **34** → **873 PASS thuần/offline**.
- Browser fixtures Edge headless, HTML giả lập + JS thật + fetch mock/chặn network: Workflow11, Edit14, Create7, Customization8 → **40 PASS**. Không gọi đây là nghiệm thu website thật hoặc authorization server/SQL.
- SQL migration sinh offline, snapshot/runtime khớp, no business DML/role-user grants, protected release guard vẫn được test. Node syntax/diff check qua.
- **NOT RUN:** apply/rollback SQL, transaction/rowversion races/FK relationship retirement/query execution/performance, server HTTP auth/CSRF/IDOR/XSS thật, live inbox/push, file+SQL rollback, responsive/a11y/timezone Razor thật. Không đánh dấu PASS từ build/mock.
- Legacy review sai/missing/duplicate/self-review hoặc Rating ngoài range cần báo người dùng, không auto-repair/backfill. Preflight hiện không thấy các ca này.

Chạy kiểm tra an toàn khi cần (không startup app):

```powershell
dotnet build tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --artifacts-path artifacts/workspace-phase4/build -p:NuGetAudit=false --ignore-failed-sources -v quiet
dotnet artifacts/workspace-phase4/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite workspace
```

Với project khác build vào cùng artifacts path, **không dùng `--no-restore` trước lần build đầu của project**: có thể thiếu project.assets.json. Restore từ packages hiện có không phải migration/seed.

Browser fixtures ở `tests/NhatTanHRM.Tests/Workspace/browser-{task-workflow,task-editing,task-create,customization}.py`; Python Playwright đã có tại `artifacts/tools/python-playwright`, Edge dùng channel `msedge`. Set `PYTHONPATH` vào thư mục package đó và `PYTHONIOENCODING=utf-8`. Node syntax tool có tại `artifacts/tools/python-playwright/playwright/driver/node.exe`.

## 7. Tài liệu/bằng chứng phải đọc

- `docs/WORKSPACE_IMPLEMENTATION_PROGRESS.md` — báo cáo11 mục, phần đầu mới nhất.
- `docs/WORKSPACE_PHASE4_DESIGN.md` — quyết định đã duyệt và kiến trúc thực tế.
- `docs/WORKSPACE_DESIGN.md`, `WORKSPACE_PERMISSION_MATRIX.md`, `WORKSPACE_DATA_MIGRATION_PLAN.md`, `WORKSPACE_TEST_PLAN.md`, `WORK_MANAGEMENT_GUIDE.md` — đọc đầu hiện hành; phần sau có lịch sử không còn đúng.
- `artifacts/workspace-phase4-files.txt`: **toàn working tree, bao gồm GĐ3 chưa commit**; không phải diff riêng GĐ4. `workspace-phase4-new-dirty-paths.txt` chỉ path mới dirty so với danh sách GĐ3, không bao gồm file trùng path đã được sửa tiếp.
- `artifacts/workspace-phase4-final-build.txt`, `workspace-phase4-WorkspaceTests.txt`, các `workspace-phase4-*-build.txt`/regression/browser logs.
- `artifacts/workspace-phase4-migration.sql`, `workspace-phase4-inventory-before.txt`, `workspace-phase4-inventory-after.txt`, `workspace-phase4-legacy-preflight.txt`.

Artifacts có thể bị gitignore; không coi log/DLL tồn tại là thay thế kiểm tra source hiện tại. Không cộng số baseline240 vào suite575 lần nữa.

## 8. Việc tiếp theo

1. Yêu cầu bàn giao hiện tại: chỉ hoàn tất tài liệu và báo đường dẫn, **không bắt đầu giai đoạn mới**.
2. Nếu người dùng yêu cầu GĐ5: đọc lại thiết kế/lộ trình và source đã có; scope trạng thái tùy chỉnh ánh xạ enum chuẩn, nhãn, fields, dependencies/cycle, Kanban/lịch; không tự triển khai templates/recurrence GĐ6 hoặc KPI. Không phá snapshot/workflow GĐ4.
3. Nếu người dùng yêu cầu chạy thử thật/deploy: tách approval DB/test/release rõ; hoàn tất code/reviewable signed plan và điều kiện kiểm thử trước khi xin approval cuối; không tự tạo database hoặc apply lên HRM_DB. Giữ các kiểm tra an toàn và dừng Debug trước deploy được phép.
4. Cập nhật tài liệu theo kết quả thật, không báo source completion thành nghiệm thu Production. Không commit/push/phát hành nếu chưa được yêu cầu.
