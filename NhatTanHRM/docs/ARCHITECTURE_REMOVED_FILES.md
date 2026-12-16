# Danh sách thành phần đã loại bỏ và chuyển vị trí

Ngày05/12/2026. 146 đường dẫn nguồn/công cụ/test/tài liệu đã loại bỏ, gồm cả mã chuẩn bị chưa commit của các lượt trước; 13 file kiểm thử nghiệp vụ được chuyển và chỉnh lại phụ thuộc. Không phải danh sách xóa dữ liệu database hoặc runtime Production.

## Mã runtime đã loại bỏ

- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationActivationPermitV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationActivationIssuerV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationBinaryDeploymentV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationCleanupDeploymentV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationConfigurationSnapshotV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationCutoverV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationCutoverOperationsV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationFleetFreezeV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationProductionStateV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationRequestDrainV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationRuntimeV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationSingleInstanceV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationIdentityGuardsV2.cs
- src/NhatTanHRM.Web/Services/Releases/ReleaseCoordinator.cs
- src/NhatTanHRM.Web/Services/Releases/ReleasePackage.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillJsonV2.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/Backfill/BackfillSourceProofV2.cs
- src/NhatTanHRM.Web/Services/WorkspaceDevelopmentReadiness.cs
- src/NhatTanHRM.Web/Services/WorkspaceCatalogUpgrade.cs
- src/NhatTanHRM.Web/Services/AuthorizationV2/Phase8TestVisibility.cs

## Công cụ, test release và tài liệu cũ đã loại bỏ

- tools/NhatTanHRM.Release/Program.cs
- tools/NhatTanHRM.Release/NhatTanHRM.Release.csproj
- tools/software-release/Install-IisRelease.ps1
- tools/software-release/Invoke-Release.ps1
- tools/software-release/New-ReleasePackage.ps1
- tools/workspace-activation/Plan/Plan.csproj
- tools/workspace-activation/Plan/Program.cs
- tests/NhatTanHRM.AuthorizationV2.BackfillTests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.BackfillTests/NhatTanHRM.AuthorizationV2.BackfillTests.csproj
- tests/NhatTanHRM.AuthorizationV2.BackfillTests/ReplaySnapshotFixture.cs
- tests/NhatTanHRM.AuthorizationV2.BackfillTests/ResolverIntegrationTests.cs
- tests/NhatTanHRM.AuthorizationV2.BackfillTests/ShadowHttpTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/BackupRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/BusinessFixture.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/BusinessHost.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/BusinessHttpTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/MappingHttpScenarios.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/MappingReviewEvidence.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/NhatTanHRM.AuthorizationV2.Phase4Tests.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase4Tests/WorkflowHttpScenarios.cs
- tests/NhatTanHRM.AuthorizationV2.Phase5Tests/AdministrationHttpTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase5Tests/ProductionPreviewTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase5Tests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase5Tests/NhatTanHRM.AuthorizationV2.Phase5Tests.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase5Tests/visual_check.py
- tests/NhatTanHRM.AuthorizationV2.Phase6Tests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase6Tests/NhatTanHRM.AuthorizationV2.Phase6Tests.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase6Tests/visual_check.py
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/ActivationPermitRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/AuthenticationHttpRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/BinaryDeploymentRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/CutoverRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/DrainRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/Phase8Rehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/ProductionActivationVerification.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/ProductionReadiness.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/NhatTanHRM.AuthorizationV2.Phase7Tests.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase7Tests/visual_check.py
- tests/NhatTanHRM.AuthorizationV2.Phase9Baseline/ProductionPreflight.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Baseline/ProductionPreparation.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Baseline/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Baseline/NhatTanHRM.AuthorizationV2.Phase9Baseline.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/AccountCrudTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/AdministrationHttpTests.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/AuthenticationHttpRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/MigrationRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/ParitySnapshot.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/ProductionAcceptance.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/ProductionDeploymentGates.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/ProductionParityRehearsal.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/PublishedReleaseAcceptance.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/NhatTanHRM.AuthorizationV2.Phase9Tests.csproj
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/SoftwareReleaseAcceptance.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/WorkflowGateAcceptance.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/WorkflowRegressionAcceptance.cs
- tests/NhatTanHRM.AuthorizationV2.SqlTests/Program.cs
- tests/NhatTanHRM.AuthorizationV2.SqlTests/NhatTanHRM.AuthorizationV2.SqlTests.csproj
- tools/authorization-v2/Invoke-AuthorizationV2Database.ps1
- tools/authorization-v2-legacy-archive/source/Controllers/RoleManagementController.cs.txt
- tools/authorization-v2-legacy-archive/source/Controllers/UserPermissionsController.cs.txt
- tools/authorization-v2-legacy-archive/source/Data/IdentitySeeder.cs.txt
- tools/authorization-v2-legacy-archive/source/Data/PermissionModel.cs.txt
- tools/authorization-v2-legacy-archive/source/Models/Permission.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AccountModuleAccess.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/PermissionAuthorization.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/PermissionMatrixGroups.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/PermissionService.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/PermissionService.V2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/PersonalPermissionCatalog.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/SidebarService.cs.txt
- tools/authorization-v2-legacy-archive/source/Views/RoleManagement/Audit.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/RoleManagement/Edit.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/RoleManagement/Index.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/RoleManagement/Permissions.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/RoleManagement/_ViewImports.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/Shared/_PermissionMatrix.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/Shared/_Sidebar.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/UserPermissions/Edit.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/UserPermissions/Index.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Views/UserPermissions/Preview.cshtml.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/AuthorizationActivationIssuerV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/AuthorizationBinaryDeploymentV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/AuthorizationCutoverOperationsV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/AuthorizationProductionPublisherV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/BackfillExecutorV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/BackfillPlannerV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/BackfillSnapshotV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/BackfillSourceProofV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/LegacyBaselineV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/LegacyPermissionMapV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Backfill/ProductionBackfillSafetyV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Endpoints/AuthorizationShadowBoundaryMiddlewareV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Services/AuthorizationV2/Endpoints/AuthorizationShadowFilterV2.cs.txt
- tools/authorization-v2-legacy-archive/source/Models/ViewModels/PermissionAdminViewModels.cs.txt
- tools/authorization-v2-phase9/artifact_inventory.py
- tools/authorization-v2-phase9/create_tests.py
- tools/authorization-v2-phase9/finalize_migration.py
- tools/authorization-v2-phase9/finish_runtime.py
- tools/authorization-v2-phase9/Inspect-ProductionHost.ps1
- tools/authorization-v2-phase9/prepare_cleanup.py
- tools/authorization-v2-phase9/rewrite_runtime.py
- tools/authorization-v2-phase9/rewrite_startup.py
- tools/authorization-v2-phase9/visual_check.py
- tools/NhatTanHRM.AuthorizationV2.Backfill/Program.cs
- tools/NhatTanHRM.AuthorizationV2.Backfill/NhatTanHRM.AuthorizationV2.Backfill.csproj
- tools/NhatTanHRM.AuthorizationV2.Backfill/README.md
- tools/workspace-phase5/finish_ui.py
- tools/workspace-phase5/integrate.py
- tools/workspace-phase5/Invoke-OfflineChecks.ps1
- tools/workspace-phase6/integrate.py
- tools/workspace-phase6/Invoke-OfflineChecks.ps1
- tools/workspace-phase7/integrate.py
- tools/workspace-phase7/Invoke-OfflineChecks.ps1
- tools/workspace-phase8/integrate.py
- tools/workspace-phase8/Invoke-OfflineChecks.ps1
- tools/workspace-phase8/update_docs.py
- docs/WORKSPACE_DEVELOPMENT_ACTIVATION_PLAN.md
- tools/architecture-simplification/cleanup_consumers.py
- tools/architecture-simplification/cleanup_obsolete.py
- tools/architecture-simplification/finish_sources.py
- tools/architecture-simplification/preserve_business_tests.py
- tools/architecture-simplification/refactor.py
- tools/architecture-simplification/update_tests.py

## Kiểm thử nghiệp vụ được giữ và chuyển

- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\WorkflowAcceptance.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\WorkflowAcceptance.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\WorkflowHttpScenarios.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\WorkflowHttpScenarios.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\WorkflowInboxAcceptance.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\WorkflowInboxAcceptance.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\WorkflowLifecycleAcceptance.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\WorkflowLifecycleAcceptance.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\WorkflowMigrationAcceptance.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\WorkflowMigrationAcceptance.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\BusinessFixture.cs → tests\NhatTanHRM.Tests\Shared\BusinessFixture.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\BusinessHost.cs → tests\NhatTanHRM.Tests\Shared\BusinessHost.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\BusinessHttpTests.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\BusinessHttpTests.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\MappingHttpScenarios.cs → tests\NhatTanHRM.Tests\ApprovalWorkflow\MappingHttpScenarios.cs
- tests\NhatTanHRM.AuthorizationV2.Phase9Tests\RetiredAuthorizationSqlGuard.cs → tests\NhatTanHRM.Tests\Shared\RetiredAuthorizationSqlGuard.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/BusinessRegression.cs → tests/NhatTanHRM.Tests/ApprovalWorkflow/BusinessRegression.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/SidebarCrudRegression.cs → tests/NhatTanHRM.Tests/ApprovalWorkflow/SidebarCrudRegression.cs
- tests/NhatTanHRM.AuthorizationV2.Phase9Tests/NotificationCleanupTests.cs → tests/NhatTanHRM.Tests/ApprovalWorkflow/NotificationCleanupTests.cs

Các kịch bản scope/deny/IDOR/CSRF/account/sidebar/Excel/workflow/notification được giữ, chỉ bỏ assertion về activation/chữ ký/release. SQL/HTTP fixture không tự tạo database và không được chạy trên HRM_DB. Bộ kiểm tra offline hiện hành nằm trong solution.

## Thành phần database không xóa

Giữ các migration đã áp, bảng/mappings archive/backfill và AuthV2AuditLogs, toàn bộ release journal/receipt cũ và cả bốn trigger đang có. Không có lệnh gỡ trigger trong đợt refactor; metadata Workspace chỉ thêm qua9 migrations hiện hữu.
