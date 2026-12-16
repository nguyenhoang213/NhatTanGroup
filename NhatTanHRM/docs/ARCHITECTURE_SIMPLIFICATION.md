> Cập nhật 05/12/2026: đã triển khai Production bằng Publish thông thường và áp đủ 9 migration Workspace. Các mục chờ xác nhận/backup/giữ package dưới đây là kế hoạch lịch sử đã được chỉ đạo mới thay thế. Kết quả hiện hành: [DEPLOYMENT_20261205.md](DEPLOYMENT_20261205.md).

# Tái cấu trúc kiến trúc NhatTanHRM

Ngày05/12/2026. Thực hiện theo quyết định mới nhất của người dùng: dùng ASP.NET Core MVC/Identity, EF Core và HRM_DB theo quy trình thông thường. Nội dung này thay thế toàn bộ hướng dẫn ký release, kích hoạt V2/Workspace theo Phase và các đề xuất readiness vừa chuẩn bị trước đó.

## Kết quả và phạm vi

Đã loại bỏ mã thực thi release/activation khỏi ứng dụng và solution, không thêm tùy chọn bypass hoặc framework thay thế. Không thực hiện thay đổi HRM_DB, backup, apply migration, gỡ trigger, cấp quyền, tạo database, chạy host, triển khai Production hoặc commit/push.

Startup hiện chỉ đọc DefaultConnection, yêu cầu database HRM_DB, gọi EF `CanConnectAsync` và `GetPendingMigrationsAsync`. Có vấn đề kết nối hoặc migration thiếu thì MVC trả503 kèm giải thích/hướng dẫn cập nhật; static assets và endpoint độc lập không bị cơ chế này thay đổi. Sau cập nhật database cần restart ứng dụng/F5 để đọc lại trạng thái. Không seed, đồng bộ grant, chạy migration hay xác minh toàn bộ schema lúc startup.

Không còn chữ ký RSA, assembly/file/schema/catalog/registry hash để admission; signed manifest/plan/receipt/journal, machine trust anchor, website/deployment/fleet locks hoặc RuntimeBundle để cho phép khởi động. Không còn tám cờ Workspace, ApprovalWorkflow.SchemaReady, in-memory provider suy readiness, schema-column/index contract hoặc kiểm archive checksum khi F5. Pending migration là kiểm tra EF chung duy nhất, không có hệ thống cờ thay thế.

## Kiểm kê phụ thuộc và quyết định

| Thành phần | Quyết định và lý do |
| --- | --- |
| Program.cs | Xóa activation/cleanup/rehearsal branches, đọc publication, admission, package verification và seeder; dùng kiểm EF thông thường |
| ReleaseCoordinator/ReleasePackage | Xóa cả mã nguồn, signed DTOs và CLI/script build/ký/preflight/apply/restore-test; không còn đường thực thi ký release |
| ProductionState/RuntimeBundle/Cutover | Xóa classes, DI registrations và consumers; không thay bằng gate luôn true |
| Binary/cleanup deployment, activation permit/issuer, fleet freeze/request drain | Xóa mã chuyển đổi/phát hành lịch sử và middleware khóa deploy; lịch sử DB giữ nguyên |
| Workspace readiness/schema contract | Xóa cả readiness flags cũ và lớp suy schema nhiều tầng vừa chuẩn bị; giữ model/entity/policies nghiệp vụ |
| ApprovalWorkflow.SchemaReady | Xóa khỏi code/config/views; schema được đảm bảo bằng migration check chung |
| ApprovalWorkflow.Enabled từng loại | **Giữ** vì quyết định đường tạo đơn cũ/mới. Đơn có ApprovalInstance vẫn xử lý theo snapshot, không chuyển ngược sang luồng cũ |
| AuthorizationEngineV2, EfAuthorizationStoreV2, RequestAuthorizationStoreV2 | Giữ quyền role/default/user deny/allow/scope/active account và verified singleton SuperAdmin |
| EndpointRegistryV2 và resolver/evaluator/runtime policy | Giữ ánh xạ và guard tài nguyên phía máy chủ; bỏ Hash và số lượng declaration cố định lúc startup. Không bỏ registry khi thêm endpoint |
| Identity/Enforcement filters, TagHelpers, protected upload boundary | Giữ kiểm Identity/endpoint/resource/owner/scope/CSRF; bỏ kiểm publication/release trùng lặp |
| AuthorizationAdministration/Configuration | Bỏ WriteGate theo admission/release. Mọi ghi vẫn vào ChangeAsync: transaction Serializable, configuration lock, verified SuperAdmin, concurrency version, reason và audit |
| AuthV2PolicyState.Version/RowVersion | Giữ vì chống cập nhật quyền/ghi nghiệp vụ đồng thời, không phải phiên bản release |
| Identity/SingleSuperAdmin constraints và triggers trong DB | Giữ, không gỡ. Chúng bảo vệ một vai trò/tài khoản và singleton nghiệp vụ phân quyền |
| Release/cleanup audit và archive tables/mappings/migrations | Giữ để bảo toàn dữ liệu và tránh EF sinh DropTable. Ứng dụng không dùng chúng làm điều kiện khởi động |
| Request/module transaction locks | Giữ khóa nghiệp vụ workflow/Workspace/config quyền, độc lập với deployment locks đã xóa |
| Worker settings | Giữ WorkRecurring.Enabled/WorkReminders.Enabled và các giới hạn batch. Development không đăng ký ContractStatusWorker, NotificationPublisher, BrowserPushWorker, recurring hoặc reminder |
| Cookie/antiforgery, passwords, DPAPI/DataProtection, VAPID, template fingerprints | Giữ an toàn Identity/files/push/idempotency nghiệp vụ, không liên quan ký release. Không sửa ISUP Worker/kho khóa dùng chung |
| Historical acceptance tests | Chuyển13 file HTTP/workflow/account/sidebar/scope/Excel/notification sang ApprovalWorkflowTests; xóa phần thử chữ ký/cutover/deploy đã nghỉ dùng |
| SQL/HTTP integration fixture | Không tự tạo DB nữa; chỉ là mã kiểm thử tùy chọn trên database cô lập có sẵn được cung cấp rõ ràng, từ chối HRM_DB. Không chạy trong lượt này |
| Tài liệu cũ | Runbook hiện hành được viết lại. Báo cáo lịch sử còn giá trị truy vết được đánh dấu lịch sử, không là quy trình vận hành hiện tại |

Danh sách chi tiết đường dẫn xóa/chuyển tại [ARCHITECTURE_REMOVED_FILES.md](ARCHITECTURE_REMOVED_FILES.md). Không xóa hoặc sửa migration đã áp dụng. Không có migration schema mới chỉ để phục vụ refactor này; runtime model vẫn khớp snapshot.

## Database và 9 migration Workspace

Preflight SELECT lúc **2026-12-05 08:05:15 UTC**, serverHoang/databaseHRM_DB:

| Dữ liệu kiểm tra | Kết quả |
| --- | ---: |
| Dòng __EFMigrationsHistory | 58 |
| Migration mới nhất đã áp | 20261204081048_AllowSystemWorkflowReassignment |
| Workspace migrations còn thiếu theo EF | 9 |
| Task/đã lưu trữ | 5/5 |
| Nhóm cá nhân/liên kết/lịch sử task | 3/1/19 |
| Review/điểm sai/tự nghiệm thu/cha mất | 0/0/0/0 |
| Catalog hiện có/quyền Workspace149–174 | 148/0 |
| Default/role grants/user overrides | 40/285/74 |
| AuthV2 audit rows | 14 |
| ApprovalInstance hiện có | LEAVE:3 instance, status2/3/4 mỗi loại1 |
| WorkRequest cũ không có instance | 11 |

EF liệt kê57 migration đã áp có trong checkout; SQL history có58 vì có một migration lịch sử đã áp nhưng không có file trong checkout từ trước. Không xóa hoặc tái tạo dòng đó. Số thiếu thực tế vẫn9; sau áp đủ dự kiến history67 dòng.

| Migration nguồn còn thiếu | Thay đổi chính |
| --- | --- |
| 20261204183420_AddExplicitWorkspaces | Workspace/membership/settings/history/preferences, source FK/index/token, permission149–158 |
| 20261205021728_AddWorkspaceCustomization | Privacy/settings/preferences/group fields, permission159–160 |
| 20261205024857_CompleteWorkTaskEditing | Soft archive checklist/file, permission161–162 |
| 20261205033303_AddWorkTaskOperationalRequests | Requests/acceptance/workflow snapshot/completion due, permission163–169 |
| 20261205044945_AddWorkspaceTaskMetadata | Status/priority/label/typed fields/dependencies và FK/index/checks |
| 20261205055059_AddWorkTemplatesAndRecurrence | Templates/version/schedules/occurrences/spawns và keys/FK |
| 20261205060557_AddWorkRepeatingAudit | Repeat audit và provenance occurrence |
| 20261205064814_AddWorkCollaboration | Preferences/documents/reminder cursor/private audit, permission170–171 |
| 20261205072202_AddWorkspaceReports | Permission172–174 và4 dependency rows; không bảng báo cáo mới |

Các migrations hiện có là cơ chế catalog chính thức của EF: append metadata149–174, DefaultEligible=false, không INSERT default/role/user grants. Không ghi đè quyền đã cấp hoặc auto-grant cho nhân viên. Giữ mọi WorkTaskId, trạng thái archived, visibility cũ, nhóm/link/history/file. WorkspaceId nullable và defaults additive không tự sinh workspace hoặc khôi phục dữ liệu cũ. FK/index/PK không cluster preference, dependencies và schema constraints đã có test model/SQL generation; SQL thực thi/concurrency chưa được nghiệm thu trong lượt này.

SQL review: artifacts/architecture-simplification/workspace-9-up.sql. Đây là script **đã sinh, chưa áp dụng**. Không tạo/sửa/xóa dữ liệu nghiệp vụ để lấy PASS.

## Khả năng tương thích Production

Manifest cài sẵn của **2026.12.04.2** ràng buộc history58 và schema/catalog cũ. Startup binary cũ kiểm exact history/schema và receipt/catalog. Vì vậy **không áp9 migration rồi để Production tiếp tục dùng binary cũ hoặc khởi động lại từ package cũ**. Cần một khoảng bảo trì phối hợp: mã mới không còn admission bằng release, dùng schema sau nâng cấp, giữ toàn bộ workflow/business Enabled hiện hành.

Đây là đánh giá contract và manifest cài sẵn, không phải đã chạy candidate trên Production. HTTP/SQL smoke/restart thật vẫn chưa thực hiện. Chưa đổi physical path/service/task hosting, chưa dừng Debug hoặc website và không sửa ISUP.

## Phương án chuyển đổi, chờ người dùng xác nhận

1. Review source/diff và kết quả offline. Build Release và publish vào **thư mục mới**, không cần manifest/chữ ký/hash bắt buộc. Giữ nguyên package cũ và dữ liệu runtime để đối chiếu.
2. Chốt khoảng bảo trì cho website dùng HRM_DB và dừng F5/website trước DDL. Không dừng hoặc nâng ISUP Worker. Giữ Windows identity, certificate, DPAPI/DataProtection, VAPID và đường dẫn file runtime hiện hành.
3. Sao lưu SQL bằng [Backup-HrmDb.sql](../tools/database/Backup-HrmDb.sql): COPY_ONLY/CHECKSUM rồi VERIFYONLY, không CREATE/RESTORE database. Sao lưu/copy file runtime hiện có sang nơi an toàn và thư mục publish mới, không ghi đè bản gốc.
4. **Ghi rõ: VERIFYONLY không chứng minh phục hồi được. Không tạo database phục hồi theo yêu cầu, nên chưa kiểm chứng phục hồi backup.** Chưa chạy backup trong lượt chuẩn bị này.
5. Chạy lại [Preflight-Workspace.sql](../tools/database/Preflight-Workspace.sql), đối chiếu đúng9 pending, các counts/FK/review, catalog/grants/audit baseline mới. Dữ liệu phát sinh phải được bảo toàn; không ép số liệu khớp bằng xóa. Nếu preflight có xung đột dữ liệu thì báo và xử lý riêng, không auto-repair.
6. Dùng EF Core bình thường áp tới `20261205072202_AddWorkspaceReports`; không chạy lại migration lịch sử/seed/backfill/cleanup. Mỗi migration có transaction theo EF; nếu bước sau lỗi, kiểm history và sửa tiến/resume, không Down/drop/restore đè mù.
7. Chuyển website Production sang mã publish mới trong cùng khoảng bảo trì, giữ các business Enabled/secret/config host. Các khóa Workspaces.*Ready, ApprovalWorkflow.SchemaReady và Release/RuntimeBundle cũ không còn được đọc; có thể dọn khi vệ sinh cấu hình, **không phải điều kiện kích hoạt**. Không bật các worker opt-in mới tự động.
8. Khởi động, xác nhận EF không còn pending và các bảng/catalog/FK/index/constraints hợp lệ; smoke login/quyền/deny/scope/private/workflow cũ+mới/Workspace/report/files. Kiểm counts/grants/audit/file preservation. Chỉ cấp những quyền mới được quản trị chọn qua V2, có audit.
9. Không cần gỡ trigger nào để chạy bản mới: hai trigger bảo vệ SuperAdmin tiếp tục giữ; TR_AuthV2LegacyArchives_Immutable và TR_SoftwareReleaseJournal_Immutable vẫn bảo vệ lịch sử, không còn điều khiển startup. Nếu muốn gỡ trigger lịch sử, phải có phương án và xác nhận riêng; không đưa vào9 migration hoặc lượt này.

Không rollback binary cũ sau schema mới mà không đánh giá compatibility; ưu tiên sửa tiến. Không restore đè HRM_DB tự động vì ISUP có thể tiếp nhận dữ liệu mới sau backup.

## Kiểm chứng và giới hạn

Build toàn solution và Release:0 lỗi/0 cảnh báo. Offline: Workspace1779 + Authorization130 + Scheduling83 + Attendance51 + WorkRequestNotification34 + Startup7 = **2084 PASS**. Workspace interceptor0 SQL connections, model/snapshot khớp. Browser8 fixtures **96 PASS**, JS thật/HTML giả lập/chặn network; Node syntax và diff whitespace qua. SQL/HTTP acceptance bảo toàn trong source được build, **không chạy**.

Kết quả kiểm tra metadata/catalog/migration của domain và guard quyền/CSRF/private/revoke/dedup/Excel giữ nguyên; assertions về ký release và phase readiness đã được xóa/thay bằng checks về EF startup/503/registry/Identity thực tế. Không gọi mocks/build/SQL generation là nghiệm thu SQL execution, transaction/rowversion/FK concurrency, responsive/a11y/Razor runtime hoặc live push. Không chạy ứng dụng/worker thật hoặc fixture dữ liệu lên HRM_DB.

Artifacts: artifacts/architecture-simplification (build/test/browser logs, read-only inventory, pending list, SQL review, compatibility report, removed/moved file lists). Tái kiểm bằng tools/architecture-simplification/Invoke-OfflineChecks.ps1 và check_browser.py. **Dừng chờ xác nhận trước thay đổi HRM_DB hoặc nâng Production.**

