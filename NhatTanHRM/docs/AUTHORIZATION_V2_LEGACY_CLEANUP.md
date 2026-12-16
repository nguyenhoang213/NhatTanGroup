# Authorization V2 — Phase 9 Legacy Cleanup

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Production đã cleanup — kết quả cuối sau xác nhận

Chỉ migration 20261204045834_LegacyAuthorizationCleanup đã áp dụng lên HRM_DB; giữ PolicyVersion=2, 740 quyết định, 82 bảng và audit gốc. Backup #1098 gắn journal, đã restore kiểm chứng; archive đủ 10 nguồn. Web chạy sau restart trên 5057/7189, PID 33356. 244 kiểm tra production PASS, với giới hạn credential thường và workflow schema flag nêu rõ trong [AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md). Không tác động Worker, không commit/push. Các checkpoint dưới là lịch sử, không chạy lại deployment.

## Preflight production mới nhất — version 2

**891 PASS / 0 FAIL**, gồm 17 capture/audit delta/backup, 72 rehearsal bản sao production, 32 gate production và 770 hồi quy DLL mới. Delta IDs 142/143/144 hợp lệ và có audit; giữ PolicyVersion=2, không reset/backfill. Evidence production đã chuẩn bị, TechnicalPreflightPassed=true nhưng CanDeploy=false chờ xác nhận riêng. Website hiện không có listener 5057/7189; Worker không thay đổi/khởi động. Chi tiết/hash/lệnh mới nhất: [AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md). Các mục dưới là checkpoint lịch sử, gồm blocker delta đã được xử lý bằng baseline hiện hành.

## Kết quả cuối 04/12/2026 — thay thế các checkpoint bên dưới

**872 PASS / 0 FAIL hồi quy cleanup**, baseline phase8 393 PASS tính riêng; build Release chuẩn 0 warning/error với NuGetAudit=true và restore online thành công. Source/assembly cuối khớp migration rehearsal. Desktop/mobile 30 PASS, ảnh đã kiểm tra; 91 migration lịch sử và 36 source archive đúng SHA256. Các suite final HTTP/Identity/CRUD/Sidebar/Notification/Audit đã kết thúc thành công.

**Production gate FAIL / CanDeploy=false:** SELECT-only HRM_DB xác nhận PolicyVersion=2 khác publication phase8 version=1, audit #5 Defaults thêm IDs 142/143/144 lúc 11:39:31 giờ Việt Nam. Legacy fingerprint giữ nguyên; không sửa dữ liệu, không tự hoàn nguyên delta. Cần đối chiếu baseline production hiện hành trước khi cấp evidence. Không áp dụng cleanup/migration, không deploy HRM_DB, không commit/push; giữ nguyên Worker.

Bàn giao cuối có bảng PASS/FAIL, phạm vi phục hồi archive, danh sách file/bảng xóa, phụ thuộc giữ lại và lệnh triển khai chính xác: [AUTHORIZATION_V2_PHASE9_HANDOFF.md](AUTHORIZATION_V2_PHASE9_HANDOFF.md). Artifact mới: production-select-only.json, integrity-verification.json, visual-evidence.json, build-integrity.txt, final-build.txt và final-restore.txt. Các checkpoint sau đây là lịch sử, không phải trạng thái mới nhất.

Checkpoint 2026-12-04. **CHƯA NGHIỆM THU phase 9. Không triển khai binary cleanup hoặc migration lên HRM_DB.**

## Ranh giới vận hành

Nhánh refactor/authorization-v2; baseline commit 79930c06e721883df079fb501258a33ebf9043f4. HRM_DB đã kích hoạt phase 8, không kích hoạt/backfill lại. Không stop ISUP Worker. Không commit/push. Website phase 8 giữ nguyên; tuyệt đối không build vào src/NhatTanHRM.Web/bin/Release vì binary đang được journal ràng buộc. Build cleanup dùng --artifacts-path riêng.

## Đã triển khai trong working tree

- Loại engine Legacy, controller RoleManagement/UserPermissions và views, sidebar cũ, PermissionModel/IdentitySeeder, shadow/backfill/publisher thực thi cũ. Archive 36 source gốc dưới tools/authorization-v2-legacy-archive/source/*.txt; inventory đầy đủ và SHA256 trong artifacts/authorization-v2-phase9/source-inventory.json. Git diff/status là danh sách thay đổi thực tế, chưa commit.
- PermissionService và policy tương thích chỉ gọi V2. Layout dùng SidebarV2; giữ icon V1 và bố cục. Notification/BrowserPush bỏ quyết định theo role Legacy. AccountManagement audit V2, transaction và policy version; role do V2 quản lý.
- V2 luôn bật, fail closed nếu journal/binary không hợp lệ. Registry endpoint-9.0 có 207 khai báo (221 cũ trừ 14 endpoint retired). Không còn đường kích hoạt lại hoặc rollback về Legacy.
- Giữ Identity, singleton SuperAdmin, một role/tài khoản, RoleMetadata, toàn bộ bảng V2, audit và business. Giữ PermissionScopeKind/DataScopeKind và tên quyền alias trong facade vì nghiệp vụ còn dùng. BackfillJsonV2/BackfillSourceProofV2 và LegacyHash còn để đọc/xác minh audit lịch sử; không chạy backfill. Các flag workflow có chữ Legacy thuộc nghiệp vụ, không xóa.
- Journal RuntimePublicationV2/ActivationBindingV2 giữ nguyên dạng hash lịch sử. RuntimeBinaryDeploymentV2 chỉ đọc chuỗi cũ. RuntimeCleanupDeployment mới có source/assembly/registry/migration/config/decision hash, backup VERIFYONLY, freeze, singleton admission, app lock, transaction và permit. Lệnh tương lai --authorization-v2-cleanup-deploy cần evidence mới, chưa chạy production.

## Migration và archive

Migration riêng 20261204045834_LegacyAuthorizationCleanup, Designer và snapshot mới. Không sửa/xóa migration lịch sử. Up yêu cầu SESSION_CONTEXT permit; xóa 8 bảng: Permissions, RolePermissions, UserPermissions, RoleDataScopes, RoleDataScopeBranches, UserDataScopes, UserDataScopeBranches, PermissionAuditLogs. Lưu toàn bộ JSON/count/SHA256 UTF-16LE của 8 bảng và 2 tập module claims cũ trong AuthV2LegacyArchives, trigger chống sửa/xóa. Chỉ xóa claims NhatTanHRM.Module/ModuleAccessConfigured; giữ Identity claims khác. Down bị chặn, không restore đè HRM_DB. Cần hoàn thành diễn tập trước khi coi migration an toàn.

## Kết quả đã đạt

- Baseline phase 8: 393 kiểm tra PASS, artifacts/authorization-v2-phase9/baseline-regression.txt.
- Cleanup Release build trước sửa gần nhất: 0 warning/error. NuGet audit mạng không truy cập được; dùng cached restore với NuGetAudit=false, chưa đánh giá advisory online.
- Cleanup HTTP business: 374 PASS (business-tests.txt); authentication cookie HTTP thực: 46 PASS (auth-tests.txt); administration V2: 63 PASS (admin-tests.txt); Sidebar/CRUD: 109 PASS (sidebar-tests.txt). Các fixture không chạy worker/outbound; SQL interceptor chặn truy cập 8 bảng retired.
- Baseline snapshot: 888 quyết định (6 users x 148 permissions), hash 80 bảng nghiệp vụ/Identity/V2, 10 tập dữ liệu retired, prefix audit. Database: HRM_AuthorizationV2Test_20261204_3b74ce77 trên localhost, integrated security. baseline-source.json và baseline-snapshot.json trong artifact phase9.
- Migration test đã qua: đối chiếu quyết định trước cleanup; business/audit không đổi; plain EF migration không permit bị chặn; 8 bảng vẫn tồn tại; startup cleanup từ chối journal/binary cũ.

## Lỗi đang xử lý / việc chưa nghiệm thu

1. MigrationHash tạo SQL từ TargetModel chưa initialize EF runtime gây InvalidOperationException. ĐÃ SỬA dùng IModelRuntimeInitializer.Initialize(designTime:true), đang build và cần chạy lại migration rehearsal. Log cũ migration-tests.txt chưa phải kết quả cuối.
2. ĐÃ SỬA snapshot SQL FOR JSON đọc tất cả chunks thay vì ExecuteScalar (có thể truncation). Phải build baseline exporter, capture lại snapshot trước chạy migration. Test database hiện chưa cleanup ở lần lỗi trên.
3. Cần hoàn thành migration rollback fault-injection, dependency gate, archive parity/immutability, backup VERIFYONLY và restore sang database mới, startup/journal restart/deployment. Chưa có migration-evidence.json thành công.
4. Cần thêm test AccountManagement CRUD/audit transaction và notification recipient V2/scope sau thay engine. Rà workflow recipient union không làm đổi semantics.
5. Cần test restart Kestrel thực trên schema đã migrate (BusinessHost không chạy workers), ngoài RestoreRehearsal hai lần đang có trong migration test.
6. Cần chạy lại toàn bộ regression sau bản sửa cuối, core engine và SQL tests; kiểm tra hash migration lịch sử, live DLL/HTTP chỉ đọc. Chưa phát hành production evidence.

## Binary và lệnh tiếp tục

Baseline app DLL: artifacts/authorization-v2-phase9/baseline-binaries/NhatTanHRM.AuthorizationV2.Phase7Tests/NhatTanHRM.dll (kiểm tra tên thư mục thực tế bằng Get-ChildItem). SHA256 98FA1D488B4D6B69E76DF6EB7ABE8492F76AE032323D408113B44322023BB7E1. Các baseline phase4/5/6/7 binaries đều đã copy; không rebuild bằng source cleanup. Baseline exporter csproj HintPath trỏ binary cũ, không project-reference app mới.

```powershell
dotnet build NhatTanHRM.slnx -c Release --no-restore --artifacts-path artifacts/authorization-v2-phase9/build -p:NuGetAudit=false
dotnet build tests/NhatTanHRM.AuthorizationV2.Phase9Baseline -c Release --no-restore --artifacts-path artifacts/authorization-v2-phase9/baseline-export-build -p:NuGetAudit=false
$env:AUTHORIZATION_V2_BASELINE_CONNECTION='Data Source=localhost;Initial Catalog=HRM_AuthorizationV2Test_20261204_3b74ce77;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
dotnet artifacts/authorization-v2-phase9/baseline-export-build/bin/NhatTanHRM.AuthorizationV2.Phase9Baseline/release/NhatTanHRM.AuthorizationV2.Phase9Baseline.dll
$env:AUTHORIZATION_V2_PHASE9_TEST_CONNECTION=$env:AUTHORIZATION_V2_BASELINE_CONNECTION
dotnet artifacts/authorization-v2-phase9/build/bin/NhatTanHRM.AuthorizationV2.Phase9Tests/release/NhatTanHRM.AuthorizationV2.Phase9Tests.dll --migration
```

SQL cần quyền local SQL ngoài sandbox nếu bị chặn. KHÔNG dùng HRM_DB trong các env test. Nếu migration đã commit, không chạy lại baseline capture/migration trên DB đó: tạo fixture mới bằng saved Phase7Tests.dll, đọc artifacts/authorization-v2-phase7/test-evidence.json để lấy database mới, rồi export baseline. Mỗi suite --auth/--admin/--sidebar hoặc default business dùng tên DB riêng HRM_AuthorizationV2Test_yyyyMMdd_8hex. Source proof tính lại khi app source thay đổi; không sửa source trong khi rehearsal chạy.

Scripts tools/authorization-v2-phase9/*.py là scripts chuyển đổi một lần, **không chạy lại mù quáng**. Source đã chuyển đổi; tiếp tục sửa trực tiếp. Xem tests/NhatTanHRM.AuthorizationV2.Phase9Tests/MigrationRehearsal.cs, BusinessHost.cs, ParitySnapshot.cs và AuthorizationCleanupDeploymentV2.cs.
### Checkpoint bổ sung — sau sửa EF và SQL archive

Build Release cô lập mới nhất đạt 0 warning/error (build-checkpoint.txt). Baseline exporter đã capture lại thành công với JSON đủ chunks trên cùng database thử nghiệm. Lỗi EF TargetModel đã xác minh hết. Đã sửa SQL quote [RowCount] và COALESCE JSON bảng rỗng về []. Test fault injection đã bổ sung xác nhận hook thực sự tới điểm yêu cầu, ghi rõ exception; kết quả cũ bắt lỗi rộng không được dùng nghiệm thu. Lần chạy mới nhất đã xác nhận hook BackupVerified và MigrationApplied thực sự đạt, rollback giữ bảng/journal và drain resume. Đang chạy tiếp session 54259; xem migration-tests.txt để lấy kết quả cuối. Không sửa source app trong khi test chạy. Chưa tuyên bố phase9 hoàn tất, chưa deploy HRM_DB.
### Kết quả migration mới nhất — 2026-12-04 05:31 UTC

**55/55 PASS**, session 54259 exit 0. Evidence: artifacts/authorization-v2-phase9/migration-evidence.json; log migration-tests.txt. Đã xác minh thật cả 3 fault hooks BackupVerified/MigrationApplied/JournalSaved và rollback; gate SQL dependency; drop 8 bảng và archive 10 tập JSON chính xác; immutable UPDATE/DELETE; Down bị chặn; 888 quyết định và 80 bảng business/Identity/V2 không đổi; audit prefix giữ nguyên; startup restore/repeated restore không ghi seed/journal; replay/tamper bị chặn; FULL backup VERIFYONLY và RESTORE sang database mới.

Database gốc fixture HRM_AuthorizationV2Test_20261204_3b74ce77 **đã cleanup thành công**, không chạy lại baseline capture hoặc migration từ đầu trên DB này. Restore test: HRM_AuthorizationV2Test_20261204_aa4d4af8. BackupSetId=1087. Backup trước cleanup và sau cleanup có đường dẫn đầy đủ trong migration-evidence.json (SQL Server default Backup directory). SourceHash=CAE5B38F68DBEDDA552D4061DCA70A05DC132834FBF25CAC3CF6F0913E2C9277; AssemblyHash=93EAD2C410E469FE2781F632AAE7B28F46BEAE4DFE5B4C1C85077044AFA4195E. Hai lỗi EF runtime/RowCount/JSON bảng rỗng đã sửa và xác minh. Các dòng tồn đọng migration ở checkpoint trước được thay thế bởi kết quả này.

Còn phải làm: kiểm thử AccountManagement CRUD/audit transaction và notification recipient scope; Kestrel restart thật trên migrated schema; core/SQL regression và chạy lại các suite sau sửa cuối; kiểm tra historical migration SHA/live DLL/HTTP; hoàn thiện danh sách file và deploy runbook. Phase9 chưa nghiệm thu toàn bộ. KHÔNG deploy HRM_DB. Nếu sửa source app sau checkpoint này phải tạo fixture baseline mới và diễn tập lại để source/assembly proof khớp.

## Danh sách file đã xóa khỏi runtime (git diff hiện tại)

- `src/NhatTanHRM.Web/Controllers/RoleManagementController.cs` - `src/NhatTanHRM.Web/Controllers/UserPermissionsController.cs` - `src/NhatTanHRM.Web/Data/IdentitySeeder.cs` - `src/NhatTanHRM.Web/Data/PermissionModel.cs` - `src/NhatTanHRM.Web/Models/Permission.cs` - `src/NhatTanHRM.Web/Models/ViewModels/PermissionAdminViewModels.cs` - `src/NhatTanHRM.Web/Services/AccountModuleAccess.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationProductionPublisherV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillExecutorV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillPlannerV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillSnapshotV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/LegacyBaselineV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/LegacyPermissionMapV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/ProductionBackfillSafetyV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/AuthorizationShadowBoundaryMiddlewareV2.cs` - `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/AuthorizationShadowFilterV2.cs` - `src/NhatTanHRM.Web/Services/PermissionAuthorization.cs` - `src/NhatTanHRM.Web/Services/PermissionMatrixGroups.cs` - `src/NhatTanHRM.Web/Services/PersonalPermissionCatalog.cs` - `src/NhatTanHRM.Web/Services/SidebarService.cs` - `src/NhatTanHRM.Web/Views/RoleManagement/Audit.cshtml` - `src/NhatTanHRM.Web/Views/RoleManagement/Edit.cshtml` - `src/NhatTanHRM.Web/Views/RoleManagement/Index.cshtml` - `src/NhatTanHRM.Web/Views/RoleManagement/Permissions.cshtml` - `src/NhatTanHRM.Web/Views/RoleManagement/_ViewImports.cshtml` - `src/NhatTanHRM.Web/Views/Shared/_PermissionMatrix.cshtml` - `src/NhatTanHRM.Web/Views/Shared/_Sidebar.cshtml` - `src/NhatTanHRM.Web/Views/UserPermissions/Edit.cshtml` - `src/NhatTanHRM.Web/Views/UserPermissions/Index.cshtml` - `src/NhatTanHRM.Web/Views/UserPermissions/Preview.cshtml`
### Checkpoint kiểm thử bổ sung

- Core 130 PASS (core-tests.txt); SQL 29 PASS (sql-tests.txt), SQL DB HRM_AuthorizationV2Test_20261204_30bf36cc.
- Kestrel restart hai lần trên migrated fixture: 17 PASS (restart-tests.txt), journal restore thật trong BusinessHost, không worker. URL /AuthorizationV2 chuyển hướng hợp lệ về /Defaults; /WorkRequests của SuperAdmin không có employee trả 403 theo nghiệp vụ nên smoke dùng /AccountManagement và /WorkManagement; quyền workflow vẫn được suite workflow kiểm tra.
- Account CRUD HTTP 14 PASS (account-tests.txt): CSRF, unauthorized, chống forged SuperAdmin, create/edit/delete + Identity/V2 scope + audit/policy transaction.
- Notification recipient V2 5 PASS (notification-tests.txt): custom role, branch scope, explicit deny, personal vs management và idempotence; không gửi push.
- Build Release hiện tại 0 warning/error. Historical migration SHA256 khớp inventory (trừ snapshot được phép thay đổi). Live phase8 DLL hash vẫn 98FA1D488B4D6B69E76DF6EB7ABE8492F76AE032323D408113B44322023BB7E1.
- Đang chạy final-auth-tests.txt (session42649), final-admin-tests.txt (70795), final-sidebar-tests.txt (62156), final-business-tests.txt (25565). Dùng write_stdin poll hoặc đọc log; chưa kết luận kết quả cuối khi chưa exit0.
- Chỉ thay tests từ sau migration success; app source chưa đổi nên source/assembly proof migration vẫn giữ nguyên. Kiểm tra hash thực tế trước nghiệm thu.
