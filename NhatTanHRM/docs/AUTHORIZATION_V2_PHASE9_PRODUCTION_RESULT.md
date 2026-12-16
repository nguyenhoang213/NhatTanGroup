# Phase 9 — kết quả triển khai production ngày 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


**Đã triển khai Legacy Authorization Cleanup lên Hoang/HRM_DB theo xác nhận của người dùng.** Migration commit lúc khoảng **13:36 giờ Việt Nam**, Web App đã restart và đang phục vụ tại https://localhost:7189 và http://localhost:5057. PID sau restart: **33356**, chạy đúng DLL cleanup đã nghiệm thu. Không commit/push GitHub; không sửa, dừng hoặc khởi động ISUP Worker.

## Gate và cách triển khai

Evidence vẫn trong hạn hai giờ; SourceHash, AssemblyHash, MigrationHash, publication/registry trước cleanup, cấu hình version 2 và 740 quyết định quyền khớp. Chạy lại **32 gate PASS** ngay trước triển khai; không drift so với baseline mới. Process/listener kiểm tra trước triển khai không có website/Worker; không phát hiện giao dịch ghi khác trên HRM_DB. Single-instance lease được giữ khi triển khai; service lấy applock cấu hình và dùng transaction Serializable.

Triển khai dùng đúng **AuthorizationCleanupDeploymentV2.DeployAsync**, cùng service được Program gọi khi có cờ cleanup. Runner production trong bộ công cụ gọi service này để giữ web và các hosted worker của web dừng cho đến khi kiểm xong parity ngay sau DDL. Service vẫn tự tạo backup mới, VERIFYONLY, xác minh actor/proof/drift/pending migration, cấp và consume permit một lần, đặt/xóa SESSION_CONTEXT trong phạm vi triển khai, rồi commit migration và journal cùng transaction. Không gọi EF migration trực tiếp hoặc bỏ qua gate. Sau kiểm database mới khởi động Web App bình thường, không cờ cleanup.

Chỉ áp dụng **20261204045834_LegacyAuthorizationCleanup**. Migration history từ 55 thành 56; không sửa migration lịch sử, không activation/backfill lại. Không chạy lại cờ deployment khi restart.

SourceHash: `CAE5B38F68DBEDDA552D4061DCA70A05DC132834FBF25CAC3CF6F0913E2C9277`.
AssemblyHash: `96AE564135E1944443600B67D52963CFDD32AF18315854D72CE986E2F77907B1`.
MigrationHash: `B6D8C022F07BE8E9B8462D399E42C2DE8980A9056F8BAF0761FEC4CCA39EEDB5`.

## Backup và phục hồi thực tế

| Backup | Kiểm chứng |
| --- | --- |
| **#1097** trước deployment | COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY, restore sang `HRM_AuthorizationV2Test_20261204_de8de9ce`; khớp toàn bộ baseline phase8/version2. |
| **#1098** do service deployment tạo | COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY trước migration; receipt gắn RuntimeCleanupDeployment. Restore thực sang `HRM_AuthorizationV2Test_20261204_c626c3bf`, khớp chính xác dữ liệu/quyền/audit trước cleanup. |
| Backup HRM_DB sau cleanup | VERIFYONLY và restore sang `HRM_AuthorizationV2Test_20261204_cc6071cb`; khớp quyết định, dữ liệu nghiệp vụ, journal/audit và toàn bộ checksum archive. |

Backup #1098:
`C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_before_AuthorizationV2Cleanup_20261204T063645Z_51189e7077ab4194ac5d3984de37fb95.bak`.

Backup sau cleanup:
`C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_post_cleanup_075b46189e784f7fb284ff26ecbce80e.bak`.

Không restore đè HRM_DB, không REPLACE; các lần restore dùng tên và data/log files mới. Không có lỗi migration hoặc sai lệch dữ liệu cần rollback production. Không dùng Down để mở lại engine V1; sau commit, mọi phục hồi vận hành phải theo journal/schema cleanup hoặc sửa tiến có kiểm chứng.

## Quyền, dữ liệu, audit và archive

- **PolicyVersion=2** giữ nguyên; ConfigurationHash=`CB0EE20F7FE858034307E8FE2432CE688805A58D0A4483AB6F84F50FAB44498C`.
- **740/740 quyết định** quyền/phạm vi/nguồn giữ nguyên, hash `65B66A84E17161ED19B03E8B102D219C7666566BF79C3804838BC0CE14672E33`.
- **82 bảng nghiệp vụ/Identity/V2** khớp baseline ngay sau migration. Báo cáo HTTP trước và sau restart cũng ghi `ChangedBusinessTables=[]`: không có thay đổi ngoài thiết kế archive/DDL/journal.
- Tài khoản, vai trò, membership, grants, overrides, Defaults, scope và dữ liệu nghiệp vụ giữ nguyên. Audit V2 gốc đến ID 5 giữ byte-for-byte; chỉ thêm một RuntimeCleanupDeployment, không thêm seed/publication khi restart.
- Đủ **10 nguồn archive** (8 bảng và 2 tập module claims), JSON khớp nguồn trước cleanup, count và SHA256 UTF-16LE hợp lệ; trigger chống sửa/xóa hoạt động. Claims Identity khác giữ nguyên.
- ArchiveHash=`18E139DE3943720511B4116F9D9AFED2EFCC5F78A53F384C30F40EBE7FC95125`.
- Tám bảng đã xóa: Permissions, RolePermissions, UserPermissions, RoleDataScopes, RoleDataScopeBranches, UserDataScopes, UserDataScopeBranches, PermissionAuditLogs.

Ba quyền mới giữ đúng trạng thái audit #5: **142 PersonalWorkTasks.Review**, **143 PersonalWorkTasks.SharedView**, **144 PersonalWorkTasks.SharedCreate**. Đã kiểm quyết định/phạm vi của cả ba trên năm tài khoản thật, kiểm resolver chặn workGroup ngoài workspace. Các ràng buộc người duyệt được giao, quan hệ công việc, workspace chi nhánh/phòng ban và CSRF tiếp tục theo code đã qua hồi quy. Không tạo nhóm/công việc hoặc duyệt đơn giả trên production để thử quyền ghi.

## Kết quả hậu kiểm production

| Bộ kiểm tra | PASS | Giới hạn |
| --- | ---: | --- |
| Deployment gates chạy lại | 32 | Trong cửa sổ evidence hợp lệ, không ép gate. |
| Backup mới trước deployment/capture/restore | 17 | Dữ liệu HRM_DB không đổi. |
| Database ngay sau cleanup | 43 | Quyền, 82 bảng, audit, archive và resolver scope. |
| HTTP trước restart | 75 | Gồm kiểm panel workflow theo cấu hình tắt hiện hành; không tính là luồng duyệt hai cấp hoạt động. |
| HTTP sau restart | 75 | Đăng nhập thật bằng SuperAdmin; tài khoản thường chưa có credential kiểm thử hợp lệ. |
| Restore backup #1098 | 1 | Bản sao mới, không đè production. |
| Restore backup production sau cleanup | 1 | Gồm journal và checksum archive. |
| **Tổng kiểm tra production** | **244** | **Không có FAIL còn lại trong các kiểm tra nêu trên; hai giới hạn HTTP bên dưới vẫn còn.** |

Trước deployment đã có 891 kiểm tra preflight/hồi quy PASS; không cộng lại vào tổng production. Binary web không thay so với bộ hồi quy đó. Build công cụ hậu kiểm mới nhất 0 warning/error; git diff runtime app/Worker trống trong phiên triển khai.

HTTP thực kiểm: đăng nhập Identity qua cookie và anti-forgery; anonymous bị chuyển về Login; sidebar V2; quản lý tài khoản; Defaults/Roles/Accounts V2; nhân sự; lịch làm việc; chấm công quản lý; danh sách duyệt nghỉ phép/tăng ca; chi nhánh; yêu cầu thay đổi hồ sơ; quản lý công việc. POST Logout thiếu token bị từ chối. /RoleManagement và /UserPermissions trả 404. Cả hai cổng 5057/7189 thuộc đúng một PID 33356 sau restart, không có tiến trình website thứ hai.

**Hai giới hạn kiểm thử cần người dùng biết:**

1. `VerificationAccount` cấu hình sẵn không vượt kiểm tra mật khẩu offline. Không gửi POST đăng nhập tài khoản đó, không thử mật khẩu khác, không reset mật khẩu hoặc sửa tài khoản. Vì vậy chưa chứng minh được đăng nhập HTTP tài khoản thường sau deployment; quyết định quyền thật và resolver scope đã được kiểm trực tiếp, cookie/CSRF tài khoản thường đã có hồi quy fixture.
2. Cấu hình hiện hành **ApprovalWorkflow:SchemaReady=false**. Panel quy trình duyệt trả **503** đúng guard hiện có; không tự bật cấu hình vì nhiệm vụ yêu cầu giữ nguyên nghiệp vụ. Các trang danh sách duyệt được HTTP kiểm thành công, dữ liệu/quyền workflow giữ nguyên; chưa nghiệm thu được luồng duyệt hai cấp đang bật trên production. Các luồng đó đã được kiểm trên fixture, không thay thế cho nghiệm thu vận hành sau khi cấu hình được xử lý riêng.

Một assertion hậu kiểm ban đầu giả định `branchId` từ client phải bị từ chối. Resolver thực tế bỏ qua tham số đó và lấy workspace từ hồ sơ; đã sửa test sang nhóm công việc ngoài workspace và chạy lại đạt. Một smoke test ban đầu yêu cầu workflow panel trả 200 dù config tắt; đã ghi nhận 503/cấu hình và kiểm đúng hành vi. Đây là lỗi kỳ vọng của công cụ hậu kiểm, không phải lỗi DDL/quyền; database đã commit, không chạy deployment lần hai để sửa test.

## Runtime V2 và ISUP Worker

Không còn tám bảng V1. Hai controller/UI quản trị quyền V1 không còn endpoint thực thi. Runtime/PermissionService/Sidebar/notification dùng V2; scan source chỉ còn tên bảng retired trong danh sách của deployment service. Source lưu trữ .txt, LegacyHash và codec/hash journal lịch sử không được dùng để quyết định quyền. Các cờ Legacy của workflow nghiệp vụ là phạm vi khác, được giữ nguyên theo yêu cầu.

Worker source/binary triển khai không bị sửa, không được khởi động/dừng trong phiên này. Trước triển khai không thấy tiến trình Worker tương ứng; kiểm sau restart chỉ thấy Web App mới. Tương thích đã kiểm bằng build Worker riêng, giữ nguyên bảng chấm công và toàn bộ dữ liệu nghiệp vụ, không tham chiếu engine/bảng V1. Không tuyên bố đã nghiệm thu kết nối thiết bị thật khi Worker không chạy.

## Artifact và vận hành sau bàn giao

Artifact tại `artifacts/authorization-v2-phase9/production-deployment/`:

- `deployment-journal.json`, `before.json`, `database-acceptance.json` / `.txt`.
- `acceptance-before-restart.json`, `acceptance-after-restart.json`, `http-before-restart.txt`, `http-after-restart.txt`.
- `deployment-backup-restore.json`, `postcleanup-backup-restore.json`, `predeployment-backup/preparation.json`.
- `host-after-restart.json`, `web-process.json`, log web trước/sau restart.
- `credential-precheck.json`, `ordinary-login-coverage.json`, `workflow-http-coverage.json` ghi rõ giới hạn; không lưu mật khẩu.

Web đang chạy từ:
`artifacts/authorization-v2-phase9/build/bin/NhatTanHRM/release/NhatTanHRM.dll`.
Không ghi đè binary ở bin/Release phase8 cũ. Không build vào thư mục đang phục vụ khi chưa drain/dừng đúng website. Lần khởi động hiện hành dùng môi trường Development và URLs theo launch profile https đã có; sau restart giảm log Microsoft/Default xuống Warning để tránh log SQL dày, không thay cấu hình phân quyền/nghiệp vụ.

Lệnh hậu kiểm hiện hành (không chạy lại migration):

```powershell
dotnet artifacts/authorization-v2-phase9/build/bin/NhatTanHRM.AuthorizationV2.Phase9Tests/release/NhatTanHRM.AuthorizationV2.Phase9Tests.dll --production-acceptance --http --after-restart
```

Lệnh khởi động web sau khi xác minh tiến trình cũ đã dừng, chạy từ thư mục `NhatTanHRM`, môi trường Development như profile hiện hành:

```powershell
dotnet ../artifacts/authorization-v2-phase9/build/bin/NhatTanHRM/release/NhatTanHRM.dll --urls "https://0.0.0.0:7189;http://0.0.0.0:5057"
```

Không chạy lại --deploy-production hoặc --authorization-v2-cleanup-deploy trên HRM_DB đã cleanup. Không đổi hash journal thủ công. Chưa commit/push; người dùng kiểm tra thực tế trước khi quyết định bàn giao mã nguồn.
