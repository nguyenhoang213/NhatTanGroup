# Authorization V2 — Phase 9 Legacy Cleanup

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Đã triển khai production theo xác nhận riêng

HRM_DB đã cleanup, Web restart phục vụ 5057/7189 (PID 33356), PolicyVersion=2 và dữ liệu/quyền/audit giữ nguyên. 244 kiểm tra production PASS; backup trước/sau đều restore thực, đủ 10 archive. Giới hạn: chưa có credential thường hợp lệ và workflow schema flag đang tắt, không thay cấu hình/nghiệp vụ để che giới hạn. Xem [báo cáo triển khai](AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md). Nội dung preflight phía dưới là lịch sử; không chạy lại deployment. Không tác động Worker, không commit/push.

Cập nhật 04/12/2026. Nhánh `refactor/authorization-v2`, baseline commit `79930c06e721883df079fb501258a33ebf9043f4`.

**Cập nhật mới nhất: preflight theo PolicyVersion=2 đã đạt; 891 kiểm tra mới PASS / 0 FAIL.** Delta Defaults được audit/hash xác minh, giữ nguyên quyền và version. Đã capture baseline bằng binary phase8, cleanup/restore trên bản sao production và tạo evidence hợp lệ cho binary mới. **TechnicalPreflightPassed=true; CanDeploy=false vì chưa có xác nhận triển khai.** Website hiện không có listener 5057/7189; production HTTP smoke còn chờ. Không migration/deploy HRM_DB, không commit/push, không tác động Worker.

Đọc [AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_PREFLIGHT.md) để lấy hash binary mới, 3 permission, gate/evidence, backup/clone và điều kiện vận hành. Các mục dưới là bằng chứng/checkpoint trước lần preflight mới, không dùng blocker delta cũ hoặc hash DLL cũ làm trạng thái hiện hành.

## Kết quả nghiệm thu kỹ thuật

| Bộ kiểm thử | PASS | FAIL còn lại | Artifact |
| --- | ---: | ---: | --- |
| Core engine | 130 | 0 | core-tests.txt |
| SQL | 29 | 0 | sql-tests.txt |
| Identity/cookie/CSRF HTTP | 46 | 0 | final-auth-tests.txt |
| Administration HTTP | 63 | 0 | final-admin-tests.txt |
| Sidebar/CRUD | 109 | 0 | final-sidebar-tests.txt |
| Business HTTP/workflow | 374 | 0 | final-business-tests.txt |
| Migration/deployment/backup/restore/failure | 55 | 0 | migration-tests.txt |
| Kestrel restart trên schema cleanup, hai lần | 17 | 0 | restart-tests.txt |
| Account CRUD/audit transaction | 14 | 0 | account-tests.txt |
| Notification V2/scope/idempotence | 5 | 0 | notification-tests.txt |
| Desktop/mobile, bốn trang, font icon, JavaScript | 30 | 0 | visual-tests.txt |
| **Tổng hồi quy cleanup** | **872** | **0** | thư mục artifact phase9 |

Baseline binary phase 8: **393 PASS**, tính riêng (baseline-regression.txt). Kiểm tra source/assembly khớp migration evidence: **1 PASS**, build-integrity.txt. SELECT-only production: **1 gate FAIL** do drift so với baseline phase8; không gộp vào hồi quy fixture.

Release solution build chuẩn, không tắt audit: **0 warning, 0 error**. Restore online với `NuGetAudit=true, NuGetAuditMode=all` thành công, không báo advisory. Xem final-restore.txt, final-build.txt. Các log first-build/pre-migration/build-checkpoint và migration lỗi cũ là lịch sử; bảng trên chỉ tới kết quả cuối. Một lần build khi preview giữ DLL đã gặp khóa file; đã dừng đúng preview và build lại thành công.

SourceHash: `CAE5B38F68DBEDDA552D4061DCA70A05DC132834FBF25CAC3CF6F0913E2C9277`.
Cleanup AssemblyHash: `93EAD2C410E469FE2781F632AAE7B28F46BEAE4DFE5B4C1C85077044AFA4195E`.
Live phase8 DLL vẫn: `98FA1D488B4D6B69E76DF6EB7ABE8492F76AE032323D408113B44322023BB7E1`.

## Parity, archive và phục hồi

migration-evidence.json xác nhận **888/888 quyết định quyền/phạm vi/nguồn** của 6 tài khoản x 148 permissions khớp binary phase8 trước/sau; **80 bảng nghiệp vụ/Identity/V2** và audit prefix giữ nguyên. Baseline exporter tham chiếu DLL cũ qua HintPath, không rebuild app cũ bằng source cleanup.

Fixture `HRM_AuthorizationV2Test_20261204_3b74ce77` đã cleanup; không capture baseline hoặc chạy migration lại từ đầu trên DB này. Restore mới: `HRM_AuthorizationV2Test_20261204_aa4d4af8`. BackupSetId=1087, đường dẫn backup trước/sau nằm trong migration-evidence.json. Đã FULL COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY và RESTORE WITH MOVE/CHECKSUM sang DB mới; không REPLACE.

Migration riêng `20261204045834_LegacyAuthorizationCleanup` lưu đủ JSON/count/SHA256 UTF-16LE của **8 bảng + 2 tập module claims** vào AuthV2LegacyArchives trước khi xóa. Đối chiếu từng payload với snapshot phase8, đọc đủ mọi chunk FOR JSON, gồm bảng rỗng. Sau restore kiểm tra lại archive hash, dữ liệu nghiệp vụ, quyết định và audit prefix. UPDATE/DELETE archive bị trigger chặn. Down bị chặn; không dùng rollback migration để mở lại Legacy. Đây là phục hồi archive từ backup và kiểm tra payload, không có công cụ tự tái tạo engine Legacy từ archive.

Các bảng sẽ xóa:
Permissions, RolePermissions, UserPermissions, RoleDataScopes, RoleDataScopeBranches, UserDataScopes, UserDataScopeBranches, PermissionAuditLogs.
Hai tập claims được archive rồi xóa chỉ lọc ClaimType NhatTanHRM.Module và NhatTanHRM.ModuleAccessConfigured trên AspNetUserClaims/AspNetRoleClaims. Giữ claims Identity khác.

Đã kiểm tra: plain EF migration thiếu permit bị chặn; proof thiếu/hết hạn/sai source/binary/migration; actor thường; drift cấu hình/quyết định; SQL dependency; replay; tamper journal; hook thực sự tới BackupVerified/MigrationApplied/JournalSaved; rollback giữ bảng/journal và drain resume. Startup/restart restore V2, không seed hoặc append publication. Source app không đổi sau migration rehearsal; final build proof vẫn khớp.

## Runtime và tính toàn vẹn

Không còn engine Legacy, DbSet Legacy, shadow execution, runtime backfill/activation/rollback Legacy, seeder cũ hoặc quyết định notification theo role cũ. Backend, sidebar, tag helpers và PermissionService facade dùng V2; fixture interceptor chặn truy cập 8 bảng retired. runtime-reference-scan.txt chỉ còn tên bảng trong danh sách cleanup deployment.

Phụ thuộc giữ lại có chủ đích: Identity và RoleMetadata; PermissionScopeKind/DataScopeKind và alias policy cho nghiệp vụ; BackfillJsonV2/BackfillSourceProofV2 và LegacyHash để xác minh journal lịch sử; reader RuntimeBinaryDeployment cũ; các flag Legacy thuộc workflow nghiệp vụ. AuthV2LegacyArchives là kho lưu trữ, không phải nguồn quyết định quyền. RuntimeBundle nếu cấu hình trái V2 bị từ chối, không bật lại engine cũ.

**91 tệp migration lịch sử SHA256 khớp**, snapshot được cập nhật theo migration mới. **36 source archive SHA256 khớp** inventory. Xem integrity-verification.json/source-inventory.json. Worker không có diff. Không build vào bin/Release của website đang phục vụ.

Toàn bộ artifact (logs, JSON, binary, fixtures, ảnh, dependency QA) được liệt kê kèm kích thước/SHA256 trong artifact-manifest.json; tái tạo bằng tools/authorization-v2-phase9/artifact_inventory.py. PowerShell gặp giới hạn đường dẫn SDK dài nên inventory cuối dùng Python. Những lỗi thử công cụ đã được thay bằng kết quả cuối, không tính là PASS.

Desktop/mobile: ảnh employees/roles/account/schedule trong artifact phase9, 1440x1000 và 390x844. Đã xem ảnh mobile thực. Môi trường QA cache đúng CSS/font Bootstrap Icons 1.11.3 từ CDN để ảnh đủ icon; không sửa giao diện hay asset production. Preview fixture đã dừng.

## SELECT-only HRM_DB — blocker được xác minh

production-select-only.json được tạo bằng binary phase8, interceptor chỉ cho SELECT, transaction Serializable rollback; không chạy Program, seed, migration, login POST hay worker.

- Server/database đúng Hoang/HRM_DB, 55 migrations; chưa có migration cleanup.
- 740 quyết định, 82 bảng dữ liệu hiện có, 10 nguồn retired vẫn đầy đủ.
- DataUnchanged=true trong cửa sổ kiểm tra; InvalidConfigurations=0, index/trigger Identity guard hoạt động.
- LegacyHash giữ `A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB`.
- **PolicyVersion hiện tại=2**, ConfigurationHash=`CB0EE20F7FE858034307E8FE2432CE688805A58D0A4483AB6F84F50FAB44498C`; publication phase8 version=1/hash=`1556D523CF32465F72E9553DD1F94C15DAE83B132775A9AD979F23A9916588A1`.
- Audit #5 EntityKey=Defaults, lúc 04:39:31 UTC (11:39:31 giờ Việt Nam), thêm permission IDs **142,143,144**. Đây là delta có audit sau nghiệm thu phase8, chưa được baseline cleanup production hiện tại chấp nhận. Không tự xóa/đổi lại cấu hình.
- Vì vậy **không thể xác nhận production không drift so với baseline cũ**. Phải đối chiếu/chấp nhận delta hiện hành, capture baseline bằng binary phase8 và rehearsal trên bản sao của trạng thái hiện hành trước khi tạo evidence production. Không dùng snapshot fixture hoặc sửa timestamp/hash để vượt gate.

Không ghi cleanup-production-evidence.json mang tính cấp phép khi gate này còn FAIL. Kiểm tra SELECT-only lặp lại không làm thay đổi dữ liệu; hash business hiện tại không chứng minh dữ liệu không đổi từ thời điểm nghiệm thu cũ.

GET https://localhost:7189/Account/Login không kết nối được ở lần kiểm tra cuối, kể cả ngoài sandbox (live-http-readonly.json). Chưa xác minh được website phase8 đang phục vụ HTTP; hash DLL được giữ nguyên không chứng minh tiến trình đang chạy. Không tự khởi động ứng dụng vì có thể ghi Identity; cần đưa trạng thái phục vụ HTTP vào điều kiện vận hành trước triển khai. Kiểm thử HTTP fixture đã đạt độc lập.

Kiểm tra process/cổng ngoài sandbox không thấy listener 5057/7189 hoặc process tên NhatTanHRM.exe/NhatTanHRM.ISUP.Worker.exe. Phiên này chỉ dừng preview fixture do chính phiên tạo, không dừng/start website hay Worker. Không suy diễn trạng thái Worker chạy dưới host tên khác.

## Lệnh build và kiểm tra

Chạy tại repo root:

```powershell
dotnet restore NhatTanHRM.slnx --artifacts-path artifacts/authorization-v2-phase9/build -p:NuGetAudit=true -p:NuGetAuditMode=all --force
dotnet build NhatTanHRM.slnx -c Release --no-restore --artifacts-path artifacts/authorization-v2-phase9/build -p:NuGetAudit=true
dotnet artifacts/authorization-v2-phase9/build/bin/NhatTanHRM.AuthorizationV2.Phase9Tests/release/NhatTanHRM.AuthorizationV2.Phase9Tests.dll --verify-build
dotnet artifacts/authorization-v2-phase9/baseline-export-build/bin/NhatTanHRM.AuthorizationV2.Phase9Baseline/release/NhatTanHRM.AuthorizationV2.Phase9Baseline.dll --production-select-only
```

Lệnh SELECT-only hiện kết thúc exit 1 có chủ đích vì delta trên. Không chạy các script rewrite/*.py một lần để tái làm cleanup.

## Runbook production — CHƯA ĐƯỢC PHÉP CHẠY

Điều kiện: xác nhận riêng của người dùng; review delta Defaults; parity/restore từ baseline production hiện hành; evidence mới trong hai giờ; source/assembly/migration/previous publication/registry/configuration/policy/decision hash đúng DB production; đủ suites MigrationParityRestore, AuthenticationHttp, BusinessRegression, AdministrationCrud, RestartDeployment. Review JSON CleanupEvidenceV2 trước khi đặt tại artifacts/authorization-v2-phase9/cleanup-production-evidence.json. Không dùng migration-evidence.json của fixture làm permit production.

Trong maintenance window chỉ dừng website phase8 đã xác định PID và đường dẫn; giữ ISUP Worker. Chạy bằng cùng Windows account giữ admission, cấu hình bí mật hiện có và launch profile https. Không chạy dotnet ef database update độc lập. Lệnh deployment chính xác sau khi đủ điều kiện và được xác nhận:

```powershell
dotnet run --project src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-build --no-restore --artifacts-path artifacts/authorization-v2-phase9/build --launch-profile https -- --authorization-v2-cleanup-deploy
```

Service tự admission/drain, kiểm evidence/actor/drift, backup mới VERIFYONLY, lấy applock, consume permit, migration + journal cùng transaction rồi mở runtime. Backup set/path và archive hash ghi journal RuntimeCleanupDeployment. Nếu lỗi trước commit: giữ website đóng, xác minh rollback rồi chạy lại phase8 chỉ khi schema/journal còn nguyên. Nếu lỗi sau commit: fail closed, sửa tiến trên cleanup; không chạy phase8 với schema đã drop và không restore đè HRM_DB.

Sau thành công, restart cùng binary **không cờ deployment**:

```powershell
dotnet run --project src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-build --no-restore --artifacts-path artifacts/authorization-v2-phase9/build --launch-profile https
```

Hậu kiểm bắt buộc: journal chain/backup/10 archive checksum/count, 8 bảng đã drop, 55+1 migration, quyền và hash business/audit theo baseline vừa capture, Identity login/CSRF và desktop/mobile; lặp lại sau restart. Ghi receipt mới, không kích hoạt/backfill lại. Phiên này không chạy hai lệnh production trên.

## File đã xóa khỏi runtime

Danh sách chính xác từ git diff (30 tệp); archive source có thêm source lịch sử tham chiếu, tổng 36 tệp:

- `src/NhatTanHRM.Web/Controllers/RoleManagementController.cs`
- `src/NhatTanHRM.Web/Controllers/UserPermissionsController.cs`
- `src/NhatTanHRM.Web/Data/IdentitySeeder.cs`
- `src/NhatTanHRM.Web/Data/PermissionModel.cs`
- `src/NhatTanHRM.Web/Models/Permission.cs`
- `src/NhatTanHRM.Web/Models/ViewModels/PermissionAdminViewModels.cs`
- `src/NhatTanHRM.Web/Services/AccountModuleAccess.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationProductionPublisherV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillExecutorV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillPlannerV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillSnapshotV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/LegacyBaselineV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/LegacyPermissionMapV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/ProductionBackfillSafetyV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/AuthorizationShadowBoundaryMiddlewareV2.cs`
- `src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/AuthorizationShadowFilterV2.cs`
- `src/NhatTanHRM.Web/Services/PermissionAuthorization.cs`
- `src/NhatTanHRM.Web/Services/PermissionMatrixGroups.cs`
- `src/NhatTanHRM.Web/Services/PersonalPermissionCatalog.cs`
- `src/NhatTanHRM.Web/Services/SidebarService.cs`
- `src/NhatTanHRM.Web/Views/RoleManagement/Audit.cshtml`
- `src/NhatTanHRM.Web/Views/RoleManagement/Edit.cshtml`
- `src/NhatTanHRM.Web/Views/RoleManagement/Index.cshtml`
- `src/NhatTanHRM.Web/Views/RoleManagement/Permissions.cshtml`
- `src/NhatTanHRM.Web/Views/RoleManagement/_ViewImports.cshtml`
- `src/NhatTanHRM.Web/Views/Shared/_PermissionMatrix.cshtml`
- `src/NhatTanHRM.Web/Views/Shared/_Sidebar.cshtml`
- `src/NhatTanHRM.Web/Views/UserPermissions/Edit.cshtml`
- `src/NhatTanHRM.Web/Views/UserPermissions/Index.cshtml`
- `src/NhatTanHRM.Web/Views/UserPermissions/Preview.cshtml`

