# Tiến độ triển khai phân quyền V2 — schema, SQL Server và Backfill Dry Run

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Phase 9 — đã triển khai production HRM_DB, 04/12/2026

Đã triển khai theo xác nhận riêng của người dùng, đúng service/gate/permit/backup/journal. Chỉ migration LegacyAuthorizationCleanup được áp dụng; 56 migrations, PolicyVersion=2 giữ nguyên. Backup #1097 và #1098 đã restore thực; backup sau cleanup cũng restore đủ dữ liệu/audit/archive. 740 quyết định, 82 bảng và audit gốc giữ nguyên; 10 nguồn archive đúng checksum, 8 bảng quyền V1 đã xóa.

**244 kiểm tra production PASS**: gates 32, backup/capture 17, database 43, HTTP trước/sau restart 75+75, restore 1+1. Web đang phục vụ hai cổng 5057/7189, PID 33356; đăng nhập SuperAdmin thật và Sidebar V2 đạt. Giới hạn còn lại: credential tài khoản thường không hợp lệ nên không thử đăng nhập; ApprovalWorkflow:SchemaReady=false khiến panel workflow trả 503 theo cấu hình hiện hành, chưa nghiệm thu được luồng duyệt hai cấp đang bật. Không tự đổi mật khẩu/cấu hình nghiệp vụ. Worker không sửa/khởi động/dừng; không commit/push.

Báo cáo mới nhất: [AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md). Các trạng thái chưa deploy/CanDeploy=false bên dưới là lịch sử preflight trước khi người dùng xác nhận.

## Phase 9 — preflight production version 2 đã hoàn tất, chưa deploy

**891 kiểm tra mới PASS / 0 FAIL**: delta/baseline/backup 17, parity trên bản sao production 72, production gates 32 và hồi quy binary hiện hành 770. Giữ PolicyVersion=2; audit #5 thêm PersonalWorkTasks.Review (142), SharedView (143), SharedCreate (144) hợp lệ, trước/sau khớp publication/current Defaults. 740 quyết định, 82 bảng, audit và 10 archive giữ nguyên trên cleanup/restore. Build solution và Worker riêng 0 warning/error, NuGetAudit bật; không khởi động Worker.

**TechnicalPreflightPassed=true; CanDeploy=false, chờ xác nhận riêng.** Evidence production mới đã tạo, có hạn hai giờ. Website hiện không có process/listener 5057/7189; chưa có production HTTP smoke. Không migration/deploy HRM_DB, không reset quyền/backfill, không commit/push. Phần tiếng Việt bị lỗi ở giai đoạn 7 đã phục hồi bằng UTF-8, giữ trạng thái lịch sử.

Bàn giao mới nhất: [AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md). Các phần kết quả cũ bên dưới là lịch sử; blocker delta đã được đối chiếu và thay bằng baseline version 2.

## Phase 9 — kết quả cuối 04/12/2026

Hồi quy cleanup **872 PASS / 0 FAIL**, baseline binary phase8 **393 PASS** tính riêng. Build Release chuẩn **0 warning/error**, NuGetAudit=true/all và restore online thành công. Migration/deployment/restore 55 PASS; parity 888 quyết định, 80 bảng, 10 archive; restart thật hai lần, Account CRUD/audit và Notification scope đạt. Desktop/mobile **30 PASS**. Source/assembly cuối khớp rehearsal; 91 migration lịch sử và 36 source archive đúng checksum; live DLL phase8 giữ nguyên.

**Production chưa sẵn sàng: CanDeploy=false, 1 gate FAIL.** HRM_DB được kiểm tra SELECT-only, không thay đổi dữ liệu: Legacy fingerprint giữ nguyên, cấu hình hợp lệ nhưng PolicyVersion hiện=2 khác baseline publication=1. Audit #5 Defaults thêm permission IDs 142/143/144 sau nghiệm thu phase8. Cần đối chiếu delta và baseline production hiện hành trước khi tạo evidence triển khai; không tự sửa lại quyền để vượt gate. Không migration/deploy HRM_DB, không commit/push, không tác động ISUP Worker.

Bàn giao cuối và lệnh triển khai có điều kiện: [AUTHORIZATION_V2_PHASE9_HANDOFF.md](AUTHORIZATION_V2_PHASE9_HANDOFF.md). Những checkpoint phase9 ở cuối tài liệu là lịch sử và được thay thế bởi kết quả này.

## Cập nhật icon Sidebar theo V1 — 04/12/2026

Đã bỏ `bi-folder` gán cố định ở tiêu đề nhóm Sidebar V2. Dùng icon tương ứng của Sidebar V1: Nhân sự `bi-people`, Lịch `bi-calendar-week`, Chấm công `bi-calendar2-check`, Đơn từ `bi-file-earmark-check`, Công việc `bi-kanban`, Cơ cấu `bi-diagram-3`, Quản trị `bi-shield-lock`; các nhóm cá nhân dùng icon chức năng tương ứng. Đồng bộ các mục chấm công, tăng ca và quản trị đang khác V1. Không thay menu, route, quyền hoặc nghiệp vụ.

Build Release 0 warning/error; kiểm thử xác thực 46 PASS, deployment 24 PASS, hồi quy nghiệp vụ 393 PASS. Đã cập nhật binary bằng quy trình kiểm chứng/audit sẵn có, backup deployment #1065; không kích hoạt/backfill lại. Website đã restart không cờ, kiểm tra HTML thật xác nhận nhóm dùng icon V1 và không còn `bi-folder`; 740 quyết định quyền và fingerprint legacy giữ nguyên. Hậu kiểm SuperAdmin/GET an toàn hoàn tất (28 kiểm tra); không lặp lại kiểm tra tài khoản thường vì cấu hình VerificationAccount hiện không vượt kiểm tra offline, không gửi POST hoặc đổi mật khẩu cho tài khoản đó. Đây là giới hạn của lần hậu kiểm mở rộng, không phải lỗi đăng nhập phát sinh từ sửa icon; fixture xác thực thật vẫn đạt.

Đã dừng đúng hai process website Release/Debug trong repo để gỡ khóa build, không tác động ISUP Worker. Website hiện phục vụ lại tại https://localhost:7189 và http://192.168.1.24:5057. Bằng chứng: `artifacts/sidebar-v1-icons-*`, report `production-acceptance-after-restart.json` ở phase DatabaseAndSuperAdminSmokePassed. Các lần nghiệm thu đầy đủ hai tài khoản ở mục bên dưới là lịch sử trước bản cập nhật giao diện này. Không commit/push.

## Nghiệm thu lại thành công — V2 đang phục vụ sau restart, 04/12/2026

Đã xử lý blocker Login và tiếp tục theo ủy quyền mới. **Website Release đang chạy Authorization V2 trên HRM_DB**, PID sau restart 9364. Hậu kiểm trước và sau restart đều đạt **42 kiểm tra**, đăng nhập thật bằng SuperAdmin và tài khoản thường qua cookie Identity và anti-forgery. Không chạy kích hoạt/backfill lại, không restore, không dừng ISUP Worker và không xóa quyền cũ.

### Sửa xác thực và ranh giới công khai

- `AuthorizationV2TagHelper` nhận diện endpoint Account/Public đã đăng ký và có `AllowAnonymous` hợp lệ trước khi tải state người dùng. Login GET/POST và AccessDenied được khai báo rõ; attribute AllowAnonymous đơn lẻ trên endpoint nghiệp vụ hoặc endpoint chưa đăng ký không tạo bypass. Resolver không dùng Single trên tập action nghiệp vụ có GET không ràng buộc verb và POST cùng tên; hồi quy đã bắt và xác minh sửa ca Attendance.Device này.
- Logout giữ Authorize, POST và anti-forgery, vẫn cho người có cookie bị vô hiệu hóa đăng xuất. ChangePassword giữ xác thực/trạng thái và anti-forgery, kiểm mật khẩu hiện tại, validation, security stamp. Không có ForgotPassword/ResetPassword trong nguồn; không thêm luồng khôi phục giả.
- `AuthenticationHttpRehearsal` dùng ASP.NET Core Identity/cookie thật trên Kestrel + SQL fixture, không giả đăng nhập bằng header: đúng/sai mật khẩu, tài khoản không tồn tại, khóa sau 5 lần sai, lockout có sẵn, tài khoản vô hiệu hóa, cookie cũ bị vô hiệu hóa, GET/POST đổi mật khẩu, Logout và CSRF. Chỉ fixture thay mật khẩu; không đổi mật khẩu HRM_DB.

### Deployment binary có kiểm chứng, không sửa hash thủ công

Đã thêm `AuthorizationBinaryDeploymentV2` và đường khởi động **`--authorization-v2-update-binary`**, tách khỏi activation và từ chối kết hợp hai cờ. Service yêu cầu website single-instance admission/drain, actor SuperAdmin hợp lệ, bằng chứng kiểm thử đúng source/assembly hiện hành và chưa quá hạn; kiểm compatibility của registry/catalog/dependency/migration, plan/fingerprint/version và Identity guard. Tạo backup mới COPY_ONLY/CHECKSUM/COMPRESSION và VERIFYONLY; lấy applock cấu hình trong transaction, cấp/consume permit trong bộ nhớ trước khi append audit. Không chạy migration hay Apply backfill.

Bản ghi RuntimeBundle gốc không bị sửa. Audit mới `RuntimeBinaryDeployment` lưu hash publication trước, publication kế tiếp, bằng chứng và backup deployment. Reader duyệt chuỗi audit theo thứ tự, kiểm hash nối và chỉ cho thay SourceHash/AssemblyHash; thay bundle/version/fingerprint/registry hoặc phá chuỗi bị chặn. Startup vẫn kiểm assembly/registry/Identity guard, không bỏ gate. Replay bị từ chối.

Production deployment đã commit một audit mới, giữ nguyên journal activation gốc và cấu hình V2: **PolicyVersion=1, defaults/grants/overrides/scopes = 37/280/66/5**; 740/740 quyết định khớp plan; fingerprint legacy không đổi. Backup activation #1044 được giữ nguyên; backup deployment mới **#1060**, VERIFYONLY thành công, path/receipt trong audit và report.

- Source mới: `D5CAA8819F3553BF35E3DB06C151DE30CA2A97356D142C70C532D066DDE9E771`.
- Release assembly mới: `AC9D8520A8ED509973D9ED6BCA1C33A35B24FE3B52E020FD94D70176501C16C3`.
- Registry không đổi: `EA41D6D56A833BDDCFE32A0B22AC9DC4F6FE0684B7F90A9A050F3CD928507630`.

### Kết quả và bằng chứng

| Bộ kiểm tra | Kết quả |
| --- | --- |
| Release solution | 0 warning/error |
| HTTP Identity thật | 46 PASS |
| Deployment binary: evidence, rollback, replay, audit chain và restart | 24 PASS |
| Permit/drain và cutover safety | 42 PASS |
| Nghiệp vụ giai đoạn 7 | 393 PASS |
| Quản trị giai đoạn 5 | 66 PASS |
| Sidebar/vai trò giai đoạn 6 | 114 PASS |
| Engine | 130 PASS |
| HRM_DB trước restart | 42 PASS, 740/740 quyết định |
| HRM_DB sau restart không cờ | 42 PASS, 740/740 quyết định |

Smoke production chỉ Login POST với token hợp lệ và GET: danh sách nhân viên, chấm công quản lý/cá nhân, đơn nghỉ/tăng ca, công việc quản lý/cá nhân, hồ sơ cá nhân, quyền mặc định, nhóm vai trò, danh sách tài khoản và preview quyền/scope. Sidebar V2 xuất hiện đúng trên các trang của hai tài khoản; tài khoản thường bị chặn khỏi quản trị SuperAdmin. Upload không có owner trả 404/private no-store. Không gửi POST nghiệp vụ, không duyệt/hủy đơn, ghi chấm công hoặc gọi thiết bị để smoke. Các ca sửa quyền/scope/override và IDOR chạy trên fixture riêng; không dùng production để sửa thử cấu hình.

Tài khoản thường ban đầu có User Secrets UserName không khớp DB; kiểm tra offline đã chặn trước POST để tránh failed-login/lockout. Người dùng sửa cấu hình, sau đó cả hai vòng hậu kiểm đầy đủ đều thành công. Không lưu username/password, cookie hay HTML nhân sự vào report.

Bằng chứng mới nhất: `artifacts/authorization-v2-phase7/authentication-evidence.json`, `binary-deployment-evidence.json`, `binary-upgrade-evidence.json`, `production-acceptance-before-restart.json`, `production-acceptance-after-restart.json`; log `artifacts/phase8-auth-*`, `phase8-binary-deployment.txt`, `phase8-production-acceptance-*`. Report `production-activation.json` và mục dừng Login bên dưới là lịch sử, không phải trạng thái phục vụ hiện tại.

URL đã kiểm: **https://localhost:7189** và **http://192.168.1.24:5057** (LAN GET Login=200). Chỉ restart đúng website Release từ PID 7944 sang 9364; không thao tác process ISUP. Website hiện chạy bình thường không cờ activation/deployment. Khi chuyển sang Visual Studio, chọn đúng bản **Release** đã kiểm chứng, không chạy song song hoặc mặc định Debug vì hash khác sẽ bị gate chặn.

Cache tài liệu cũ: Chrome/Edge Ctrl+Shift+Delete, All time, Cached images and files trên từng browser/profile đã truy cập; dùng InPrivate/Incognito để kiểm lại. Header no-store không thu hồi bản đã tải từ trước. Không khẳng định đã purge cache client từ phía server.

Tài liệu UTF-8, git diff --check đạt. Không commit/push. Không còn blocker kỹ thuật của đợt nghiệm thu này; không triển khai thêm hạ tầng phân tán.


## Kích hoạt HRM_DB — đã commit V2, dừng tại lỗi đăng nhập, 04/12/2026

Người dùng đã xác nhận rõ cho phép kích hoạt HRM_DB. Tiền kiểm SELECT-only ngay trước chuyển đạt không drift; source hash `D5F09927EFA33152EB86C033998CBD269343F29C2278CCB094A61C461651C970` và Release assembly hash `E8A420C34DE5A50AD3305A37A2F1D54C2490E7788C6A030DE90F9AC0C3255B08` khớp bằng chứng nghiệm thu. Git ban đầu sạch trên `refactor/authorization-v2`; không rebuild hoặc sửa assembly ứng dụng.

Đã chạy đúng `--authorization-v2-activate`. Publisher tạo backup mới COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY và kiểm permit trước transaction; backupset **1044**, thời điểm tên backup `20261204T034344Z`. Đã commit một journal RuntimeBundle=AuthorizationV2, PolicyVersion=1, audit V2 từ 1 thành 2; Identity unique index/singleton trigger được xác minh hoạt động. Đối chiếu SELECT-only đạt **740/740 quyết định**, cấu hình V2 khớp plan, fingerprint legacy không đổi; runtime/gate phục hồi đồng bộ Backend/Sidebar/ConfigurationWrites bằng journal đã xác minh. Website đã nghe cổng 5057/7189 và GET Login=200.

**Blocker mới khi smoke đăng nhập thật:** HTML Login không có trường anti-forgery. Công cụ hậu kiểm dừng tại bước tìm token, chưa gửi POST đăng nhập. Rà soát source xác định `AuthorizationV2TagHelper.ProcessAsync` gọi `SuppressOutput` cho state anonymous trước khi xét endpoint hạ tầng Account/Public, vì vậy form Login bị ẩn trong bundle V2. Đây là lỗi thực tế chưa được các fixture dùng authentication giả phát hiện, không phải bằng chứng đăng nhập thành công.

Theo yêu cầu “nếu gặp lỗi, dừng và báo cáo”, đã dừng riêng process website Release PID 36840 và dừng quy trình. **HRM_DB vẫn có journal V2; không rollback Legacy, không restore DB, không xóa hệ quyền cũ.** Không tác động ISUP Worker. Chưa sửa TagHelper hoặc thay binary/binding để vượt gate. Chưa thực hiện lần restart hoặc smoke nhân sự/chấm công/đơn từ/công việc có đăng nhập. Công cụ hậu kiểm mới nằm trong project test; build riêng bằng BuildProjectReferences=false, hash DLL ứng dụng giữ nguyên.

URL đã nghe trước khi dừng: `https://localhost:7189`, `http://localhost:5057`; LAN theo cấu hình `https://192.168.1.24:7189` / `http://192.168.1.24:5057`. **Các URL hiện không phục vụ vì website đã dừng.** Chứng chỉ HTTPS development có thể chỉ phù hợp localhost; chưa kiểm truy cập LAN.

Bằng chứng: `artifacts/authorization-v2-phase7/production-activation.json`, Phase=Halted_LoginFormMissing, WebsiteStopped=true, LoginPostAttempted=false, RestartVerified=false. Backup path và operation ID nằm trong journal/report. Báo cáo production-readiness trước đó là bằng chứng trước kích hoạt, không dùng để khẳng định HRM_DB hiện còn Legacy.

Cần xử lý ngoại lệ Account/Public của TagHelper, kiểm thử đăng nhập anonymous thật và nghiệm thu quy trình cập nhật bản Release/binding trước khi mở lại; không tự sửa journal hoặc bỏ kiểm assembly. Cache client cũ vẫn cần được xóa theo hướng dẫn trong tiền kiểm. Không commit/push.


## Giai đoạn 8 — hoàn thành kỹ thuật, chờ xác nhận kích hoạt

Cập nhật 04/12/2026: đã hoàn thiện issuer xác minh bằng chứng, Production Publisher single-instance, admission interlock, gate ghi HRM_DB và kiểm thử SQL/HTTP toàn trình. Môi trường hiện tại là Windows/Visual Studio, một website; không triển khai VPS/IIS hoặc transport phân tán. Coordinator fleet có sẵn được giữ lại nhưng không cần cho đường vận hành hiện tại. ISUP Worker độc lập không bị dừng hoặc đưa vào drain.

Publisher lấy admission/drain, tạo backup mới và VERIFYONLY, khóa cấu hình trong transaction, đối chiếu plan/version/fingerprint/singleton/role/scope/source/assembly/registry, cấp và consume permit một lần, cài Identity guard và ghi journal rồi mới mở cả backend/Sidebar/ConfigurationWrites. Restart kiểm journal và guard trước seeder; sai bundle hoặc assembly bị chặn. Đã sửa lỗi thứ tự mảng giữa plan và snapshot EF bằng đối chiếu nội dung chuẩn hóa, giữ fingerprint snapshot để kiểm drift. Không backfill lại hoặc làm lại giai đoạn 1–7.

Kiểm chứng: **42 PASS giai đoạn 8**, permit/drain đạt (kể cả 32 tác vụ cạnh tranh), **393 PASS giai đoạn 7**, **66 PASS giai đoạn 5**, **114 PASS giai đoạn 6**, **130 PASS engine**. Build Release solution 0 warning/error. Test bao gồm hai process cạnh tranh admission, publisher đồng thời, serialize writer cấu hình, rollback sau backup/permit/DDL/journal, HTTP freeze, publish backend/Sidebar/gate, restart và guard/journal sai. Artifact tại `artifacts/authorization-v2-phase7/phase8-evidence.json` và các log `artifacts/phase8-*`.

Tiền kiểm HRM_DB bằng SELECT-only đạt: không drift, dữ liệu không đổi, PolicyVersion=1, audit V2=1, 55 migration history, không cấu hình vi phạm. Report đối chiếu đúng source/assembly/registry đã kiểm thử: `TechnicalPreflightPassed=true`, `TestedBuildMatches=true`. **HRM_DB chưa kích hoạt; CanActivateProduction=false cho đến xác nhận và permit mới trong phiên chuyển đổi.** Không DML/DDL/migration production, không thay binary hay start/stop website/worker, không commit/push. Quyền cũ, nghiệp vụ, workflow và chấm công được giữ nguyên.

Yêu cầu mới nhất của người dùng thay thế mọi ủy quyền kích hoạt cũ: **chờ xác nhận trước khi chạy `--authorization-v2-activate`**. Sau xác nhận dùng đúng bản Release đã kiểm thử, một website duy nhất, xử lý cache tài liệu cũ ở client và smoke bằng phiên sạch. Không dùng receipt hoặc flag để bỏ gate; không tự quay Legacy/restore toàn DB nếu có lỗi. Chi tiết quy trình, giới hạn single-account và bằng chứng tại [AUTHORIZATION_V2_PHASE8_PREFLIGHT.md](AUTHORIZATION_V2_PHASE8_PREFLIGHT.md).

Các mục bên dưới là lịch sử triển khai; mô tả “publisher còn khóa/chưa hoàn thiện” của giai đoạn trước không thay thế trạng thái giai đoạn 8 ở trên.
**Trạng thái hiện tại 04/12/2026:** hoàn thành giai đoạn 4 và backfill HRM_DB có kiểm chứng. Ba nhóm PendingSafetyEvidence đã nghiệm thu; 206 kiểm tra giai đoạn 4 đạt; đủ 22 issue đã review và acknowledge theo bằng chứng. Backup production #1007 đã VERIFY, batch `b866baf1-6f97-4930-b8e4-7c1854aa9fdd` Applied; xác minh SELECT-only đủ 740 quyết định, dữ liệu phân quyền cũ không đổi. **Chưa kích hoạt thực thi Authorization V2, chưa xóa hệ cũ.** Chi tiết mới nhất ở hai mục cuối; các mục giai đoạn 1–3 và báo cáo 03/12 bên dưới là lịch sử. Không commit/push.

Ngày: 03/12/2026. Repo: NhatTanHRM V1. Nhánh: `refactor/authorization-v2`. Điểm bắt đầu: `0309f79` (`Finalize authorization V2 design`), working tree sạch trước triển khai. Không commit hoặc push.

## Kết quả trong phạm vi giai đoạn 1 (lịch sử trước khi áp dụng database)

Đã xây schema, catalog, dịch vụ cấu hình và engine V2 song song theo `AUTHORIZATION_V2_DESIGN.md`. Chỉ bổ sung một lời gọi mapping vào ApplicationDbContext; không thay PermissionService, Program, Controller, Sidebar, Razor, workflow hoặc nghiệp vụ hiện tại. Extension DI là opt-in và **chưa được gọi từ Program.cs**. Không chạy ứng dụng, seeder, worker, lệnh database update hoặc bất kỳ test nào mở kết nối database.

### Schema và migration

Migration riêng: `20261203142316_AddAuthorizationV2`, kèm Designer và snapshot cập nhật bằng EF Core CLI 10.0.0. **Chưa áp dụng lên bất kỳ database nào.** EF sử dụng ApplicationDbContextFactory ở design time để xây model; không khởi động website/seeder. Không có backfill tài khoản hoặc quyền trong migration này.

12 bảng mới: AuthV2Permissions, AuthV2PermissionDependencies, DefaultPermissions, AuthV2RoleGrants, AuthV2UserOverrides, AuthV2UserScopes, AuthV2UserScopeBranches, AuthV2SuperAdmin, AuthV2PolicyState, AuthV2AuditLogs, AuthV2BackfillBatches, AuthV2BackfillItems.

- PK/unique: normalized code, override theo user/quyền, role grant theo role/quyền, default theo quyền, scope theo user, branch scope theo cặp user/branch, singleton slot=1, SuperAdmin.UserId và batch/item key.
- CHECK: enum category/action/effect/scope, code normalized, dependency không tự tham chiếu, singleton slot, policy version và batch count hợp lệ.
- Index phục vụ load quyền, preview theo permission/role/user, scope theo branch, thứ tự catalog, audit theo thời điểm và batch status.
- FK Restrict trên toàn bộ quan hệ V2, không cascade mất quyền/audit. Rowversion cho catalog và cấu hình có thể sửa.
- PK ghép chứa Identity ID nvarchar(450) + int dùng nonclustered để không vượt giới hạn key clustered của SQL Server. CHECK chuẩn hóa mã chỉ định COLLATE tường minh để không phụ thuộc collation mặc định database.
- Seed **148 mã catalog** và **20 dependency AND**; không seed default grant, role grant, user override, user scope hoặc singleton SuperAdmin. Metadata DefaultEligible không phải grant.
- Up chỉ có CreateTable/CreateIndex/InsertData vào bảng V2; không Alter/Drop/Update/Delete bảng cũ. Down do EF sinh chỉ xóa 12 bảng mới; chưa chạy Down. Không dùng Down làm rollback dữ liệu sau backfill/cutover.

Audit cấu hình được lưu ở **AuthV2AuditLogs** mới trong giai đoạn song song, thay vì thêm cột vào PermissionAuditLogs cũ ngay. Cách này giữ nguyên schema/luồng audit hiện hành; việc liên kết/hiển thị chung lịch sử audit thuộc bước tích hợp sau.

### Catalog, cấu hình và engine

Catalog tách Category Personal/Management, CRUD thiết bị và form đã hỗ trợ Create/Edit/Delete; Education dùng Employees. Không có permission cho module chưa có nghiệp vụ. ID catalog là hợp đồng migration: giữ thứ tự mã hiện có, chỉ append khi bổ sung; không sắp xếp lại danh mục để tránh đổi ID seed.

AuthorizationConfigurationV2 cung cấp SetDefaultsAsync, SetRoleGrantsAsync, SetOverridesAsync, SetScopeAsync; cổng quản trị dùng IsSuperAdminAsync, không dùng quyền nghiệp vụ có thể được cấp riêng. Mỗi thao tác xác minh actor SuperAdmin, lý do, mã catalog/DefaultEligible/enum/scope/branch hợp lệ, ghi audit và tăng PolicyVersion trong một transaction Serializable. Không cho sửa quyền/scope của SuperAdmin cố định qua các phương thức người dùng thường. Dịch vụ cần unit of work sạch; rollback và clear change tracker nếu lỗi. Chưa có route/UI gọi dịch vụ.

AuthorizationEngineV2 độc lập HttpContext, cookie, MVC filter, PermissionService cũ và device principal. IAuthorizationStoreV2 tách nguồn dữ liệu; EfAuthorizationStoreV2 đọc V2 cùng Identity/Employee hiện có bằng AsNoTracking trong transaction Serializable để tránh ghép grants/denies/scope từ các phiên bản khác nhau. Không có cache quyền kéo dài qua request.

- Tài khoản inactive/lockout bị chặn trước SuperAdmin; role count phải đúng một. SA chỉ được xác minh khi Identity membership duy nhất khớp singleton V2 và role hoạt động. Không có singleton thì không tự suy SA chỉ từ claim.
- Thứ tự: SuperAdmin > User Deny/Allow > Role Grant hoặc Default Grant > Deny. Role inactive không chặn Default Grant hợp lệ; default chỉ áp tài khoản gắn Employee hoạt động. User Allow không mở scope.
- Mã lạ/sai case/inactive, scope thiếu/sai, enum lạ và dependency thiếu/chu kỳ/sai category đều fail-closed. Dependency bắt buộc của manifest không thể bị nới lỏng chỉ bằng xóa row dependency trong DB.
- Quyền Personal cần grant thật, không có intrinsic bypass; cần Employee hoạt động khi nghiệp vụ yêu cầu. Quyền Personal giữ scope Self ngay cả khi scope quản lý All. Riêng notifications/dashboard không mặc nhiên bắt Employee, vẫn cần grant; quyền UserId/URL/owner chi tiết phải được kiểm ở resource resolver khi tích hợp.
- CheckAsync trả Allowed/Reason/Source/Scope/RequiredPermissions/MissingPermissions/PolicyVersion/AccessPath. AuthorizeAsync kiểm bản ghi. IsSuperAdminAsync là cổng hệ thống độc lập quyền nghiệp vụ. FilterAsync sinh Where trên IQueryable, không materialize hoặc dùng Expression.Invoke.
- All/OwnBranch/OwnDepartment/Self/CustomBranches cùng dùng ScopeSnapshotV2. OwnDepartment bắt buộc **BranchID AND DepartmentID**; null/thiếu ID từ chối, cùng department khác branch bị chặn. Query và kiểm tra bản ghi dùng cùng predicate.

Filter API nhận selector EmployeeId/BranchId/DepartmentId từ caller tin cậy. Nó không tự suy owner từ id client, không tự cho phép assigned ngoài scope, không quyết định được quyền UserId của notification hoặc trạng thái workflow. Những guard này thuộc registry/resource resolver của giai đoạn sau, không được bỏ qua khi tích hợp.

## Build và kiểm thử đã thực hiện

| Lệnh/kiểm tra | Kết quả |
| --- | --- |
| `dotnet restore tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj --force --nologo` | Đạt. Lần đầu trong sandbox có cảnh báo NU1900 do không truy cập NuGet audit; đã restore lại với mạng được phê duyệt và hoàn tất không cảnh báo. |
| `dotnet build NhatTanHRM.slnx -c Release --no-restore --nologo` | Đạt, 0 warning / 0 error. Solution gồm app và bộ test V2 mới. |
| `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite authorization` | **130 kiểm tra đạt**, exit code 0; bao gồm build bản test cuối. |
| `dotnet ef migrations has-pending-model-changes --project src/NhatTanHRM.Web/NhatTanHRM.csproj --configuration Release --no-build` | Không có model changes chưa nằm trong migration; bộ test cũng xác nhận runtime model khớp snapshot. |
| `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite scheduling` | Hồi quy lịch làm việc đạt, exit code 0. |
| `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite attendance` | Hồi quy chấm công/ISUP/model/migration đạt, exit code 0. |
| `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite notifications` | Hồi quy thông báo đạt, exit code 0. |
| `git diff --check` | Đạt. |

Bộ test V2 là executable console cùng quy ước các bộ test sẵn có của repo, chạy bằng dotnet run và dừng với exit khác 0 khi assertion lỗi; không phải test discovery của xUnit/dotnet test.

130 kiểm tra bao gồm bảng chân trị grant/override/default/inactive, SA và lockout, không có intrinsic Personal, grant quản lý không thay Personal, revoke default không dùng cache cũ, dependency file/export, CRUD thiết bị, cả 5 scope trên tập dữ liệu có null và khác branch cùng department; SQL Server ToQueryString cho mọi scope; model PK/index/FK/rowversion; catalog không seed grant; migration chỉ đụng V2; sinh SQL migration offline và DI opt-in không thay service cũ. Kết nối test dùng hostname không hợp lệ để tạo options; không Open/EnsureCreated/Migrate và không gọi Program.

Không chạy NhatTanHRM.ApprovalWorkflowTests vì bộ này yêu cầu APPROVAL_WORKFLOW_TEST_CONNECTION và ghi dữ liệu vào SQL Server. Chưa có integration test thực thi EfAuthorizationStoreV2/AuthorizationConfigurationV2, FK/CHECK/rowversion/transaction hoặc tranh chấp đồng thời trên SQL Server thật/DB thử; các kiểm tra relational hiện là metadata/SQL generation, không khẳng định đã kiểm chứng database thực tế.

## Danh sách file thay đổi

| File | Nội dung |
| --- | --- |
| NhatTanHRM.slnx | Thêm project kiểm thử V2 vào solution. |
| src/NhatTanHRM.Web/Models/AuthorizationV2.cs | Entity và enum V2. |
| src/NhatTanHRM.Web/Data/ApplicationDbContext.cs | Một lời gọi AuthorizationV2Model.Configure. |
| src/NhatTanHRM.Web/Data/ApplicationDbContext.AuthorizationV2.cs | DbSet song song. |
| src/NhatTanHRM.Web/Data/AuthorizationV2Model.cs | Mapping, khóa, CHECK/index, FK/rowversion, seed catalog/dependency. |
| src/NhatTanHRM.Web/Services/AuthorizationV2/PermissionCatalogV2.cs | Manifest mã và dependency. |
| src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationEngineV2.cs | Engine, decisions và biểu thức lọc scope. |
| src/NhatTanHRM.Web/Services/AuthorizationV2/EfAuthorizationStoreV2.cs | Adapter đọc EF/Identity, kiểm SA và scope. |
| src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationConfigurationV2.cs | Ghi cấu hình qua cổng SA, audit/version/transaction. |
| src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationV2ServiceCollectionExtensions.cs | Đăng ký DI opt-in; Program chưa gọi. |
| src/NhatTanHRM.Web/Migrations/20261203142316_AddAuthorizationV2.cs | Migration riêng chỉ tạo schema/catalog V2. |
| src/NhatTanHRM.Web/Migrations/20261203142316_AddAuthorizationV2.Designer.cs | Metadata migration EF sinh. |
| src/NhatTanHRM.Web/Migrations/ApplicationDbContextModelSnapshot.cs | Snapshot additive V2. |
| tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj | Project kiểm thử không thêm package ngoài dependency app. |
| tests/NhatTanHRM.Tests/AuthorizationV2/Suite.cs | 130 kiểm tra offline. |
| docs/AUTHORIZATION_V2_PROGRESS.md | Báo cáo này. |

## Việc còn thiếu trước các giai đoạn tiếp theo

1. **Backfill/bootstrap có kiểm chứng:** chưa chọn hoặc chèn singleton SA, chưa vật chất hóa một scope/role cho dữ liệu cũ, chưa chọn DefaultPermissions ban đầu, chưa chuyển grants/overrides, chưa chạy batch. Các bảng staging có schema nhưng chưa có runner backfill/rollback. Không được bật engine cho người dùng hiện tại trước khi hoàn tất các bước này.
2. **Ràng buộc chuyển tiếp với Identity:** chưa thêm UQ AspNetUserRoles.UserId hoặc thay trigger bảo vệ role/SA hiện hành, để không thay hành vi hệ cũ ở giai đoạn song song. V2 engine từ chối zero/multiple-role và kiểm singleton/membership; unique index/trigger “đúng một sau publish” chỉ triển khai sau làm sạch dữ liệu và phê duyệt cutover. Singleton PK mới chỉ bảo đảm tối đa một dòng, không tự bảo đảm tồn tại.
3. **Điều kiện cross-table:** scope CustomBranches không rỗng/đúng Kind, DefaultEligible, dependency category/cycle được kiểm trong service/engine; SQL CHECK chỉ kiểm điều kiện trong từng dòng. Chưa có trigger/publish validator toàn trạng thái và chống đổi Code qua SQL trực tiếp. Nếu có công cụ ghi thẳng DB thì phải kiểm tương tự; FK/CHECK đơn lẻ không thay thế được kiểm tra này.
4. **Integration SQL Server:** cần database thử được chỉ định riêng để áp migration và kiểm chứng adapter EF, dịch vụ cấu hình, audit/version rollback, rowversion, deadlock/retry và cập nhật đồng thời. Cần rehearsal rollback và kiểm kết quả SQL thật, không dùng SQL generation làm bằng chứng database đã hoạt động.
5. **Registry và tích hợp:** chưa có registry 221 endpoint, policy/filter V2, resource resolver, đường assigned/history và query owner theo UserId; chưa có shadow comparison, UI Preview/default/role/user scope mới, sidebar ba khu vực hoặc chuyển DI ở startup. PermissionService cũ vẫn là engine đang dùng.
6. **Workflow và thiết bị:** không sửa hai nhánh workflow hoặc cấu hình người duyệt branch. Khi tích hợp phải kiểm dependency View/Download/Export, assignment/bước/trạng thái trên cả hai nhánh. Không đưa quyền nhân viên vào CMS/alarm/history/session thiết bị; chưa thay đổi xác thực thiết bị hoặc tái kích hoạt HTTP Push.
7. **Cutover/rollback vận hành:** chưa publish V2, chưa dual-write/cache dùng chung hệ cũ, chưa hợp nhất audit UI, chưa có cơ chế chuyển phiên bản engine hoặc dọn schema. Không được rollback bằng restore toàn DB làm mất đơn phát sinh; thực hiện theo thiết kế và nhiệm vụ riêng.

Trạng thái kết thúc giai đoạn 1 khi đó: chưa áp dụng migration, chưa commit/push trong phiên triển khai. Trạng thái database hiện tại được cập nhật dưới đây.

## Cập nhật triển khai database thật — 03/12/2026

Phiên này bắt đầu từ commit `08b1c41` (`Implement Authorization V2 phase 1`) trên `refactor/authorization-v2`. Không commit hoặc push trong phiên này. Không sửa Program/PermissionService/Controller/Sidebar, không chạy website, seeder hay ISUP Worker.

### Xác định đích và kiểm tra migration

- ConnectionStrings.DefaultConnection trong cấu hình ứng dụng hiện hành trỏ tới server `localhost`, database **HRM_DB**, Integrated Security. Cấu hình Development, user-secrets và environment không có connection override trong phiên kiểm tra. SQL Server tự báo `@@SERVERNAME=Hoang`, `DB_NAME()=HRM_DB`. Không ghi connection string hoặc credential vào báo cáo/artifact.
- Trước thao tác: **54 migration đã áp dụng**, cuối cùng `20261203130000_AddApprovalWorkflows`. Đối chiếu nguồn cho thấy chỉ `AddAuthorizationV2` đang pending, **không có migration tồn đọng ngoài phạm vi V2**. Chưa có bảng V2 trước khi áp.
- Có một bản ghi **đã áp dụng** `20261130014814_AddWorkPolicies` không còn source trong checkout hiện tại. Đây không phải migration pending. Đã kiểm tra read-only, lưu cảnh báo trong artifact, giữ nguyên bản ghi; không tái tạo/xóa/chạy lại migration lịch sử đó. Cần thu hồi source lịch sử để hoàn thiện khả năng dựng lại database từ đầu ở công việc sau.
- Sinh SQL từ đúng khoảng `AddApprovalWorkflows → AddAuthorizationV2`, kiểm tra migration operations và SQL: chỉ CREATE TABLE/INDEX, seed catalog/dependency vào bảng V2, cộng INSERT bản ghi bắt buộc vào `__EFMigrationsHistory`. Không ALTER/DROP/UPDATE/DELETE/TRUNCATE/MERGE bảng nghiệp vụ cũ.
- SHA256 SQL đã rà soát và áp dụng: `85E1D5A72A8ED9797E516278A915E9B3157F22D5573E46A5558F858A96AA88F5`.

### Backup đã thực hiện trước migration

Đã thực hiện full backup **COPY_ONLY + CHECKSUM + COMPRESSION**, tên file mới duy nhất, không ghi đè backup cũ:

```text
C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_before_AuthorizationV2_20261203T143255Z_7aabe991.bak
```

`RESTORE VERIFYONLY ... WITH CHECKSUM` thành công sau backup và được kiểm tra lại ngay trước áp SQL. Metadata `msdb` xác nhận database HRM_DB, type=D, is_copy_only=true, has_backup_checksums=true, backup hoàn tất. Dung lượng backup logic 78.735.360 byte, file nén 15.764.589 byte. Không chạy restore đè database thật. VERIFYONLY không thay thế một diễn tập restore đầy đủ; diễn tập này vẫn là việc vận hành còn thiếu.

Tool kiểm tra backup/pending trước khi apply, ghim SHA256 của SQL, kiểm lại server/database/history, không áp khi backup thiếu/chưa xác minh hoặc có pending ngoài V2. Backup thật không thất bại. Một kiểm tra metadata bổ sung ban đầu báo sai vì xử lý kết quả một dòng của PowerShell; đã sửa sang mảng tường minh và đối chiếu trực tiếp msdb, sau đó toàn bộ xác minh đạt. Không có thao tác ghi production bổ sung trong quá trình sửa kiểm tra.

### Áp dụng và xác minh trên HRM_DB

Đã chạy **duy nhất** SQL đã kiểm tra trong transaction; không gọi database update không giới hạn đích, không chạy migration khác. Sau áp dụng, history có **55 dòng**, chính xác tập 54 dòng ban đầu cộng AddAuthorizationV2. Không có bước bootstrap hoặc backfill.

| Bảng mới | Index, gồm PK | FK | CHECK |
| --- | --- | --- | --- |
| AuthV2AuditLogs | 3 | 1 | 0 |
| AuthV2BackfillBatches | 2 | 1 | 1 |
| AuthV2BackfillItems | 3 | 1 | 0 |
| AuthV2PermissionDependencies | 2 | 2 | 1 |
| AuthV2Permissions | 3 | 0 | 3 |
| AuthV2PolicyState | 2 | 1 | 2 |
| AuthV2RoleGrants | 3 | 3 | 0 |
| AuthV2SuperAdmin | 2 | 1 | 1 |
| AuthV2UserOverrides | 3 | 3 | 1 |
| AuthV2UserScopeBranches | 2 | 2 | 0 |
| AuthV2UserScopes | 2 | 2 | 1 |
| DefaultPermissions | 3 | 2 | 0 |
| **Tổng** | **30** | **19** | **10** |

Đủ **12 bảng, 148 mã và 20 cạnh dependency**. Đã đối chiếu tên constraint/index, cờ unique và PK nonclustered đặc thù với SQL đã duyệt; đối chiếu toàn bộ mã catalog/cạnh dependency, không chỉ COUNT. Tất cả FK/CHECK enabled, trusted; FK NO ACTION, không cascade. Metadata cột của mọi bảng cũ khớp bản chụp trước migration. SQL Up không có thao tác sửa schema/DML nghiệp vụ cũ; riêng thêm một dòng lịch sử migration là thay đổi metadata cần thiết.

Các bảng DefaultPermissions/RoleGrants/UserOverrides/UserScopes/SuperAdmin/Audit/PolicyState/BackfillBatches trên production vẫn **0 dòng**; chỉ catalog và dependencies có seed. Engine không được đăng ký vào startup, không có quyền V2 nào được cấp cho tài khoản thật và không thay trạng thái người dùng.

### Kiểm kê read-only phục vụ backfill

| Nội dung | Kết quả tại thời điểm kiểm kê |
| --- | --- |
| Tài khoản | 5, đều hoạt động; 0 đang lockout; 1 không gắn Employee |
| Vai trò | 4: SuperAdmin (1), Hành chính nhân sự (1), IT (2), Trưởng bộ phận (1); đều hoạt động |
| Membership | Cả 5 tài khoản đều đúng một role; không phát hiện multi-role/zero-role |
| Catalog cũ | 129 mã, không có ModuleCode=Unmapped |
| RolePermissions | 255 dòng: 254 ScopeKind=Self, 1 Company theo dữ liệu grant cũ |
| UserPermissions | 72 Allow, 1 Deny; tất cả 73 dòng có ScopeKind=Self |
| RoleDataScopes | 3 cấu hình: 2 All, 1 OwnBranch |
| UserDataScopes | 2 cấu hình: 1 All, 1 OwnBranch; ưu tiên user trước role theo engine cũ |
| CustomBranches | 0 dòng role branches, 0 dòng user branches |
| Thiếu Branch hoặc Department | 2 tài khoản, gồm tài khoản không gắn Employee; chưa tự sửa dữ liệu hoặc áp OwnDepartment |
| Department dùng qua nhiều branch | 0 trường hợp trong dữ liệu Employee hiện tại |
| Legacy module claims | 0 dòng cho hai loại claim module/configured được kiểm kê |
| Workflow | 0 cấu hình ApprovalWorkflows và 0 instance Pending; không thay đổi cấu hình/flags hoặc luồng legacy |

Đã lưu từng UserId/EmployeeId/RoleId, trạng thái, branch/department, scope user/role, từng grant/override/code và custom branch vào artifact cục bộ bị gitignore. Không xuất họ tên, email, mật khẩu, security stamp hoặc token. Summary trong tài liệu không liệt kê định danh tài khoản cá nhân.

ScopeKind trên từng grant **không phải** scope runtime hiện tại: hệ cũ gom mã rồi áp UserDataScope/RoleDataScope. Không dùng 254 dòng Self để suy ra phải chuyển 254 quyền về phạm vi Self. DefaultPermissions và quyền cá nhân mới vẫn cần baseline quyết định thực tế/đối chiếu alias/deny trước backfill. Database hiện không có role tên Admin/Employee; không tự tạo role hoặc đổi role tùy chỉnh trong phiên này.

### Kiểm thử SQL trên database thử riêng

Database: **HRM_AuthorizationV2Test_20261203_a667eeb5**, cùng instance localhost, được tạo mới và giữ lại để kiểm tra. Không sao chép/restore dữ liệu production, không đổi connection ứng dụng. Fixture chỉ là tài khoản/nhân viên tổng hợp của test.

Bộ `NhatTanHRM.AuthorizationV2.SqlTests` yêu cầu AUTHORIZATION_V2_TEST_CONNECTION tường minh; chỉ chấp nhận tên `HRM_AuthorizationV2Test_yyyyMMdd_random8`, không fallback cấu hình app; từ chối tái sử dụng database đã tồn tại. Database thử tạo schema/catalog từ EF model bằng EnsureCreated, không được coi là diễn tập chạy lại chuỗi migration lịch sử từ đầu. AddAuthorizationV2 đã được kiểm chứng thực tế trên HRM_DB theo quy trình backup ở trên.

**29 kiểm tra SQL đạt**, gồm:

- Adapter EF xác minh SA singleton + Identity; người thường không có quyền quản trị cấu hình.
- Ghi Default/Role/User Allow/Deny và đọc lại bằng engine EF, kiểm dependency và grant nguồn thật.
- Commit grant + audit + policy version cùng transaction; chặn actor không được phép và dữ liệu không đổi.
- Fault injection sau SQL SaveChanges nhưng trước Commit: rollback **cả grants, audit và version**, xác nhận bằng context khác.
- Hai context đọc cùng rowversion, writer đầu cập nhật thành công; writer stale nhận DbUpdateConcurrencyException, không ghi đè scope thắng.
- Transaction tường minh thấy dòng của mình trước rollback; context/database xác nhận dòng không tồn tại sau rollback.
- SQL Server trực tiếp chặn effect enum sai, scope enum sai, slot singleton sai, dependency tự tham chiếu, normalized code sai, duplicate PK/unique và FK không tồn tại.
- Query SQL thực kiểm Branch AND Department, loại nhân viên cùng department khác branch; CustomBranches lưu và lọc thật; tài khoản khóa/inactive bị engine chặn.

Không DELETE/DROP để dọn fixture hoặc xóa database thử. Một lần chuẩn bị connection thử ban đầu bị lỗi gán thuộc tính PowerShell; guard của test từ chối tên database trước khi mở kết nối. Đã sửa bằng khóa connection-string chuẩn, bật Stop-on-error và chạy thành công trên đúng database thử nêu trên.

### Build, hồi quy và artifact

| Kiểm tra trong phiên này | Kết quả |
| --- | --- |
| Build solution Release, gồm app + offline tests + SQL tests | Đạt, 0 warning / 0 error |
| AuthorizationV2Tests offline | 130 kiểm tra đạt, exit 0 |
| AuthorizationV2.SqlTests | 29 kiểm tra SQL đạt, exit 0 |
| SchedulingTests | Đạt, exit 0 |
| AttendanceTests | Đạt, exit 0 |
| WorkRequestNotificationTests | Đạt, exit 0 |
| git diff --check | Đạt |

Không chạy ApprovalWorkflowTests: bộ đó chỉ nhận HRM_ExplanationTest, còn nhiệm vụ này giữ kiểm thử ghi trong database thử V2 mới. Luồng workflow không có thay đổi code; test hai nhánh khi tích hợp registry vẫn là yêu cầu giai đoạn sau.

Artifact cục bộ trong `artifacts/authorization-v2/` (đã bị gitignore): AddAuthorizationV2.sql; production-backup.json (không credential); production-verification.json (metadata + summary); production-backfill-inventory.json (định danh kỹ thuật/grant/scope, không thông tin đăng nhập); test-database.json; regression-results.json. Backup .bak nằm ở thư mục backup SQL Server đã ghi phía trên, không trong repo.

Các file nguồn thay đổi trong phiên này:

- `tools/authorization-v2/Invoke-AuthorizationV2Database.ps1`: Backup/Apply/Verify, guard pending/backup/SQL hash, kiểm kê read-only; chưa có mode backfill/activation.
- `tests/NhatTanHRM.AuthorizationV2.SqlTests/NhatTanHRM.AuthorizationV2.SqlTests.csproj` và `Program.cs`: bộ SQL integration có guard tên database và không cleanup phá hủy.
- `NhatTanHRM.slnx`: đưa project SQL tests vào build solution; không tự chạy test hoặc kết nối DB khi build.
- `docs/AUTHORIZATION_V2_PROGRESS.md`: cập nhật kết quả.

### Việc còn thiếu và giới hạn hiện tại

Đã hoàn thành áp schema và kiểm thử SQL cơ bản; mục “Integration SQL Server” của giai đoạn 1 nay có bằng chứng thực thi cho adapter/dịch vụ, constraint, rollback và optimistic concurrency. Chưa phải stress test deadlock/retry nhiều writer hoặc diễn tập restore/rollback production.

Chưa chọn DefaultPermissions thật, chưa bootstrap singleton/scope, chưa backfill roles/grants/denies hoặc thêm UQ/trigger chuyển tiếp vào Identity. Chưa bật engine/shadow, chưa tích hợp Controller/Sidebar/registry, chưa thay workflow hay xác thực thiết bị. Cần thu hồi source migration lịch sử AddWorkPolicies, chốt các delta backfill và diễn tập restore/rollback trước cutover. Không cần rollback schema hiện tại chỉ vì các bước này chưa triển khai; không tự xóa các bảng V2.

Không xóa dữ liệu production, không chuyển đổi quyền cũ, không commit/push. Engine hiện hành vẫn là PermissionService cũ.

## Giai đoạn 3 — công cụ Backfill, Dry Run và diễn tập rollback

Ngày: 03/12/2026. Nhánh: `refactor/authorization-v2`, bắt đầu từ `97f71b8` (`Update Authorization V2 phase 2`). Không commit/push trong phiên này. Không tạo/áp dụng migration mới; không thay entity/mapping/snapshot, Program, PermissionService, Controller, Sidebar hoặc cấu hình workflow/thiết bị.

### Công cụ và ranh giới ghi dữ liệu

Tool: `tools/NhatTanHRM.AuthorizationV2.Backfill`. Hướng dẫn chi tiết tại [README của công cụ](../tools/NhatTanHRM.AuthorizationV2.Backfill/README.md).

Mode mặc định `dry-run`: kiểm tra tên database cấu hình và DB_NAME(), đọc snapshot bằng transaction Serializable và interceptor SELECT-only. Từ chối NonQuery và reader/scalar không bắt đầu bằng SELECT. Không khởi động host/seeder; không sửa quyền cũ hoặc cấp quyền V2. Source checksum, cấu hình V2 và journal được kiểm tra không đổi trước/sau.

`apply-test`/`rollback-test` yêu cầu connection riêng qua AUTHORIZATION_V2_BACKFILL_TEST_CONNECTION. **Executor kiểm tra cả tên connection lẫn DB_NAME() chỉ thuộc HRM_AuthorizationV2Test_yyyyMMdd_random8**; HRM_DB bị chặn trước kết nối ghi. Không có cờ force hoặc đường bật ghi production. Đây là công cụ khởi tạo cấu hình V2 rỗng, không phải merge/ghi đè cấu hình V2 đang vận hành.

Lệnh đã dùng trên production, chỉ đọc:

```powershell
dotnet run --project tools/NhatTanHRM.AuthorizationV2.Backfill -c Release --no-build --no-restore -- --mode dry-run --database HRM_DB --output artifacts/authorization-v2-backfill
```

Snapshot cuối: **2026-12-03 15:29:24 UTC**, localhost/HRM_DB. Source checksum:
`A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB`.

Plan hash:
`34F45DE3ABE6C9467409BF82E3B37CC3B065272D7FEE18B9D039582469567C21`.

Các Dry Run cách nhau trong phiên giữ cùng source/plan hash dù timestamp mới. Đã đối chiếu **645 quyết định** (5 tài khoản × 129 mã) và scope trên tài nguyên nhân viên với PermissionService cũ thực tế, baseline khớp. Công cụ dùng mô hình legacy riêng để tái hiện parent fallback, deny và scope cũ; mô hình này không thay PermissionService đang chạy.

Production sau Dry Run vẫn có DefaultPermissions=0, RoleGrants V2=0, Overrides V2=0, UserScopes V2=0, SuperAdmin singleton chưa có; PolicyVersion=0 (chưa có row), Audit/Batch/Item=0. Báo cáo xác nhận LegacySourceUnchanged, V2ConfigurationUnchanged và JournalUnchanged đều true.

### Ánh xạ và các quyết định chuẩn bị

- Manifest cố định đủ **129 mã cũ**, mọi target tồn tại trong catalog **148 mã mới**. Có 144 mã đích có cạnh ánh xạ trực tiếp. 4 mã còn lại có baseline tường minh: Candidates.Export từng có endpoint nhưng chưa seed mã; PersonalWorkTasks.Delete/SubmitResult/SavePreference từng có action/owner guard nhưng chưa có permission riêng.
- Hai mã retire: Administration.View chuyển thành cổng SA, WorkReports.Export không có endpoint xuất. Không xóa catalog/history cũ.
- Education gộp Employees: role chỉ có Education không được mở toàn Employees cho thành viên tương lai. Nếu quyết định Education/Employees khác nhau, báo merge/loss; deny giữ bảo thủ, không tự đổi thành allow. Trường hợp này được kiểm thử tổng hợp, không có xung đột merge trong dữ liệu live hiện tại.
- Tách CRUD theo thao tác thật: máy chấm công Create/Edit/Delete, mapping/ca/mẫu/ngày lễ/loại nghỉ Create/Edit, nhóm cá nhân CRUD, WorkTasks.Manage → WorkManagement.View/Delete, Employees.Edit → Edit/DeleteDocument. Có issue review theo role/mã; không coi một checkbox Edit mới bao gồm mọi mã tách.
- ContractTypes fallback được vật chất hóa ở **role grant**, bảo toàn mặc định cho thành viên role tương lai. Không chỉ bù bằng user allow cho những tài khoản hiện có.
- User Deny thắng các nguồn gộp. Deny alias từng bị intrinsic bypass sẽ có hiệu lực V2 thật và được báo review/loss; không âm thầm chuyển thành Allow. Không tự cấp View rộng để làm Download/Export qua dependency.
- Scope lấy UserDataScope trước RoleDataScope, không hợp scope trên từng grant. OwnDepartment mới kiểm Branch AND Department; probe cùng department khác branch được đưa vào báo cáo. Không chọn role/scope All khi nguồn thiếu hoặc multi-role; đây là blocker.
- Không biến trạng thái inactive/lockout tạm thời thành hàng loạt user Deny vĩnh viễn. Plan giữ entitlements tiềm năng, engine vẫn chặn tài khoản hiện đang khóa trước mọi đặc quyền.

### Kế hoạch đề xuất từ HRM_DB, chưa ghi thật

| Thành phần | Đề xuất |
| --- | --- |
| Singleton SuperAdmin | 1 tài khoản SA duy nhất đang hoạt động, một role; ID chỉ có trong artifact quản trị |
| DefaultPermissions | **37 mã cá nhân**; chưa được phê duyệt để áp production |
| Role Grants | **280 cặp role/quyền** sau ánh xạ, dedup, tách CRUD và xử lý fallback |
| User Allow/Deny | **66 cặp user/quyền**; không so 1–1 với số dòng cũ vì tách/gộp mã và bù quyền theo từng tài khoản |
| User Scope | **5 cấu hình**: 4 All (gồm SA), 1 OwnBranch |
| Blocker cấu trúc | **0** trên snapshot hiện tại |
| Issue cần review | **22**: 20 SplitReview, 2 Retired; chưa phải chấp thuận backfill thật |

Defaults là đề xuất giao của 37 khả năng cá nhân intrinsic **đã tồn tại** cho cohort Employee hoạt động; danh sách legacy bypass được đóng băng riêng để so sánh, không có intrinsic bypass trong engine V2 và không tự thêm permission Personal tương lai vào baseline. Không mặc định cấp quyền quản lý, Review, SharedView hay SharedCreate.

| Module mặc định đề xuất | Actions |
| --- | --- |
| PersonalDashboard | View |
| PersonalProfile | View, RequestChange |
| PersonalProfileChanges | View |
| PersonalSchedule / PersonalAttendance | View mỗi module |
| PersonalContracts | View, Download |
| PersonalLeave / PersonalOvertime / PersonalAttendanceExplanation | View, Create, Cancel, Download mỗi module |
| PersonalNotifications | View, Edit, Subscribe |
| PersonalWorkGroups | View, Create, Edit, Delete |
| PersonalWorkTasks | View, Create, Delete, Progress, Checklist, Comment, Attach, Download, SubmitResult, SavePreference |

Khi bỏ một default sau này, role grant hoặc user allow vẫn có thể giữ quyền theo thứ tự ưu tiên V2. Vì vậy đề xuất không được hiểu là mọi thao tác cá nhân chỉ có một nguồn default; Preview cần giải thích nguồn trước khi thu hồi.

### Hai lớp báo cáo chênh lệch

**Lớp khả năng đích:** 5 × 148 = **740 quyết định**. Kept=582, Denied=158, Added=0, Lost=0, ScopeChanged=0 trên dữ liệu hiện tại và tập probe đã định nghĩa. Không có xung đột Education/deny/dependency làm đổi quyết định hiện tại; các ca này đã được kiểm thử bằng fixture riêng.

| Alias tài khoản | Giữ được phép | Giữ từ chối | Thêm | Mất | Đổi scope |
| --- | --- | --- | --- | --- | --- |
| account-A5B560F0 (SA) | 112 | 36 | 0 | 0 | 0 |
| account-683FE7C9 | 115 | 33 | 0 | 0 | 0 |
| account-2DAFE930 | 78 | 70 | 0 | 0 | 0 |
| account-41533A1C | 138 | 10 | 0 | 0 | 0 |
| account-070AD222 | 139 | 9 | 0 | 0 | 0 |

Alias được băm từ ID; ID và role tương ứng chỉ lưu trong artifact cục bộ. SA không gắn Employee nên không có các thao tác cá nhân cần Employee hoạt động, dù có đặc quyền quản lý.

**Lớp mã cũ:** 645 dòng riêng, Kept=474, Added=41, Lost=29, Denied=101. Đây là GetScopeAsync của mã cũ so với mã đích liên quan, **không phải** thêm/mất thao tác thực tế: alias cá nhân trước đây có thể bị từ chối ở PermissionService nhưng controller vẫn bypass; SA có scope theo mã cũ nhưng không đủ điều kiện owner/Employee của trang cá nhân; hai mã được retire. Với mã tách, lớp này xét có mã đích liên quan được cấp, còn từng mã mới được báo độc lập ở lớp 740 dòng. Không dùng con số 41/29 để phê duyệt cutover thay cho phân tích khả năng/endpoint.

**Giới hạn:** baseline đã kiểm chứng quyền lõi, scope và bypass cá nhân được kiểm kê, chưa chứng minh parity đầy đủ 221 endpoint/GET/POST/file/export, workspace/task relationship, workflow flags, người được gán/bước/trạng thái hoặc notification đích. ScopeGained/ScopeLost là số probe chênh lệch, không phải số bản ghi nhân sự thật. Không đủ cơ sở bật engine chỉ dựa trên Added/Lost=0.

### Idempotence, transaction, audit và rollback

Apply-test cần hash kế hoạch đã rà soát, actor SA nguồn hiện tại và danh sách acknowledge từng issue. Blocker không thể được bỏ qua bằng acknowledge. Trước ghi, kiểm source checksum, phiên bản mapping, catalog ID và **tái tính planner** để chặn payload tự sửa/tự hash. Kế hoạch không hợp lệ, nguồn thay đổi, actor không phải SA, role/scope sai hoặc target đã có cấu hình khác đều bị từ chối.

Transaction Serializable và sp_getapplock theo database serialize các executor. Grant/default/scope/singleton/policy/batch/item/audit commit cùng transaction. Journal dùng AuthV2BackfillBatches/Items với BeforeJson/AfterJson/PlanHash/acknowledged issue IDs; audit ở AuthV2AuditLogs.

Chạy lại cùng plan và trạng thái sau batch còn nguyên trả cùng BatchId, không nhân đôi grant/audit/version. Nếu đã thu hồi/sửa quyền hoặc PolicyVersion thay đổi sau batch, chạy lại từ chối thay vì tái cấp theo plan cũ.

Rollback chỉ có trên DB thử: kiểm fingerprint cấu hình và version còn đúng AfterJson, BeforeJson xác nhận cấu hình ban đầu rỗng; xóa những row cấu hình V2 do batch khởi tạo, **không xóa dữ liệu quyền cũ/Identity/nghiệp vụ/catalog/batch/item/audit**. PolicyVersion tăng đơn điệu; rollback lặp là no-op. Apply sau rollback tạo generation mới. Không có force rollback ghi đè thay đổi V2 mới.

### Kiểm thử và diễn tập SQL

| Kiểm tra | Kết quả |
| --- | --- |
| Build solution Release, 5 projects | Đạt, 0 warning / 0 error |
| Backfill offline | 25 kiểm tra đạt |
| Kiểm artifact live bằng bản planner cuối, không kết nối DB | Thêm 2 kiểm tra fingerprint/recompute plan; tổng lần offline này 27 đạt |
| Backfill SQL tổng hợp | 20 kiểm tra SQL + 25 offline chung = **45 đạt** |
| Replay chính snapshot live đã ẩn thông tin cá nhân | 8 kiểm tra replay + 25 offline chung = **33 đạt** |
| AuthorizationV2Tests | 130 kiểm tra đạt |
| SchedulingTests / AttendanceTests / WorkRequestNotificationTests | Đạt, exit 0 |
| EF has-pending-model-changes | Không có thay đổi model chưa nằm trong migration |
| git diff --check | Đạt |

Database thử tổng hợp: **HRM_AuthorizationV2Test_20261203_26a356b0**. Đã kiểm chứng Education-only role không mở Employees cho thành viên tương lai, deny merge/intrinsic, dependency không tự mở View, scope Branch+Department, sai hash/actor/ack/source/payload; fault injection sau SaveChanges rollback hết config/journal/audit/version; hai Apply đồng thời chỉ một batch; quyết định persisted đúng Dry Run; rollback/idempotence/generation mới; drift sau backfill chặn rollback và re-apply. Test giữ lại trạng thái drift cố ý cuối cùng, không phải cấu hình mẫu đã được duyệt để dùng thật.

Database diễn tập snapshot live: **HRM_AuthorizationV2Test_20261203_18c96ce6**. Importer chỉ dùng trong test, sao chép ID/quan hệ auth, đổi tên/username thành tổng hợp, không có password/email/security stamp thật hoặc dữ liệu hồ sơ. Source fingerprint và plan hash khớp HRM_DB. Apply khớp đúng proposal; **740 quyết định persisted khớp Dry Run**; chạy lại idempotent; rollback đưa cấu hình V2 về rỗng, giữ journal/audit, legacy source không đổi. Acknowledge issue tự động trong rehearsal **không phải phê duyệt production**.

Hai database thử được tạo mới, không restore dữ liệu nhân sự thật và không bị drop/cleanup. EnsureCreated tạo schema từ model hiện tại trên DB thử; không coi đây là diễn tập dựng lại toàn bộ chuỗi migration lịch sử.

### Khả năng thu hồi AddWorkPolicies

Chưa tìm được source đáng tin cậy cho `20261130014814_AddWorkPolicies`. Đã kiểm tra:

- File hiện tại và repo lân cận bằng rg.
- Tất cả local/remote refs hiện có, stash/reflog và git log full-history theo tên file; tìm thay đổi chứa MigrationId bằng git log -S.
- git fsck read-only: các commit không còn được tham chiếu và blob rời nhỏ hơn 2 MiB; không có candidate chứa MigrationId hoặc class AddWorkPolicies. Không dùng --lost-found, không sửa .git.
- GitHub code search trên repo hiện kết nối: không có kết quả; API lịch sử commit của đường dẫn migration trên default branch trả mảng rỗng. Đây không phải khẳng định đã tìm mọi commit/archive ngoài các nguồn truy cập được.

EF history chỉ lưu MigrationId/ProductVersion, không đủ khôi phục Up/Down/Designer gốc. Không tạo migration giả, không sửa lịch sử DB và không suy DDL từ schema hiện tại rồi gọi là bản gốc. Nếu cần hoàn thiện khả năng dựng database từ đầu phải tìm bản lưu source/commit/archive khác hoặc lập migration tương thích trong nhiệm vụ riêng có đối chiếu; backfill hiện tại không chạy migration này nên chưa bị chặn bởi việc thiếu file.

### File thay đổi, artifact và việc tiếp theo

Nguồn mới:

- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/LegacyPermissionMapV2.cs`: 129 mapping và baseline bypass cũ cố định.
- `BackfillSnapshotV2.cs`, `LegacyBaselineV2.cs`, `BackfillPlannerV2.cs`, `BackfillExecutorV2.cs` trong cùng thư mục: snapshot/hash, baseline, kế hoạch/delta và giao dịch/journal/rollback test-only.
- `tools/NhatTanHRM.AuthorizationV2.Backfill/`: csproj, Program, README.
- `tests/NhatTanHRM.AuthorizationV2.BackfillTests/`: csproj, Program, ReplaySnapshotFixture.
- `NhatTanHRM.slnx` thêm tool/test project; tài liệu tiến độ này được cập nhật.

Artifact trong `artifacts/authorization-v2-backfill/`, bị gitignore: source.json, mapping.json, plan.json, summary.json, permission-deltas.csv, test-database.json, replay-database.json, sql-tests.log, replay-tests.log, regression-results.json. Không commit snapshot ID/grant thật; tài liệu chỉ dùng alias và số tổng hợp.

Cần rà soát 22 issue và 37 default đề xuất; đối chiếu endpoint/business/assignment thực tế, source migration thiếu và kế hoạch cutover riêng. Chưa có phê duyệt ghi backfill thật; executor hiện vẫn chặn production. Chưa thay Controller/Sidebar/PermissionService, chưa kích hoạt V2, chưa sửa hai nhánh workflow hoặc cấu hình người duyệt chi nhánh. Không có dữ liệu backfill thật được ghi vào HRM_DB và không commit/push.

## Review endpoint và Shadow Mode — 03/12/2026

### Phạm vi hoàn thành và điều kiện chưa đạt

Người dùng đã chấp thuận bộ 37 DefaultPermissions cá nhân và cho phép ghi HRM_DB **khi mọi chênh lệch đã được giải quyết**. Planner hiện dùng đúng tập 37 đã duyệt, không phụ thuộc việc database đang có nhân viên hay không. Đây là đề xuất dữ liệu cấu hình; engine không thêm bypass cá nhân. Production chưa có các dòng defaults này.

Đã rà soát từng issue trong danh sách 22 issue giai đoạn 3 tại [AUTHORIZATION_V2_MAPPING_REVIEW.md](AUTHORIZATION_V2_MAPPING_REVIEW.md). Hai sửa đổi quan trọng:

- `Employee.DeleteDocument`: filter cũ gặp `Contains("delete")` trước, nên nguồn thật là `Employees.Delete`. Bỏ mở rộng từ `Employees.Edit`; tách `Employees.Delete → Delete + DeleteDocument`.
- `LeaveManagement.Type` GET/POST: filter cũ phân loại `type` là View; tạo/sửa loại nghỉ đi từ `LeaveTypes.View`, không từ alias `LeaveTypes.Edit`. Alias Edit không tự cấp mã mới.

Các split còn lại được đối chiếu với action tạo/sửa/xóa hiện có, không thêm CRUD chưa tồn tại. GET Device giữ View; POST phân Create/Edit theo Id; DeleteDevice tách Delete. WorkManagement xem theo creator hoặc assignee nhưng xóa theo creator; nhóm cá nhân giữ owner. Review không tự sửa controller hoặc workflow. Cập nhật các dòng thiết kế mâu thuẫn với kết quả đọc source.

**Chưa hoàn tất resource resolver cho toàn bộ 221 endpoint.** Các family còn trả `Indeterminate/BusinessResolverPending`: Branch, Candidate, Department, Explanation, Inbox, ManagedAttendance, MyWork, ProfileReview, Request, Schedule, Shift, WorkManagement, WorkReports. Một số operation trong family đã có resolver cũng còn pending: Employee Create POST, Contract Create/Edit POST, Notification Open kiểm tra quyền đích. Không được hiểu SupportedFamilies là chứng nhận parity hoàn chỉnh.

Do đó chưa chạy apply-production hoặc rollback-production, chưa tạo backup mới cho backfill và chưa ghi dữ liệu backfill vào HRM_DB. Đây là chưa hoàn thành phần triển khai/kiểm chứng, không phải cần người dùng chấp thuận lại 37 defaults hay cấp lại quyền ghi DB đã cho phép có điều kiện.

### Registry và observer

- Embedded manifest gồm đúng **221 declaration MVC**, khóa Controller/Action/HTTP verb; reflection đối chiếu action thực tế, bao gồm ActionName alias Renew/Terminate POST. Unknown endpoint không nhận policy mặc định. ANY là wildcard, explicit verb được ưu tiên.
- Policy template dùng allowlist action tường minh, không suy quyền bằng Contains(action). Hash registry bao gồm khóa và policy thực thi, không bao gồm ghi chú Design/Source.
- Resolver đã có nhánh Account/System/Home/Personal/Profile/Employee/Education/Contract/Catalog/Accounts và các nhánh Attendance, CatalogForm, LeaveCatalog, Notifications. Đọc chủ sở hữu tài liệu/học vấn/hợp đồng từ database; không tin parent ID của client. Thiết bị kiểm tra chi nhánh cũ và đề xuất, máy chưa đăng ký giữ All. Event resolution đọc event và nhân viên đích; Reprocess đọc mapping, không nhầm thành device ID. Chỉ đọc metadata, không đọc khóa máy hoặc nội dung file.
- Dependency View/Download/Export đi qua engine chung; Company boundary giữ với collection/catalog chưa chuyển query filtering. OwnDepartment của engine kiểm tra đồng thời BranchID và DepartmentID.
- Giữ tương thích SA-only cho DeviceStatuses và OvertimeTypes: filter cũ sinh mã Manage không được seed. ApprovalInbox SearchReplacement/Reassign thực tế dùng Edit; không tự mở bằng Reassign.
- Global `AuthorizationShadowFilterV2` chạy trước các action filter cũ. Không gán Result, không thay principal/argument/status, gọi next đúng một lần. Observer lỗi không chặn nghiệp vụ; exception của action vẫn truyền nguyên vẹn. Đánh giá trước action để tránh dùng trạng thái sau thay đổi làm baseline.
- DbContext/connection/transaction/ChangeTracker riêng; interceptor chỉ nhận SELECT, từ chối NonQuery. Snapshot chỉ dùng trong một lần quan sát, không cache xuyên request. Khi chưa backfill chỉ đọc readiness và ghi V2NotBackfilled. Giới hạn thời gian observer 2 giây; có thể tắt bằng `AuthorizationV2:ShadowEnabled=false`. Không có Enforce mode.
- Log Endpoint/RegistryHash/PolicyVersion/Old/New/Outcome/Reason; không log ID tài khoản, form, đường dẫn file, bí mật hoặc SQL. Redirect/validation/error và resolver thiếu điều kiện là Indeterminate. **Match chỉ áp dụng predicate đã resolve**, không chứng minh thành công nghiệp vụ hay parity toàn hệ thống. Denial ở middleware Authorize/anti-forgery trước action filter chưa được observer này ghi nhận; chưa có kiểm thử HTTP host end-to-end.
- 221 declaration là MVC nhân viên, gồm JSON/AJAX. Observer không áp quyền nhân viên lên device API/ISUP Worker. Không sửa xác thực thiết bị, native SDK, hai nhánh workflow hoặc cấu hình người duyệt chi nhánh. Ghi chú Design trong manifest là tham chiếu bản thiết kế lúc kiểm kê; policy code và tài liệu review mới là kết quả rà soát hiện tại.

### Đường apply-production và rollback

CLI có mode riêng `apply-production`/`rollback-production`; các API ApplyAsync/RollbackAsync cũ vẫn chỉ cho database thử và từ chối HRM_DB trước kết nối. Không có force flag. File xác nhận production phải khớp PlanHash, RegistryHash, SourceFilesHash, ActorUserId và từng IssueId. Hash source bao gồm Controllers/Services/Models/Data; thay mã nguồn cần Dry Run mới.

Cổng production kiểm tra bộ 37 defaults, issue chưa review, delta quyền/phạm vi và family resolver còn thiếu **trước backup/ghi DB**. Hiện cổng resolver luôn chặn. Không tự acknowledge 22 issue vì đã có tài liệu review.

Đã xây dựng đường backup FULL COPY_ONLY/CHECKSUM/COMPRESSION vào file mới và RESTORE VERIFYONLY; msdb chứng minh backup hoàn tất/không damaged/có checksum. Pin server `Hoang`, DB `HRM_DB`, không pending migration; chỉ chấp nhận lịch sử thiếu source AddWorkPolicies đã biết. Không tạo hoặc chạy migration. Permit chỉ tạo nội bộ sau backup, ràng buộc plan/registry/backupset, hết hạn 30 phút; không tin receipt JSON để cấp permit. Source/plan được tính lại trước backup và trong transaction trước ghi.

Apply/Rollback dùng chung core transaction Serializable, sp_getapplock, audit/journal, idempotence và drift guard đã kiểm thử. Audit production gắn backupset ID. Rollback chỉ xóa cấu hình V2 của batch khởi tạo khi fingerprint trước/sau/version còn khớp, giữ catalog/audit/journal và toàn bộ dữ liệu cũ. Không tự restore toàn database.

**Đường backup/permit production mới chưa được chạy end-to-end, chưa đủ điều kiện gọi là công cụ production đã nghiệm thu.** Cần kiểm thử backup thất bại/receipt hết hạn/hash drift/history ngoài phạm vi/restore verification trên database diễn tập được phép trước khi mở gate. Không thực hiện backup production chỉ để vượt gate chưa hoàn thành.

### Dry Run và kiểm thử

Dry Run cuối: `2026-12-03T16:19:14.6502799Z`, chỉ SELECT HRM_DB:

| Kiểm tra | Kết quả |
| --- | --- |
| Source checksum | A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB |
| Plan hash | 3B3121D594AE8296E3C66CA5EA81109D32A200D8F9339A8A91CE8EA3AC8A8F74 |
| Registry hash | 4F9566340CE7C43B388594CBF6A7012443A54FC5D62DDA525CD2D98B95AB6640 |
| Source files hash | 2C80C4DBCD943FC04A4A4E7638DE80F2D044394C0A6C564E54F19DD301B7D9CB |
| Legacy checks so với PermissionService thật | 645 khớp |
| Target decisions | 740: 582 Kept, 158 Denied; 0 Added/Lost, 0 scope changes |
| Raw old-code report | 470 Kept, 33 Lost, 41 Added, 101 Denied; khác target capability vì alias/bypass/retire |
| Kế hoạch | 37 defaults, 280 role grants, 66 overrides, 5 scopes |
| Issue kỹ thuật | 0 structural blocker, 20 SplitReview + 2 Retired; không tự acknowledge |
| HRM_DB V2 configuration/audit/batches/items | 0; trước/sau và legacy fingerprint không đổi |

Raw-code delta không phải endpoint parity; không dùng số 0 target delta để bỏ qua assignment/workflow/ownership. Plan cũ không còn hợp lệ sau sửa mapping/version.

Validation:

- `dotnet build NhatTanHRM.slnx -c Release --no-restore`: thành công, 0 warning, 0 error.
- Engine/model/migration tests: **130 PASS**, không kết nối DB.
- Backfill tests + validate source/plan + SQL fixture: **67 PASS** (38 offline gồm artifact checks, 29 SQL). Database cuối giữ lại `HRM_AuthorizationV2Test_20261203_5a0fa6db`. Gồm observer lỗi vẫn giữ Forbid/exception và next một lần; JSON 403 được nhận là deny; SELECT INTO bị chặn; EF store SELECT hoạt động và EF write bị chặn trước DB, tài khoản vẫn active; registry khớp MVC; mapping DeleteDocument/LeaveTypes; production gate không thể vượt bằng acknowledge; document forged parent; device GET View, before/after branch; OwnDepartment cross branch; transaction/concurrency/idempotence/rollback/drift. Test chặn EF write ban đầu kỳ vọng exception trực tiếp; đã sửa để kiểm tra DbUpdateException bọc đúng lỗi interceptor và chạy lại thành công trên fixture mới. Các fixture trước cũng giữ lại, không xóa.
- Replay snapshot quyền hiện tại trên database mới: **42 PASS**, gồm đủ 740 persisted decisions, idempotent apply, rollback giữ audit và legacy fingerprint. Database giữ lại `HRM_AuthorizationV2Test_20261203_839b01ba`, dữ liệu nhận diện nhân sự thay bằng synthetic, không password/email.
- SchedulingTests, AttendanceTests (gồm parser/ISUP/device compatibility), WorkRequestNotificationTests đều exit 0. Có NU1900 khi NuGet audit trong sandbox; đã restore lại có mạng thành công cho ba project và ISUP Worker. Không chạy ApprovalWorkflowTests vì bộ đó ghi HRM_ExplanationTest; chưa có regression SQL mới cho cả hai nhánh workflow trong thay đổi này.
- Không khởi động web/seeder, không áp migration, không xóa database thử, không commit/push.

### File thay đổi và việc còn thiếu

File sửa: Program.cs (chỉ thêm Shadow filter), NhatTanHRM.csproj (embed registry); Backfill/LegacyPermissionMapV2.cs, LegacyBaselineV2.cs, BackfillPlannerV2.cs, BackfillExecutorV2.cs; tool Backfill Program.cs/README.md; BackfillTests/Program.cs; docs/AUTHORIZATION_V2_DESIGN.md và tài liệu tiến độ.

File mới: Backfill/ProductionBackfillSafetyV2.cs; Endpoints/endpoint-manifest.json, EndpointRegistryV2.cs, EndpointResourceResolverV2.cs, AuthorizationShadowFilterV2.cs; docs/AUTHORIZATION_V2_MAPPING_REVIEW.md. Đường dẫn Backfill/Endpoints nằm dưới src/NhatTanHRM.Web/Services/AuthorizationV2. Artifact source/plan/summary/mapping/original-22-issues chỉ lưu trong artifacts bị gitignore.

Việc phải tiếp tục trước production tại thời điểm báo cáo trước: hoàn thiện resolver/predicate cho các family và operation pending; kiểm thử assignment người nhận/người duyệt, branch approver configuration và cả hai workflow, file/notification destination/export/batch schedule; kiểm tra HTTP Shadow với denial trước action và lỗi logging/store; nghiệm thu backup/permit/rollback production trên database diễn tập; xử lý/đánh dấu từng delta/issue của plan mới bằng chứng tương ứng. Kết quả tiếp quản dưới đây thay thế danh sách pending family trong mục cũ.

## Tiếp quản giai đoạn 4 — resolver và HTTP

Nhánh `refactor/authorization-v2`, working tree sạch lúc tiếp quản. Đã đọc thiết kế, tiến độ, mapping review và khảo sát V1. `docs/AUTHORIZATION_REFACTOR.md` không tồn tại trong repo này; bản được thiết kế tham chiếu thực tế ở `../HNNhattanV2/docs/AUTHORIZATION_REFACTOR.md` đã được đọc, không sao chép hoặc thay nội dung repo bên cạnh.

### Resolver đã bổ sung

- Branch, Department, Candidate, Shift, Schedule, ManagedAttendance, WorkManagement, WorkReports, MyWork, Request, Explanation, ProfileReview và Inbox đều có dispatch rõ ràng. Test đi qua đủ 221 declaration, không phát ra mã ngoài catalog hoặc lý do `BusinessResolverPending`. Đây là kiểm tra dispatch, **không phải 221 kịch bản HTTP thành công/parity**. Input thiếu/form thiếu vẫn trả Indeterminate hoặc Deny tương ứng.
- Employee Create/Edit đọc đúng `EmployeeEditViewModel.Employee`; edit kiểm id và đồng thời resource trước/sau, kể cả khi chi nhánh mới null. Contract Create đọc `model.Contract.EmployeeID`; Contract Edit chỉ dùng owner đã lưu vì controller cố định EmployeeID này và bỏ qua giá trị client.
- Candidate Create kiểm mọi chi nhánh gửi lên; Edit giữ cả chi nhánh cũ và mới. Các action ứng viên hiện hữu và collection/catalog chưa lọc query giữ Company boundary. Schedule Plan/SaveBatch/History giữ trần All cho toàn bộ thao tác, không giả định chỉ vài dòng batch đã được cho phép. Chưa chuyển query nghiệp vụ sang V2.
- ManagedAttendance giữ giới hạn All/OwnBranch/CustomBranches, Details đọc nhân viên từ DB. WorkManagement View cho creator **hoặc** assignee, Delete chỉ creator; nhánh OR không vượt User Deny và OwnDepartment vẫn cần cặp branch/department của resource.
- MyWork kiểm creator/assignee/reviewer/participant/collaborator, workspace của actor và chủ nhóm riêng; attachment/checklist đọc bản ghi cha từ DB. Create kiểm từng người nhận/người nghiệm thu ngoài bản thân bằng WorkTasks.Assign riêng. ChangeStatus chọn Progress/Review theo trạng thái và quan hệ. Validation thời gian, nội dung, file, child/status chi tiết vẫn thuộc action cũ.
- Request/Explanation/ProfileReview tách Personal/Management/Assigned. Kind được đọc từ DB đối với request tồn tại, action quyết định dùng allowlist, chủ đơn không tự duyệt. Workflow xử lý cần pending và đúng bước/đúng UserId/EmployeeId; lịch sử chỉ đọc đúng bản ghi được gán. Assigned giữ View và quyền thao tác/Approve-or-Reject, không bỏ qua User Deny. Cancel workflow chỉ requester. File giải trình đi qua request cha; Create đi qua schedule thuộc actor.
- Inbox chuyển người duyệt/search dùng `ApprovalWorkflows.Edit` + branch instance theo source hiện tại. Queue mô tả các đường quyền từng loại; workflow service tiếp tục giữ validation/reassignment/audit thực tế.
- Notifications Open dùng View + Edit, kiểm owner chưa xóa và resolve đích qua registry, không phát mã không tồn tại `PersonalNotifications.Open`. Update/ReadAll cũng cần View + Edit. Open của controller cũ chỉ redirect và đánh dấu đọc; quyền đích được kiểm ở request tiếp theo. Dự đoán gộp quyền đích không được coi là parity của riêng redirect.

### Bằng chứng HTTP và giới hạn

Thêm `AuthorizationShadowBoundaryMiddlewareV2` sau routing, trước authentication/authorization. Middleware chỉ ghi nhận 400/401/403 xảy ra trước action filter; không suy kết quả V2, luôn Indeterminate. Action filter đánh dấu request đã vào observer để tránh log trùng, không coi view trả về với ModelState lỗi là Match. Không có mode Enforce.

HTTP tests dùng Kestrel loopback với controller probe trong test assembly, cookie/identity giả cho fixture, key ring ephemeral và cổng động. Không chạy Program/seeder/worker của website. Đã kiểm 401, role 403, anti-forgery 400, body thành công, JSON 403, redirect, exception; bật/tắt Shadow và lỗi cấu hình/store/logger không thay status/body/Location, action chỉ chạy một lần. Trên SQL fixture đã backfill, observer thật đọc state qua SELECT-only context và ghi được Match/Difference mà không thực thi dự đoán.

**Chưa phải HTTP end-to-end của controller nghiệp vụ thực tế** với POST hợp lệ, hai nhánh workflow, branch approver configuration, file thật, export và batch schedule. SQL resolver tests kiểm quan hệ/permission, không thay cho commit nghiệp vụ và concurrent workflow tests. Các giới hạn này vẫn chặn production.

### Điều kiện production và Dry Run mới

Thêm `PendingSafetyEvidence` trong code gate, kiểm trước backup/ghi DB, không nhận waiver từ JSON/CLI. Còn ba nhóm: `NotificationDestinationHttpParity`, `AssignedAndLegacyWorkflowHttpParity`, `ProductionBackupPermitRestoreRehearsal`. Dry Run xuất cả danh sách này; không được dùng riêng `UnresolvedEndpointFamilies=[]` để kết luận production ready. 22 mapping issue vẫn chưa acknowledge; không tạo file chấp thuận production tự động.

Dry Run `2026-12-03T16:50:32.1889235Z`, chỉ SELECT HRM_DB:

| Chỉ tiêu | Kết quả |
| --- | --- |
| Source checksum | `A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB` |
| Plan hash (mapping/grants không đổi) | `3B3121D594AE8296E3C66CA5EA81109D32A200D8F9339A8A91CE8EA3AC8A8F74` |
| Registry `endpoint-4.2` hash | `EA41D6D56A833BDDCFE32A0B22AC9DC4F6FE0684B7F90A9A050F3CD928507630` |
| Source files hash | `BBB1566C2E511ACC7BC9BD5C916D347D2DC21B58833B597EF37C8D3FE90E1527` |
| Legacy PermissionService | 645 kiểm tra khớp |
| Target capability | 740: 582 Kept, 158 Denied, 0 Added/Lost, 0 scope changes |
| Kế hoạch | 37 defaults, 280 role grants, 66 overrides, 5 scopes; 20 SplitReview + 2 Retired |
| HRM_DB V2 config/audit/batch/item | Tất cả 0; before/after và legacy fingerprint không đổi |

Plan hash chỉ hash nội dung mapping/grants nên có thể giữ nguyên trong khi registry/source thay đổi. Bất kỳ approval cũ chứa registry/source hash trước đây đều không hợp lệ cho checkout này. Không chạy apply-production/rollback-production, backup production hoặc migration.

### Kiểm thử phiên tiếp quản

- `dotnet build NhatTanHRM.slnx -c Release --no-restore --nologo`: đạt, 0 warning/error.
- AuthorizationV2Tests: **130 PASS**.
- AuthorizationV2.BackfillTests trên database mới `HRM_AuthorizationV2Test_20261203_8bb90f13`: **163 PASS**, gồm offline, HTTP probe, SQL resolver, đủ 221 dispatch, file parent/forged owner, assigned hiện tại/lịch sử/Deny, workflow schema flag, giải trình/hồ sơ/inbox, backfill transaction/concurrency/idempotence/rollback/drift và HTTP observer dùng state đã backfill. Database fixture được giữ lại.
- Replay source/plan Dry Run mới: **62 PASS** trên `HRM_AuthorizationV2Test_20261203_431d9475`, đủ 740 persisted decisions, source/plan fingerprint, idempotent apply và rollback giữ legacy/audit/journal; dữ liệu nhận diện dùng synthetic, không password/email. Database giữ lại.
- SchedulingTests, AttendanceTests, WorkRequestNotificationTests: exit 0. Không sửa controller/workflow/service phân quyền cũ.
- ApprovalWorkflowTests hiện hữu trên `HRM_ExplanationTest`: **40 PASS**, dữ liệu thử rollback trong transaction; gồm cấu hình branch/default/override, liên cơ sở, một/hai cấp, snapshot, đổi người duyệt, thu hồi quyền, rowversion, file và hiệu ứng cuối của đủ bốn loại đơn. Đây là hồi quy workflow service và final-approval, không phải HTTP của các action nghiệp vụ. Project có NU1900 từ assets cũ khi build; restore có mạng được phê duyệt đã hoàn tất lại thành công.
- Có các lần test fixture không đạt do FileSize thử bằng 0 vi phạm CHECK, HTTP verb thử của OvertimePreview sai và lần đầu cấu hình host chưa đăng ký MVC views cho anti-forgery. Đã sửa test và chạy lại bộ hoàn chỉnh thành công. Lỗi SQL encryption trong sandbox đã được chạy lại ngoài sandbox với phê duyệt, không nới cấu hình mã hóa production.
- `git diff --check`: đạt. Không commit/push, không xóa database thử hoặc bảng cũ, không kích hoạt V2.

Việc còn lại để nghiệm thu giai đoạn 4/production: chạy HTTP trên các action nghiệp vụ thực tế cho owner/management/assigned và cả hai nhánh workflow; kiểm dữ liệu trả về/side effect/CSRF/concurrency, gồm branch approver configuration và đủ các đích thông báo, file/export/batch; diễn tập backup thất bại/VERIFYONLY/restore thật/permit expiry/hash-history drift cùng rollback trên DB thử; review từng issue/delta của artifact hiện hành bằng bằng chứng cụ thể. Chỉ sau đó mới bỏ từng gate đã có bằng chứng, Dry Run/backup mới và xét ghi HRM_DB theo ủy quyền có điều kiện hiện có.

## Nghiệm thu giai đoạn 4 — 04/12/2026 (UTC+07)

Tiếp tục từ working tree sạch trên `refactor/authorization-v2`. Không viết lại Engine, Registry, Resolver, controller, workflow, sidebar hoặc PermissionService cũ.

### Bằng chứng hoàn tất ba nhóm

Project mới `tests/NhatTanHRM.AuthorizationV2.Phase4Tests` host bằng Kestrel loopback cổng động, nạp controller/Razor thật từ assembly ứng dụng, đầy đủ filter cũ và Shadow. Authentication fixture đọc Identity SQL tổng hợp, anti-forgery thật, kho file riêng trong artifacts, key ring ephemeral. Không gọi Program/seeder/worker website. Test từ chối dùng DB có sẵn hoặc tên ngoài allowlist `HRM_AuthorizationV2Test_yyyyMMdd_random8`.

- `NotificationDestinationHttpParity`: Open và GET action đích thật cho WorkRequest, ProfileReview, PersonalProfileRequest, PersonalContract, PersonalSchedule, WorkTask, ExpiringContracts, AttendanceExplanation; kiểm ownership, trạng thái read và owner/assigned/file. HTTP log không có Difference chưa review hoặc ObserverError.
- `AssignedAndLegacyWorkflowHttpParity`: lưu cấu hình bốn loại đơn theo branch bằng HTTP; từ chối quản lý branch ngoài scope; gửi đơn nghỉ/tăng ca/giải trình; duyệt hai cấp cho cả bốn loại, gồm hồ sơ; cấm chủ tự duyệt, sai cấp, bước cũ; phân công liên branch, lịch sử, thu hồi Reject, hai POST duyệt cuối đồng thời và thử lại không nhân đôi. Nhánh legacy tạo đơn không instance và reject đúng trạng thái. Kiểm hiệu ứng: chưa áp dữ liệu ở cấp một, cấp cuối ghi quantity nghỉ, 60 phút tăng ca, field hồ sơ và giờ chấm giải trình. HTTP file thật, forged parent, tải sai owner, XLSX, batch lịch nhiều branch, batch lỗi không lưu một phần, grid/history. Các test service/model cũ tiếp tục giữ phạm vi phụ thuộc đã có.
- `ProductionBackupPermitRestoreRehearsal`: cùng mã Prepare/Verify và core transaction executor của production, entry point rehearsal chỉ internal và bắt allowlist test DB. Permit gắn database, plan, registry, source hash, backupset và thời hạn; public production API từ chối permit thử. Backup FULL COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY, đọc msdb; thử path lỗi, receipt hết hạn/tương lai, plan/registry/source-file hash sai, file mất, backupset sai, history ngoài phạm vi và source drift. Restore thật sang DB mới/file mới, không REPLACE; fingerprint cấu hình V2/quyền cũ khớp; rollback có permit/idempotence/audit/journal và reapply generation mới giữ dữ liệu nghiệp vụ.

Lượt nghiệm thu cuối: **206 PASS**, database giữ lại `HRM_AuthorizationV2Test_20261204_af619d86`; restore giữ lại `HRM_AuthorizationV2Test_20261203_c821f653` (tên ngày UTC). Backup rehearsal #1005 và receipt nằm trong artifacts. Thêm source proof kiểm lại trước/sau backup và trước/trong transaction ghi; không đọc permit từ JSON. `PendingSafetyEvidence=[]`, ba tên nhóm chuyển sang `CompletedSafetyEvidence`; không có flag force hoặc waiver JSON.

### Rà soát 22 issue

Mỗi IssueId được kiểm riêng bằng expected mapping độc lập, grant role nguồn và tập grant đích của plan; các action tương ứng đã chạy HTTP thật: DeleteDocument dùng Delete, CRUD thiết bị, Create/Edit mapping, holidays, loại nghỉ từ View, patterns, shifts, nhóm cá nhân, WorkManagement View/Delete, hồ sơ cá nhân. Administration.View retire vẫn giữ Admin.Index chỉ SA; WorkReports.Export retire vì không có endpoint. 20 SplitReview + 2 Retired đều `ReviewedPass`; không thêm quyền/endpoint để làm mất issue. Report vẫn giữ issue để audit, file xác nhận chứa đúng 22 ID đã review cùng plan/registry/source hash và checksum bằng chứng.

Artifact: `artifacts/authorization-v2-phase4/checks.json`, `mapping-issue-evidence.json`, mỗi fixture có `evidence/http-shadow.json` và `backup-rehearsal.json`. File xác nhận `artifacts/authorization-v2-backfill/production-approval.json` được tạo sau khi mọi test đạt và xác minh tập IssueId bằng đúng report. Đây là thực hiện ủy quyền backfill có điều kiện hiện hành, không lấy acknowledge của fixture làm chấp thuận production.

### Dry Run và regression trước production

Dry Run chỉ SELECT: `2026-12-03T17:22:28.2859273Z` (04/12 giờ Việt Nam). Source checksum `A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB`; plan `3B3121D594AE8296E3C66CA5EA81109D32A200D8F9339A8A91CE8EA3AC8A8F74`; registry `EA41D6D56A833BDDCFE32A0B22AC9DC4F6FE0684B7F90A9A050F3CD928507630`; source files `519579B01C6100FEB87B7CB167E3910DD6C079630A10FCAD7ADEF3519CBF025F`. Source proof nay gồm thêm Program.cs/Properties ngoài Controllers/Services/Models/Data.

645 legacy checks khớp; 740 target decisions = 582 Kept + 158 Denied, 0 Added/Lost, 0 scope changes. Đề xuất 37 defaults, 280 role grants, 66 overrides, 5 scopes. HRM_DB V2 config/audit/batch/item vẫn 0 trước ghi.

Build solution Release: 0 warning/error. Engine 130 PASS; backfill SQL 163 PASS trên `HRM_AuthorizationV2Test_20261203_f7a71846`; replay source/plan 62 PASS trên `HRM_AuthorizationV2Test_20261203_72bdfc05`, đủ 740 persisted decisions, idempotent và rollback. SchedulingTests, AttendanceTests, WorkRequestNotificationTests đều exit 0.

Giới hạn minh bạch: đây là các kịch bản tích hợp nghiệp vụ yêu cầu cho giai đoạn 4, không phải chứng minh mọi tổ hợp input của 221 declaration hoặc bật engine để thay phân quyền cũ. Tab mặc định WorkReports.Index có lỗi EF translation sẵn có; HTTP kiểm 500 được giữ nguyên/không coi Match, tab project vẫn 200 và không có Export. Chưa sửa lỗi nghiệp vụ ngoài phạm vi đó. Dữ liệu thử ban đầu sai Draft/ReferenceId/FieldKey đã được chỉnh theo nguồn, rồi chạy trọn bộ thành công.

## Backfill production và xác minh — 04/12/2026

Sau khi tất cả kiểm thử đạt và file acknowledgement đối chiếu đúng 22 issue/plan/registry/source hash, đã gọi riêng `apply-production` trên **Hoang/HRM_DB**. Không gọi startup, seeder, migration hoặc bất kỳ endpoint ghi nghiệp vụ nào trên production.

Backup FULL COPY_ONLY + CHECKSUM + COMPRESSION vào file mới, không INIT/FORMAT/ghi đè:

```text
C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_before_AuthorizationV2Backfill_20261203T172724Z_4e978def31ff49a6b0607cb72a3c4e0d.bak
```

`RESTORE VERIFYONLY WITH CHECKSUM` thành công; backupset **1007**, VerifiedAt `2026-12-03T17:27:24.9773489Z`. Permit trong tiến trình gắn source files hash `519579B01C6100FEB87B7CB167E3910DD6C079630A10FCAD7ADEF3519CBF025F`, plan và registry đã nêu ở trên, database và backupset. Kiểm lại hash/identity/history/msdb trước và trong transaction, Serializable + application lock; không đọc permit từ receipt JSON.

Batch **`b866baf1-6f97-4930-b8e4-7c1854aa9fdd`** đã commit Applied, exit 0. Chỉ khởi tạo dữ liệu V2 và audit/journal mới. Không restore/rollback production vì không có lỗi dữ liệu; rollback đã được diễn tập trên bản restore riêng.

Xác minh bằng mode mới `verify-production`, **chỉ SELECT** với interceptor chặn ghi, transaction đọc được rollback. Lần đầu helper EF GetPendingMigrations dùng health probe ExecuteNonQuery(SELECT 1) nên bị chặn đúng; đã đổi kiểm history sang SELECT trực tiếp, không nới interceptor, rồi chạy lại thành công. Việc sửa chỉ nằm trong tool kiểm chứng, không thay engine/registry/resolver hoặc dữ liệu production.

Kết quả `2026-12-03T17:28:11.6671005Z`:

| Chỉ tiêu | Kết quả |
| --- | --- |
| Defaults / Role grants / User overrides / Scopes | **37 / 280 / 66 / 5**, khớp chính xác nội dung plan |
| Singleton SuperAdmin | Khớp duy nhất tài khoản SA nguồn theo plan, không tạo tài khoản mới |
| PolicyVersion | **1** |
| Quyết định engine từ state V2 thực đọc SQL | **740/740 khớp** |
| Batch / Item / Audit V2 | **1 / 1 / 1**, Applied, đúng plan/hash/22 IssueId, audit gắn backup production |
| Fingerprint nguồn phân quyền cũ | Không đổi: `A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB` |
| History migration | **55 dòng**, không pending/unknown ngoài AddWorkPolicies đã biết; không chạy migration |
| Thực thi Authorization V2 | **Chưa kích hoạt**; hệ cũ vẫn quyết định truy cập, Shadow chỉ quan sát |

Receipt và báo cáo: `artifacts/authorization-v2-backfill/production-backfill-backup.json`, `production-verification.json`, `production-approval.json`, source/plan/summary và mapping evidence. Không commit artifact kỹ thuật/ID nội bộ. Bộ test dùng database/file synthetic; không gửi thông báo ra ngoài, không chạy browser push/thiết bị hoặc thay cấu hình người duyệt production.

Giai đoạn tiếp theo là nhiệm vụ riêng: preview/quản trị và kế hoạch cutover nếu được giao; giữ nguyên phân quyền, bảng cũ, nghiệp vụ, workflow và chấm công hiện tại. Không thực hiện cutover/dọn schema trong giai đoạn này.

## Giai đoạn 5 — Quản trị và xem trước cấu hình, 04/12/2026

Đã triển khai ba mục **Quyền mặc định / Nhóm vai trò / Phân quyền tài khoản** tại `/AuthorizationV2`, truy cập từ thẻ trên trang quản trị SuperAdmin. Chưa thay Sidebar. Vai trò dùng các nhóm Identity hiện có; trang nhóm quản lý ma trận grant, không tạo thêm vai trò hay phạm vi trên nhóm.

- Controller yêu cầu vai trò SuperAdmin và xác minh lại singleton SuperAdmin đang hoạt động bằng Engine V2; tài khoản thường, SuperAdmin bị vô hiệu hóa hoặc không thỏa điều kiện singleton không được quản trị. Không cho sửa vai trò/tài khoản SuperAdmin cố định.
- Ma trận nhóm theo module nghiệp vụ, cột Xem/Thêm/Sửa/Xóa/Khác lấy thao tác thật từ catalog. Defaults chỉ chứa quyền đủ điều kiện mặc định. Hiển thị kế thừa từ Default/Role, Allow/Deny riêng, phụ thuộc còn thiếu; không tự cấp thêm View. Xem trước 148 quyết định bằng Engine hiện hữu và giải thích nguồn, scope, dependency. Đây là quyền cấu hình; quyền đối với bản ghi vẫn cần resource/workflow guard.
- Một biểu mẫu tài khoản lưu đúng một membership, một phạm vi chung và overrides trong cùng transaction của `AuthorizationConfigurationV2`. Kiểm tra mã quyền, vai trò hoạt động, phạm vi/chi nhánh, đối tượng được bảo vệ; một audit before/after, lý do bắt buộc và một lần tăng PolicyVersion. Đổi membership cập nhật SecurityStamp. Khôi phục mặc định chỉ bỏ Allow/Deny riêng, giữ role/scope.
- Application lock tuần tự hóa ghi cấu hình; phiên bản biểu mẫu cũ bị trả 409, không ghi đè cấu hình mới. POST dùng anti-forgery thật, backend kiểm tra lại mọi trường; trang lỗi giữ lựa chọn và thông báo tiếng Việt.
- **HRM_DB chỉ xem trước dữ liệu V2 thật**. Backend chặn toàn bộ POST trước khi mở transaction ghi, kể cả khi cố bật flag thử nghiệm. Chỉ database tên `HRM_AuthorizationV2Test_yyyyMMdd_random8` cùng flag `AuthorizationV2:Administration:EnableTestWrites=true` mới được ghi. Không có switch mở ghi HRM_DB trong giai đoạn này. Đăng ký DI chỉ phục vụ quản trị/preview, không thay bộ phân quyền cũ hay bật enforcement V2.
- Giao diện dùng layout hiện có, ba tab, tìm kiếm không dấu, phân trang, nhãn trợ năng, lịch sử gần đây và xác nhận reset. Ma trận thành thẻ ở mobile; bảng danh sách/quyền hiệu lực cuộn trong vùng riêng.

### Kiểm chứng giai đoạn 5

Project `tests/NhatTanHRM.AuthorizationV2.Phase5Tests` chạy controller/Razor thật trên Kestrel loopback và SQL fixture riêng, không chạy Program/seeder/worker. Không dùng dữ liệu nhận diện production trong fixture hoặc ảnh chụp.

| Bộ kiểm tra | Kết quả |
| --- | --- |
| HTTP quản trị trên DB mới `HRM_AuthorizationV2Test_20261204_22259901` | **66 PASS**: quyền GET/POST, CSRF, dữ liệu sai, rollback, defaults/dependency, role, tài khoản atomic, nguồn Allow/Deny, reset, stale/concurrent, bảo vệ SA, readonly |
| HTTP cấu hình thật Hoang/HRM_DB, chế độ SELECT-only | **18 PASS**: 5 GET 200, 4 POST với token thật bị 403; cố bật flag test vẫn bị chặn; fingerprint legacy/V2 trước sau không đổi |
| Chromium desktop 1440×1000 / mobile 390×844 | **26 PASS**, 5 trang, không tràn ngang toàn trang, 3 tab, tìm không dấu/không kết quả, ma trận mobile và không lỗi JavaScript |
| Engine hiện hữu | **130 PASS** |
| SQL cấu hình, DB mới `HRM_AuthorizationV2Test_20261204_12cc9823` | **29 PASS**, gồm rollback sau SaveChanges, concurrency và ràng buộc SQL |
| Backfill/Registry/Resolver, DB mới `HRM_AuthorizationV2Test_20261204_1d598df1` | **163 PASS**, manifest nghiệp vụ vẫn 221 declaration |
| Hồi quy HTTP nghiệp vụ/Shadow/backup rehearsal/mapping, DB mới `HRM_AuthorizationV2Test_20261204_2bb6dec0` | **206 PASS**, đủ ba nhóm bằng chứng giai đoạn 4 và 22 mapping issue |

Artifact cục bộ: `artifacts/authorization-v2-phase5/test-evidence.json`, `production-readonly.json`, `visual-evidence.json`, ảnh desktop/mobile và log build/regression. Script `visual_check.py` chỉ chấp nhận host loopback có metadata database thử; chạy sau mode `--serve` của test project. Font icon CDN chưa nạp được trong môi trường Chromium kiểm thử; nhãn chữ và bố cục được kiểm tra trực tiếp, không thay nguồn asset chung của website.

HRM_DB giữ **PolicyVersion=1, Audit V2=1**, fingerprint legacy không đổi. Không backup/backfill lại production trong giai đoạn 5. Không sửa Engine, Registry, Resolver, nghiệp vụ, workflow, chấm công hay schema; không kích hoạt V2, không xóa bảng cũ. Build Release solution đạt 0 warning/error, `git diff --check` đạt. Không commit/push.

Phạm vi còn lại là cutover/enforcement và quyết định cho phép quản trị cấu hình production ở nhiệm vụ riêng. Giai đoạn 5 hiện hoàn thành dưới chế độ preview production và kiểm thử ghi trên DB riêng.

## Giai đoạn 6 — Sidebar V2 preview và CRUD nhóm vai trò, 04/12/2026

Bắt đầu từ working tree sạch trên `refactor/authorization-v2`, tiếp tục kết quả giai đoạn 5; không viết lại Engine, Registry hoặc Resolver. Đã bổ sung `SidebarServiceV2` và trang `/AuthorizationV2/Sidebar/{userId}`. SuperAdmin mở preview từ trang Admin hoặc trang cấu hình/quyền hiệu lực của tài khoản. Không thay `_Layout`, `_Sidebar`, SidebarService cũ hoặc điều kiện thực thi quyền nghiệp vụ.

### Ba khu vực và nguồn quyền

- **Cá nhân:** tổng quan, hồ sơ, đề nghị thay đổi, hợp đồng, lịch/chấm công, đơn từ, công việc và thông báo. Quyền Personal vẫn chịu điều kiện nhân viên hoạt động, chủ sở hữu/quan hệ như Resolver hiện có.
- **Quản lý:** tổng quan/phê duyệt, nhân sự, lịch, chấm công, đơn từ, công việc, cơ cấu và quản lý tài khoản. Accounts CRUD nằm tại đây theo quyền; không nằm trong khu quản trị phân quyền.
- **Quản trị hệ thống:** chỉ singleton SuperAdmin hợp lệ; quyền mặc định, nhóm vai trò, phân quyền tài khoản V2 và Admin. Không lặp các trang quản trị quyền cũ trong preview.

Danh mục menu dùng route tường minh; mỗi route nghiệp vụ và route tạo dự phòng phải tồn tại trong registry GET. Service nạp state SQL V2 một lần trong transaction đọc Serializable, dùng Engine snapshot cùng `EndpointResourceResolverV2`/`EndpointAuthorizationEvaluatorV2` để xét quyền, phụ thuộc, scope và AND/OR của trang thật. Không suy quyền bằng tên action, không sử dụng CompanyOnlyListCodes của Sidebar cũ. Vẫn tôn trọng các CompanyBoundary/AllowedScopeKinds đã có trong registry/resolver giai đoạn 4; không giả định các collection cũ đã được chuyển sang truy vấn scope V2.

Mỗi chức năng chỉ xuất hiện một lần; khi không mở được danh sách nhưng có quyền mở form tạo GET thực tế, một mục tạo mới thay cho mục danh sách (không tự cấp View). Không tạo liên kết menu cho thao tác chỉ có POST hoặc form cần resource id chưa chọn. “Chờ tôi duyệt” ở khu Quản lý đòi View AND (Approve OR Reject) của đúng loại đơn cùng assignment pending tại cấp hiện tại, loại chủ tự duyệt; assignment liên chi nhánh không mở cả module. User Deny vẫn chặn; bước đã duyệt không tạo mục hàng đợi hiện tại.

Tài khoản khóa/vô hiệu hóa, nhiều role hoặc state chưa backfill không có menu. Xóa mục không được phép trước khi gom nhóm; không trả menu cha, nhóm hay khu rỗng. Trang trắng/đỏ có nhóm đóng/mở bằng điều khiển native và cùng một cây menu cho desktop/mobile. Menu trong preview là mô phỏng, không tạo phiên đăng nhập của tài khoản đích; có bảng đối chiếu endpoint/quyền và trạng thái cutover. Không thêm badge chứa dữ liệu nghiệp vụ trong preview này.

### Tạo, sửa, xóa nhóm vai trò

Các action mới `CreateRole`, `EditRole`, `DeleteRole` nằm trong controller quản trị V2 đã được bảo vệ bằng role SuperAdmin + Engine singleton, anti-forgery và no-store. Nhóm có form tên, mô tả, hoạt động và liên kết đến ma trận quyền; quyền của nhóm vẫn được sửa tại ma trận có sẵn, không thêm scope cho nhóm.

CRUD dùng `AuthorizationConfigurationV2` (partial Roles), chung transaction Serializable/application lock, kiểm PolicyVersion và ghi một audit before/after + một version. Kiểm tên trống/độ dài/tên chuẩn hóa trùng, mô tả và lý do; không cho tạo tên SuperAdmin hoặc sửa/xóa/vô hiệu hóa nhóm đó. Mã metadata sinh trên server; tạo mới không copy grant legacy/V2. Xóa phải không có tài khoản; nếu còn RolePermissions, RoleDataScopes, RoleClaims hoặc audit legacy tham chiếu thì từ chối để giữ dữ liệu cũ. Nhóm đủ điều kiện xóa được loại bỏ cùng metadata/grant V2; audit V2 giữ nguyên snapshot và mã đối tượng. Có xác nhận xóa và thông báo tiếng Việt; backend luôn kiểm tra lại kể cả nút bị ẩn/vô hiệu hóa.

Gate giai đoạn 5 được giữ nguyên: chỉ database thử theo allowlist cùng flag test mới ghi. Cấu hình thật và form CRUD production chỉ được xem trước; thêm guard cutover trước service ghi. Không chạy các action ghi trên HRM_DB.

### Chuẩn bị cutover đồng bộ — chưa cho phép kích hoạt

`AuthorizationCutoverV2` định nghĩa một bundle đích chung cho **Backend / Sidebar / ConfigurationWrites**, kèm version/hash registry; hiện tại Backend/Sidebar vẫn Legacy, ghi V2 vẫn TestDatabaseOnly. Readiness luôn `CanActivate=false` ở giai đoạn 6 và liệt kê các điều kiện còn thiếu. Program kiểm tra trước Build/seeder; chỉ chấp nhận RuntimeBundle rỗng/Legacy, từ chối RuntimeBundle khác hoặc bật riêng BackendEnabled, SidebarEnabled, ProductionWritesEnabled. Service preview và gate ghi cũng kiểm tra ranh giới này. Đây là hợp đồng chuẩn bị và chặn chuyển từng phần, chưa phải cơ chế publish/enforcement hoàn chỉnh.

Trước một nhiệm vụ kích hoạt riêng cần:

1. Hoàn thiện, nghiệm thu enforcement backend và predicate query V2 cho toàn bộ đường dữ liệu; xử lý các collection compatibility boundary còn được giữ. Không dùng việc menu xuất hiện làm bằng chứng endpoint đã enforce V2.
2. Freeze ngắn ghi cấu hình phân quyền, kiểm lại drift/baseline/backfill, singleton, đúng một role và scope; xử lý các ràng buộc Identity chuyển tiếp. Không tái sử dụng receipt/hash giai đoạn 4 sau khi source thay đổi.
3. Gắn backend, Sidebar desktop/mobile/quick link và quyền ghi cấu hình vào một deployment/bundle có source/registry/policy version được kiểm chứng. Chỉ mở ghi production khi cả backend và Sidebar dùng cùng bundle, không thêm ba cờ độc lập.
4. Diễn tập chuyển đồng bộ và rollback sau các thay đổi Default/Role/Allow/Deny/scope; bảo toàn giao dịch nghiệp vụ, không restore toàn DB để quay lại quyền cũ. Có kế hoạch invalidation/cache/security version tương ứng.
5. Chỉ publish sau khi có yêu cầu kích hoạt riêng và mọi gate đạt; giai đoạn hiện tại không có API/flag vượt readiness.

### Kiểm chứng giai đoạn 6

Project `tests/NhatTanHRM.AuthorizationV2.Phase6Tests` dùng Kestrel/controller/Razor thật và fixture SQL tổng hợp, từ chối DB có sẵn/tên ngoài allowlist; không khởi động Program/seeder/worker.

| Kiểm tra | Kết quả |
| --- | --- |
| Sidebar + CRUD + HTTP + cutover trên `HRM_AuthorizationV2Test_20261204_e5fb749f` | **114 PASS**: route registry, 3 khu, không trùng, 401/403, CSRF, tạo/sửa/xóa, thiếu ID, mô tả trống, tên trùng, stale form, audit/version, SA, nhóm có tài khoản, giữ legacy scope, quyền Create-only, User Deny, scope collection, assignment liên chi nhánh/step cũ, khóa/vô hiệu hóa/nhiều role, chặn ghi và cutover từng phần |
| Chromium 1440×1000 và 390×844 | **24 PASS**: Sidebar SA/tài khoản thường, form tạo/sửa, ba khu, đóng/mở nhóm, không trùng, không có link giả danh, readonly, không tràn ngang, không lỗi JavaScript |
| Engine hiện hữu | **130 PASS** |
| Hồi quy HTTP giai đoạn 5, DB mới riêng | **66 PASS** |
| SQL cấu hình trên `HRM_AuthorizationV2Test_20261204_077d4145` | **29 PASS**, gồm audit/rollback/concurrency và ràng buộc SQL |
| Build solution Release | **0 warning/error** |
| `git diff --check` | Đạt |

Artifact cục bộ tại `artifacts/authorization-v2-phase6/`: `test-evidence.json`, `http-tests.txt`, `visual-evidence.json`, ảnh desktop/mobile và log regression; log build `artifacts/phase6-build.txt`. Script trình duyệt chỉ chấp nhận metadata fixture loopback/test DB. Lần kiểm tra đầu bắt nhầm nút đăng xuất trong layout khi tìm submit trên form readonly; đã giới hạn selector vào vùng quản trị và chạy lại thành công. Font icon CDN vẫn chưa nạp trong môi trường Chromium kiểm thử, không thay asset chung website.

Không kết nối HRM_DB trong lượt kiểm thử giai đoạn 6. Test tên DB production chỉ dựng connection string và đọc tên catalog, không mở connection, xác nhận flag test giả không mở được ghi. Không migration, không backup/backfill production, không thay Sidebar thực thi hoặc quyền cũ, không đổi workflow/chấm công. Không kích hoạt V2, không commit/push. **Giai đoạn 6 hoàn thành trong phạm vi preview và chuẩn bị cutover; enforcement/publish production vẫn là nhiệm vụ riêng.**


## Giai đoạn 7 — Enforcement và diễn tập cutover, 04/12/2026

Mục này mô tả trạng thái lịch sử ở giai đoạn 7. Trạng thái production mới nhất nằm ở phần cập nhật giai đoạn 9 đầu tài liệu.

Đã bổ sung bundle V2 thử nghiệm đồng bộ backend, Sidebar desktop/mobile và quyền ghi cấu hình. Ở thời điểm giai đoạn 7, production vẫn Legacy; `AuthorizationRuntimeV2` từ chối bật bundle V2 trên HRM_DB. Publisher chỉ nhận database thử theo allowlist, chưa có API tự kích hoạt production.

- Identity filter chặn tài khoản khóa/vô hiệu hóa, nhiều role và endpoint chưa đăng ký trước model binding; action filter dùng Registry/Resolver/Engine kiểm tài nguyên sau binding. Giữ riêng hạ tầng Account và xác thực thiết bị. Các trang quản trị quyền cũ chuyển sang V2; POST ghi quyền cũ bị chặn khi bundle V2 hoạt động.
- PermissionService giữ chữ ký tương thích cho nghiệp vụ; nhánh V2 chỉ đọc Engine V2, không hợp grant/scope cũ. Có cache theo request; MyWork bỏ intrinsic bypass trong bundle V2. Inbox thông báo xét quyền nội dung/đích; Dashboard kiểm quyền từng nguồn dữ liệu.
- Query filter tham số hóa theo DbContext lọc nhân viên, hồ sơ, hợp đồng, tài khoản, chi nhánh, ứng viên/membership, lịch, yêu cầu và công việc ở các đường collection đã chuyển. OwnDepartment dùng đồng thời branch và department; CustomBranches không tự thêm chi nhánh nhà. Resource guard kiểm toàn bộ thay đổi batch lịch trước/sau bằng planner. SaveChanges kiểm lại scope persisted trong transaction để chặn bản ghi bị chuyển ra ngoài phạm vi sau lần kiểm tra đầu.
- Danh mục dùng chung vẫn cần All để ghi; giới hạn scope của dữ liệu thiết bị thử/mapping được giữ theo thiết kế. Không mở mọi scope bằng cách bỏ CompanyBoundary toàn cục.
- Layout chọn Sidebar/quick navigation V2 từ cùng runtime; Legacy vẫn là mặc định ở giai đoạn này. Tag Helpers kiểm link/form theo registry và kiểm nút JavaScript được gắn quyền. URL upload cũ phải khớp metadata và quyền sở hữu/phạm vi; trả private/no-store, không cho static file đi vòng bảo vệ.
- Account Create V2 gắn Employee/Self trong transaction; form sửa tài khoản không nhận thay đổi role, việc gắn role/scope đi qua quản trị V2. Unique index một membership và trigger singleton được cài chỉ trên DB thử khi publish. Đổi role dùng một UPDATE; không có khoảng remove/add làm vi phạm unique index. Chưa áp dụng DDL production ở giai đoạn 7.
- Journal cutover giữ bundle, policy version và fingerprint Legacy/V2; mismatch giữa cấu hình và journal bị chặn. Rollback chỉ ghi journal/chặn bundle, không restore DB hoặc xóa dữ liệu V2. Từ chối rollback khi có drift hoặc không chứng minh được parity quyền/scope. Đã diễn tập rollback trên cohort parity và xác minh giao dịch phát sinh sau cutover vẫn còn.
- Sửa lỗi EF của tab báo cáo công việc mặc định bằng cách sort biểu thức SQL trước khi dựng record; giữ nội dung/thống kê, không thêm endpoint Export.

### Bằng chứng kiểm thử

- Giai đoạn 7: **393 PASS** trên SQL fixture riêng, gồm HTTP workflow hai cấp của bốn loại đơn, branch approver, thông báo/đích, file, Excel, batch lịch, collection scope, mọi declaration nghiệp vụ ngoài Account infrastructure với tài khoản vô hiệu hóa, static uploads, ràng buộc một role, rollback và race scope. Kết quả này không chứng minh mọi tổ hợp input của 221 declaration.
- Hồi quy Legacy/Shadow và backup/restore rehearsal giai đoạn 4: **206 PASS**.
- Engine: **130 PASS**; SQL cấu hình: **29 PASS**; backfill/registry/resolver: **163 PASS**; quản trị giai đoạn 5: **66 PASS**.
- Chromium kiểm tra layout V2 thực thi trên desktop/mobile: bốn trang, không tràn ngang, đủ ba khu, quick navigation V2, tìm kiếm và không lỗi JavaScript. Artifact `artifacts/authorization-v2-phase7/visual-evidence.json`.
- Build Release solution đạt 0 warning/error. Kiểm thử observer dùng HttpContext không có RequestServices đã phát hiện lỗi null ở nhánh opt-in; đã sửa null guard và chạy lại 163 kiểm tra thành công.

Artifact: `artifacts/authorization-v2-phase7/test-evidence.json`, `production-readiness.json`, ảnh trình duyệt; log `artifacts/phase7-*.txt`. Các fixture chỉ dùng dữ liệu tổng hợp, không chạy Program/seeder/worker hoặc gửi push ra ngoài.

### Production và điều kiện kích hoạt tại thời điểm giai đoạn 7

Đã kiểm tra Hoang/HRM_DB bằng context SELECT-only: không drift so với plan backfill, PolicyVersion=1, audit V2=1, 55 migration history, không có cấu hình vi phạm; fingerprint Legacy vẫn A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB. Đã chuẩn bị backup FULL COPY_ONLY/CHECKSUM/COMPRESSION vào file mới và RESTORE VERIFYONLY thành công. Receipt, backupset/path, source/assembly hash và kiểm before/after nằm trong production-readiness.json. Backup không kích hoạt engine hoặc thay dữ liệu quyền.

**CanActivateProduction=false ở giai đoạn 7.** Khi đó còn cần xác nhận vận hành riêng, review/publish production được bảo vệ, drain request/freeze ghi quyền, áp dụng và kiểm chứng Identity guard production, kiểm drift/backup mới tại thời điểm chuyển, purge cache upload cũ. Publisher lúc đó vẫn khóa production; test publisher hoặc receipt JSON không cấp quyền vượt gate. Không quay Legacy khi delta không biểu diễn được; cần đối chiếu/materialize hoặc giữ V2/fail-closed đường ảnh hưởng.

Giai đoạn 7 không kích hoạt production, không xóa bảng quyền cũ, không chạy migration production, không commit/push. Enforcement và rehearsal đã chạy trên DB thử; nghiệm thu/publish production là công việc của giai đoạn sau.

## Phase 9 — checkpoint 2026-12-04 (đang thực hiện, chưa nghiệm thu)

Source đã chuyển V2-only; migration cleanup riêng và audited deployment đang diễn tập. Không deploy cleanup/migration HRM_DB, không tác động ISUP Worker. Baseline 393 PASS; cleanup business 374, authentication 46, administration 63, sidebar 109 PASS. Build Release cô lập trước sửa cuối 0 warning/error. Migration rehearsal bị lỗi initialize EF TargetModel sau 5 kiểm tra đầu; đã sửa code, chưa xác minh lại. Snapshot FOR JSON multi-chunk cũng đã sửa, cần capture baseline lại. Test DB HRM_AuthorizationV2Test_20261204_3b74ce77, localhost. Chi tiết tồn đọng, binary baseline/hash, inventory, artifact và lệnh tiếp tục: [AUTHORIZATION_V2_LEGACY_CLEANUP.md](AUTHORIZATION_V2_LEGACY_CLEANUP.md). Đây là checkpoint hiện tại; không suy diễn các đoạn kế hoạch phase7 cũ thành trạng thái production hiện tại. HRM_DB vẫn chạy V2 phase8 từ journal, chưa áp dụng phase9.
### Checkpoint bổ sung — sau sửa EF và SQL archive

Build Release cô lập mới nhất đạt 0 warning/error (build-checkpoint.txt). Baseline exporter đã capture lại thành công với JSON đủ chunks trên cùng database thử nghiệm. Lỗi EF TargetModel đã xác minh hết. Đã sửa SQL quote [RowCount] và COALESCE JSON bảng rỗng về []. Test fault injection đã bổ sung xác nhận hook thực sự tới điểm yêu cầu, ghi rõ exception; kết quả cũ bắt lỗi rộng không được dùng nghiệm thu. Lần chạy mới nhất đã xác nhận hook BackupVerified và MigrationApplied thực sự đạt, rollback giữ bảng/journal và drain resume. Đang chạy tiếp session 54259; xem migration-tests.txt để lấy kết quả cuối. Không sửa source app trong khi test chạy. Chưa tuyên bố phase9 hoàn tất, chưa deploy HRM_DB.
### Kết quả migration mới nhất — 2026-12-04 05:31 UTC

**55/55 PASS**, session 54259 exit 0. Evidence: artifacts/authorization-v2-phase9/migration-evidence.json; log migration-tests.txt. Đã xác minh thật cả 3 fault hooks BackupVerified/MigrationApplied/JournalSaved và rollback; gate SQL dependency; drop 8 bảng và archive 10 tập JSON chính xác; immutable UPDATE/DELETE; Down bị chặn; 888 quyết định và 80 bảng business/Identity/V2 không đổi; audit prefix giữ nguyên; startup restore/repeated restore không ghi seed/journal; replay/tamper bị chặn; FULL backup VERIFYONLY và RESTORE sang database mới.

Database gốc fixture HRM_AuthorizationV2Test_20261204_3b74ce77 **đã cleanup thành công**, không chạy lại baseline capture hoặc migration từ đầu trên DB này. Restore test: HRM_AuthorizationV2Test_20261204_aa4d4af8. BackupSetId=1087. Backup trước cleanup và sau cleanup có đường dẫn đầy đủ trong migration-evidence.json (SQL Server default Backup directory). SourceHash=CAE5B38F68DBEDDA552D4061DCA70A05DC132834FBF25CAC3CF6F0913E2C9277; AssemblyHash=93EAD2C410E469FE2781F632AAE7B28F46BEAE4DFE5B4C1C85077044AFA4195E. Hai lỗi EF runtime/RowCount/JSON bảng rỗng đã sửa và xác minh. Các dòng tồn đọng migration ở checkpoint trước được thay thế bởi kết quả này.

Còn phải làm: kiểm thử AccountManagement CRUD/audit transaction và notification recipient scope; Kestrel restart thật trên migrated schema; core/SQL regression và chạy lại các suite sau sửa cuối; kiểm tra historical migration SHA/live DLL/HTTP; hoàn thiện danh sách file và deploy runbook. Phase9 chưa nghiệm thu toàn bộ. KHÔNG deploy HRM_DB. Nếu sửa source app sau checkpoint này phải tạo fixture baseline mới và diễn tập lại để source/assembly proof khớp.
### Checkpoint kiểm thử bổ sung

- Core 130 PASS (core-tests.txt); SQL 29 PASS (sql-tests.txt), SQL DB HRM_AuthorizationV2Test_20261204_30bf36cc.
- Kestrel restart hai lần trên migrated fixture: 17 PASS (restart-tests.txt), journal restore thật trong BusinessHost, không worker. URL /AuthorizationV2 chuyển hướng hợp lệ về /Defaults; /WorkRequests của SuperAdmin không có employee trả 403 theo nghiệp vụ nên smoke dùng /AccountManagement và /WorkManagement; quyền workflow vẫn được suite workflow kiểm tra.
- Account CRUD HTTP 14 PASS (account-tests.txt): CSRF, unauthorized, chống forged SuperAdmin, create/edit/delete + Identity/V2 scope + audit/policy transaction.
- Notification recipient V2 5 PASS (notification-tests.txt): custom role, branch scope, explicit deny, personal vs management và idempotence; không gửi push.
- Build Release hiện tại 0 warning/error. Historical migration SHA256 khớp inventory (trừ snapshot được phép thay đổi). Live phase8 DLL hash vẫn 98FA1D488B4D6B69E76DF6EB7ABE8492F76AE032323D408113B44322023BB7E1.
- Đang chạy final-auth-tests.txt (session42649), final-admin-tests.txt (70795), final-sidebar-tests.txt (62156), final-business-tests.txt (25565). Dùng write_stdin poll hoặc đọc log; chưa kết luận kết quả cuối khi chưa exit0.
- Chỉ thay tests từ sau migration success; app source chưa đổi nên source/assembly proof migration vẫn giữ nguyên. Kiểm tra hash thực tế trước nghiệm thu.
