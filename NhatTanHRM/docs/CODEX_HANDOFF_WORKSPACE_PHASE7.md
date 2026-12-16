# Bàn giao Codex — Giai đoạn 7 hoàn tất nguồn

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Đã được người dùng xác nhận nguồn GĐ7 và triển khai tiếp GĐ8. Bàn giao hiện hành: [CODEX_HANDOFF_WORKSPACE_PHASE8.md](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Các cổng DB/Production/worker vẫn giữ; dừng sau GĐ8.

## Checkpoint mới nhất — 05/12/2026

Đã tiếp tục theo yêu cầu đọc bàn giao: sửa IsClustered trong WorkCollaborationChecks dùng design-time model, không bỏ test. Workspace **1688 PASS**, Authorization130, Scheduling83, Attendance51, Notification34: **1986 PASS offline**,0 SQL connections trong Workspace. App/Razor và6 test projects build0 lỗi/0 cảnh báo; ApprovalWorkflow **chỉ build**. Node syntax và git diff --check qua.

Đã thêm browser-collaboration.py: **17 PASS**, chạy lại6 fixtures cũ69 PASS, tổng **86 PASS**. Dùng JS thật, HTML/fetch mock, route chặn network, không host/database. Fixture sửa race chờ navigation bằng expect_navigation; lần chạy cuối toàn bộ qua. Scripts tools/workspace-phase7/Invoke-OfflineChecks.ps1 và check_browser.py; logs/inventory artifacts/workspace-phase7. Python/Edge cần quyền thực thi ngoài sandbox trên máy này vì executable/package bị chặn trong sandbox.

Đã hoàn thiện WORKSPACE_PHASE7_DESIGN.md và cập nhật đầu progress/design/permission matrix/migration plan/test plan/guide. **Hoàn tất nguồn GĐ7, chưa nghiệm thu vận hành.** Không đọc/ghi HRM_DB, không apply/seed/grant/backfill, tạo DB test, chạy host, bật cờ/worker, restart/deploy, commit/push/merge hoặc sang GĐ8. Giữ7 readiness flags false và WorkRecurring/WorkReminders.Enabled=false. Cap100 chưa có paging. SQL concurrency/HTTP auth/CSRF/Razor/live push/file+SQL rollback vẫn NOT RUN. Không khẳng định admin/hoang2103 đã có quyền hoặc có thể dùng module.

Việc tiếp theo chỉ khi được yêu cầu: chuẩn bị nghiệm thu tích hợp/phát hành trong phạm vi được duyệt, giữ signed release guard; hoặc giai đoạn mới theo chỉ định. Không chạy lại integrate.py mù quáng. Nội dung từ đây trở xuống là **lịch sử checkpoint trước khi tiếp tục**, gồm lỗi test và danh sách việc đã được xử lý ở trên.

Theo yêu cầu tiếp theo “thêm tab công việc vào sidebar đi”: đã tách nhóm cá nhân “Công việc” (link Công việc của tôi → MyWork/Index, fallback Create hiện có) khỏi nhóm “Thông báo” trong SidebarServiceV2; cập nhật icon nhóm trong _SidebarV2. Giữ nguyên cơ chế lọc quyền/readiness, không bật cờ hoặc cấp quyền để hiện menu. Đây là thay đổi sidebar riêng, không có nghĩa GĐ7 đã hoàn tất.

Người dùng phản hồi admin và hoang2103 vẫn không thấy tab. Đã xác định resolver chặn toàn bộ Work families khi WorkWorkspaceAccess.Ready=false, trước xét quyền; đổi nhóm menu không giải quyết điều kiện này. _SidebarV2 hiện hiển thị mục vô hiệu hóa “Công việc · Chưa kích hoạt” trong khu vực cá nhân khi readiness=false; khi readiness=true vẫn chỉ hiện link thật qua SidebarServiceV2 xét quyền. Không đổi cờ/DB/quyền. Chưa kiểm quyền thực tế của hai tài khoản vì không kết nối DB; không khẳng định bật readiness là đủ để họ truy cập. Cần hoàn tất kiểm thử GĐ7 và quy trình kích hoạt được cho phép nếu người dùng muốn sử dụng module.

Cập nhật 05/12/2026. Người dùng yêu cầu “bước tiếp theo đi” sau GĐ6, sau đó nhắc **“tôi sắp hết limit rồi nên nhớ lưu lại tiến độ nhé”**. Đây là checkpoint, **chưa hoàn tất GĐ7**.

## Đọc trước khi tiếp tục

- Repo `C:\Users\hoang\source\repos\NhatTanHRM`, PowerShell, .NET 10. Đọc AGENTS.md. HEAD hiện tại `e95c27c`; working tree có nhiều thay đổi. Giữ nguyên tất cả, không reset/clean/checkout đè.
- Giữ các giới hạn trong `CODEX_HANDOFF_WORKSPACE_PHASE4.md`: **không kết nối/ghi HRM_DB**, không apply migration, seed/backfill/cleanup, tạo/copy DB test, chạy host, deploy/restart Production/ISUP, commit/push/merge. Giữ F5 DefaultConnection. Chỉ kiểm tra offline, model/SQL generation và browser fixture không network.
- Không spawn agent nếu chưa được yêu cầu rõ. Không tự sang GĐ8.
- `WORKSPACE_IMPLEMENTATION_PROGRESS.md` hiện đầu trang vẫn là báo cáo GĐ6; GĐ7 chưa cập nhật xong các docs thiết kế/quyền/test/hướng dẫn. Không hiểu báo cáo GĐ6 là kết quả GĐ7.

## Mã nguồn GĐ7 đã viết

1. Thùng rác: khôi phục task giữ ID, workflow, lịch sử; kiểm tra nguồn/membership/quyền hiện tại, cha/nhóm/workspace phải hoạt động trước. Không tự phục hồi cây/quyền. Task mở kiểm roster hiện tại; task đóng giữ nhân sự lịch sử. Dữ liệu review sai bị chặn, không tự sửa. Khôi phục checklist/tệp có kiểm vai trò, trạng thái, phiên bản và tệp gốc.
2. Tài liệu chung workspace: metadata + tệp trong `PrivateUploads/WorkspaceDocuments`, MIME theo whitelist server, tên GUID, giới hạn10MB, tải qua action phân quyền, soft archive/restore với token document và workspace. Đã sửa cleanup upload chỉ xóa tệp do lần upload này thực sự tạo; áp dụng cả upload attachment task hiện có.
3. Sáu tùy chọn thông báo cá nhân: Assigned/Workflow/Comment/Mention/DueSoon/Overdue, Off/Inbox/InboxAndPush, lead minutes, rowversion và audit riêng tư. Tập trung tạo WorkTask notice, kiểm quyền tài khoản/employee/membership/privacy/V2, preference và dedup ngay trong transaction nghiệp vụ. Inbox/Open/push kiểm lại tùy chọn/quyền; nhắc hạn cũ không mở khi deadline đổi.
4. Reminder worker opt-in Production: gate trước scope, serializable + module applock, cursor theo batch, near deadline mỗi deadline/người; overdue mỗi ngày VN/deadline/người. Chỉ tạo inbox, push dùng worker hiện có. Không bật writer.
5. UI `Collaboration.cshtml`, `_ArchivedDetails.cshtml`, `work-collaboration.js`: form preferences/documents/trash, CSRF, tokens, chặn submit kép, giữ bản nháp khi lỗi409/session, cảnh báo bản nháp khi reload. **Chưa có browser fixture GĐ7**.
6. Quyền mới append-only: PersonalWorkTasks.Restore170, PersonalWorkspaces.ManageDocuments171; không tự grant. Catalog `workspace-7`, registry `endpoint-workspace-7.0`, **262 declarations**. Bảy action mới, năm POST anti-forgery. Signed catalog/release guard giữ nguyên, không bypass.
7. Thêm readiness `Workspaces:CollaborationReady=false`, tổng7 cờ false. WorkRecurring.Enabled=false, WorkReminders.Enabled=false, MaxTasksPerTick25.

Các file chính: Models/WorkCollaboration.cs; Models/ViewModels/WorkCollaborationViewModels.cs; Data/ApplicationDbContext.WorkCollaboration.cs; Controllers/MyWorkController.Collaboration.cs; Services/WorkCollaborationPolicy.cs, WorkTaskNotices.cs, WorkReminderWorker.cs; Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.Collaboration.cs. Các điểm nối khác có trong `tools/workspace-phase7/integrate.py` (đã chạy; không chạy lại mù quáng).

## Migration và kiểm tra đã thực hiện

- Migration **`20261205064814_AddWorkCollaboration`**, Designer và snapshot đã sinh offline. Bốn bảng mới: WorkNotificationPreferences, WorkWorkspaceDocuments, WorkReminderCursors, WorkPreferenceAudits; thêm permission170/171. FK Restrict. Preference PK nonclustered vì UserId450+Kind vượt giới hạn clustered key. Không business backfill/grant.
- SQL script từ `20261205060557_AddWorkRepeatingAudit` đến AddWorkCollaboration đã sinh thành công ở `artifacts/workspace-phase7/migration.sql`. **Chưa apply**; tổng8 workspace migrations nguồn pending theo bàn giao, chưa kiểm DB thật.
- App và WorkspaceTests build hiện tại **0 lỗi, 0 cảnh báo**, log `artifacts/workspace-phase7/WorkspaceTests-build.txt`.
- Đã chạy WorkspaceTests; **CHƯA PASS**: dừng trong test mới `WorkCollaborationChecks.cs:67`, gọi `.IsClustered()` trên runtime model thiếu relational metadata. Cần lấy key từ **design-time model** (`db.GetService<IDesignTimeModel>().Model`) để kiểm nonclustered, rồi build/chạy lại. Đây là lỗi kiểm thử, chưa khẳng định các ca sau đã chạy. Log `artifacts/workspace-phase7/WorkspaceTests.txt`.
- Suite mới kiểm ACL archived/revocation, restore giữ dữ kiện, file/path/MIME, preference filter SQL, stale deadline, transaction gate, disabled worker không scope, schema/FK/permission/signed guard/registry. Compile đã qua; runtime còn lỗi nêu trên.
- Baseline GĐ6: Workspace1605 + Authorization130 + Scheduling83 + Attendance51 + Notification34 =1903 offline; browser69. **Không dùng các số này làm kết quả GĐ7**.

## Việc tiếp theo cụ thể

1. Sửa test design-time metadata tại dòng67, chạy lại WorkspaceTests và sửa các failure thực tế. Không bỏ test để lấy PASS. Xem cả policy/transaction/file cleanup nếu lỗi cho thấy bug.
2. Tạo browser fixture GĐ7 với JS thật, HTML/fetch mock, network blocked: preferences/CSRF/token, multipart upload, confirm archive/restore, submit kép/freeze,409/session và giữ draft, lỗi an toàn. Chạy lại6 fixture cũ + fixture mới. Tham khảo `tools/workspace-phase6/check_browser.py` và fixture cùng thư mục. Playwright Python ở `artifacts/tools/python-playwright`, channel msedge.
3. Node syntax kiểm `work-collaboration.js`. Build/chạy các suite offline Authorization/Scheduling/Attendance/Notification; ApprovalWorkflow **chỉ build**, không chạy SQL suite. Tham khảo `tools/workspace-phase6/Invoke-OfflineChecks.ps1`.
4. Hoàn thiện `WORKSPACE_PHASE7_DESIGN.md`, báo cáo đầu `WORKSPACE_IMPLEMENTATION_PROGRESS.md`, permission matrix, migration/test plan và guide. Ghi rõ giới hạn cap100, chưa nghiệm thu SQL concurrency/HTTP auth/CSRF/Razor/live push. Kiểm diff whitespace, lưu logs và inventory.
5. Chỉ báo hoàn tất nguồn GĐ7 khi kiểm tra đã qua; không tự apply DB/bật worker/phát hành để nghiệm thu.

Lệnh kiểm WorkspaceTests (không khởi động host):

```powershell
dotnet build tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --artifacts-path artifacts/workspace-phase7/build -p:NuGetAudit=false --ignore-failed-sources -v quiet *> artifacts/workspace-phase7/WorkspaceTests-build.txt
dotnet artifacts/workspace-phase7/build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite workspace *> artifacts/workspace-phase7/WorkspaceTests.txt
```

Đây là lưu tiến độ vào filesystem, không phải Git commit. Artifacts bị ignore có thể chỉ tồn tại tại máy này; handoff này trong docs chứa các thông tin cần nối tiếp.
