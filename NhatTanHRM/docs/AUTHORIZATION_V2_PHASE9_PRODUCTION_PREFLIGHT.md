# Phase 9 — preflight production theo PolicyVersion 2

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


**Cập nhật sau xác nhận: production đã triển khai và restart thành công.** Đọc [AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md](AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md) để xem kết quả/backup/giới hạn. Các trạng thái chờ xác nhận và lệnh deployment ở tài liệu này là lịch sử trước triển khai, không chạy lại trên HRM_DB đã cleanup.

Cập nhật 04/12/2026, nhánh `refactor/authorization-v2`. Đây là kết quả mới nhất, thay thế blocker delta trong bàn giao trước. **TechnicalPreflightPassed=true; CanDeploy=false; chưa có xác nhận triển khai.** Không migration/deploy HRM_DB, không reset quyền/version, không backfill, không commit/push. Không khởi động, dừng hoặc sửa ISUP Worker.

## Delta Defaults tại audit #5

| ID | Permission | Chức năng và giới hạn |
| --- | --- | --- |
| 142 | `PersonalWorkTasks.Review` | Duyệt kết quả công việc trong luồng cá nhân. Resolver và MyWork kiểm trạng thái chờ duyệt, người duyệt được giao và quyền truy cập bản ghi. Không cấp quyền quản lý toàn công ty. |
| 143 | `PersonalWorkTasks.SharedView` | Xem không gian công việc chung khi có workspace hợp lệ theo chi nhánh/phòng ban. Cần `PersonalWorkTasks.View`; quan hệ công việc và phạm vi tiếp tục được kiểm tra. |
| 144 | `PersonalWorkTasks.SharedCreate` | Tạo nội dung công việc/nhóm trong không gian chung khi có workspace hợp lệ. Tạo công việc còn cần quyền Create và các kiểm tra nghiệp vụ tương ứng. |

Nguồn: PermissionCatalogV2, EndpointResourceResolverV2.MyWork và MyWorkController. Cả ba thuộc Personal, hợp lệ cho Defaults. Việc thêm Defaults không loại bỏ các explicit deny hay kiểm tra scope/quan hệ nghiệp vụ.

Audit #5 lúc **04:39:31 UTC / 11:39:31 giờ Việt Nam** chỉ thêm 142/143/144, không xóa quyền. Actor khớp SuperAdmin singleton hiện hành. Defaults hiện tại khớp chính xác AfterJson; tái dựng cấu hình version 1 bằng BeforeJson khớp hash publication phase8, bao gồm role grants, overrides, scope và singleton. Không có audit quyền tiếp theo hoặc tăng version không được giải thích. Lý do audit lưu là một ký tự `Đ`; đủ điều kiện kỹ thuật của service hiện tại, nhưng không suy diễn ý định kinh doanh từ nội dung ngắn đó.

**Delta hợp lệ về kỹ thuật và có audit; giữ nguyên PolicyVersion=2.** Không sửa dữ liệu HRM_DB để quay về baseline cũ.

## Baseline production mới và diễn tập thực tế

Baseline được capture bằng DLL phase8 SHA256 `98FA1D488B4D6B69E76DF6EB7ABE8492F76AE032323D408113B44322023BB7E1`, HintPath cố định. Các context production chỉ cho SELECT, transaction đọc rollback; BACKUP/VERIFYONLY dùng connection riêng. Không chạy Program/seeder/worker trên HRM_DB.

- PolicyVersion=2; ConfigurationHash=`CB0EE20F7FE858034307E8FE2432CE688805A58D0A4483AB6F84F50FAB44498C`.
- 740 quyết định (5 tài khoản x 148 quyền), hash `65B66A84E17161ED19B03E8B102D219C7666566BF79C3804838BC0CE14672E33`.
- 82 bảng nghiệp vụ/Identity/V2, audit prefix đến ID=5 và 10 nguồn retired.
- Legacy fingerprint vẫn `A04A0CFFE9DB5024ED156E39243DE63DC8C5380E587B9063ACBFD5ED6B06BABB`.
- Production backup **#1089**, FULL COPY_ONLY/CHECKSUM/COMPRESSION, VERIFYONLY thành công. Path đầy đủ trong `production-preflight/preparation.json`. Backup chỉ thêm receipt ở msdb/file backup, không đổi dữ liệu quyền/nghiệp vụ hoặc recovery chain.
- Restore sang DB mới `HRM_AuthorizationV2Test_20261204_bea66217`, kiểm tra khớp baseline production trước khi cleanup.
- Cleanup chỉ chạy trên DB bản sao. Sau cleanup, backup/VERIFYONLY và restore tiếp sang DB mới `HRM_AuthorizationV2Test_20261204_b97a5981`. Không dùng REPLACE, không restore đè HRM_DB.

Để kiểm thử journal trên bản sao có tên DB khác, test append một RuntimeBundle **TEST ONLY** đổi database binding trên clone; không sửa các audit gốc và không đổi cấu hình/version/quyền. Audit prefix production được kiểm byte-for-byte trước/sau. Evidence production dùng hash publication HRM_DB gốc, không dùng binding clone.

Kết quả: toàn bộ 740 quyết định quyền/phạm vi/nguồn, 82 bảng nghiệp vụ/Identity/V2 và audit gốc giữ nguyên. Archive đủ 8 bảng + 2 tập module claims, payload JSON khớp nguồn, count và SHA256 UTF-16LE hợp lệ; UPDATE/DELETE bị chặn. Restore giữ toàn bộ dữ liệu, quyền và checksum archive. Các claims Identity khác được giữ. Bản sao đã cleanup, không chạy lại từ đầu trên DB này.

## Kết quả mới trên binary triển khai hiện hành

| Bộ kiểm tra | PASS | FAIL còn lại |
| --- | ---: | ---: |
| Capture/audit delta/backup production/bản sao | 17 | 0 |
| Cleanup/parity/failure/restore/restart trên bản sao production | 72 | 0 |
| Production deployment gates, chỉ đọc HRM_DB | 32 | 0 |
| Core | 130 | 0 |
| SQL | 29 | 0 |
| Identity HTTP/cookie/CSRF | 46 | 0 |
| Administration HTTP | 63 | 0 |
| Sidebar/CRUD | 109 | 0 |
| Business HTTP/workflow | 374 | 0 |
| Account CRUD/audit | 14 | 0 |
| Notification scope | 5 | 0 |
| **Tổng kiểm tra mới** | **891** | **0** |

Các kết quả 872 PASS và baseline phase8 393 PASS ở bàn giao trước là lịch sử riêng, không cộng lặp vào 891. Desktop/mobile 30 PASS trước đó được giữ làm bằng chứng giao diện với cùng SourceHash; hai lần restart HTTP trên bản sao production nằm trong 72 PASS mới. Worker build Release riêng và solution build: **0 warning/error** với NuGetAudit bật. Worker không được chạy trong kiểm thử. Các lỗi đầu của công cụ preflight (guard chặn EF introspection và kiểm hash binary cũ) đã sửa, chạy lại thành công; không dùng log thử lỗi làm evidence PASS.

SourceHash vẫn `CAE5B38F68DBEDDA552D4061DCA70A05DC132834FBF25CAC3CF6F0913E2C9277`.
**AssemblyHash triển khai mới** `96AE564135E1944443600B67D52963CFDD32AF18315854D72CE986E2F77907B1`, được ràng buộc với hồi quy và diễn tập mới; không dùng hash `93EAD2...` của lần nghiệm thu trước.
MigrationHash=`B6D8C022F07BE8E9B8462D399E42C2DE8980A9056F8BAF0761FEC4CCA39EEDB5`.

Artifact mới đều ở `artifacts/authorization-v2-phase9/production-preflight/`: preparation.json, baseline-snapshot.json, parity-evidence.json, parity-tests.txt, gate-evidence.json, gate-tests.txt, các log hồi quy, host-status.json và worker-build.txt. Dữ liệu baseline/backup production nằm cục bộ, thư mục artifacts được gitignore.

## Gate, website, drain và Worker

32 gate PASS xác minh đúng server/database, không drift so với baseline mới, audit không thêm dòng, publication chain/registry trước cleanup đúng, source/assembly/migration/configuration/decision hash khớp, chỉ migration cleanup đang pending, proof trong hai giờ, đủ suite, Identity guard và SuperAdmin hợp lệ. Không có SQL object hoặc FK ngoài danh sách phụ thuộc vào tám bảng sẽ xóa. Backup production được VERIFYONLY lại sau rehearsal.

Lease production hiện lấy được và instance thứ hai bị từ chối, rồi giải phóng ngay. Trên clone đã kiểm chứng freeze chờ request đang chạy, chặn request mới, resume sau giải phóng/thất bại; ba fault hooks BackupVerified/MigrationApplied/JournalSaved thực sự được tới và rollback đúng. Permit binding/one-shot được kiểm trong bộ nhớ; **không đặt SESSION_CONTEXT cleanup permit trên HRM_DB**. DeployAsync vẫn phải tự cấp/consume permit sau backup mới trong transaction có applock.

Lúc **13:27 giờ Việt Nam**, kiểm tra process gồm dotnet/app/IIS và service không thấy website hoặc Worker ứng với repo; không có listener 5057/7189, GET Login hai cổng đều không kết nối. Không dừng/start tiến trình nào. Đây là trạng thái website không phục vụ, không phải bằng chứng HTTP production đã đạt. Single-instance dùng lease local cùng Windows account/temp; không tuyên bố bảo vệ cụm nhiều máy hoặc mọi tài khoản Windows.

Worker source không có diff, không tham chiếu engine/bảng Legacy hoặc startup migration/seeder; sử dụng ApplicationDbContext và bảng chấm công. Build compatibility riêng đạt, 82 bảng dữ liệu được giữ nguyên trong rehearsal; lock website không được Worker dùng, drain bỏ qua device/minimal API ingestion. Đã xác minh tương thích source/build/schema; không nghiệm thu kết nối thiết bị thực khi Worker không chạy. Không thay thư mục binary Worker đang triển khai.

## Evidence và việc còn chờ

`artifacts/authorization-v2-phase9/cleanup-production-evidence.json` đã được tạo sau khi các gate/hồi quy mới đạt, đúng schema CleanupEvidenceV2 và trạng thái HRM_DB version 2. Đây là **bằng chứng kiểm thử**, không phải xác nhận triển khai và không phải SQL permit. Gate-evidence.json giữ `CanDeploy=false`, `UserConfirmed=false`.

Evidence có hạn **hai giờ kể từ TestedAt của bộ kiểm tra thực cũ nhất**. Trước triển khai cần chạy lại preflight nếu quá hạn hoặc source/binary/configuration/decision/publication thay đổi; không sửa timestamp để vượt gate. Không chấp nhận proof cũ chỉ vì người dùng đã xác nhận. Khi chạy deployment, service vẫn bắt buộc tạo backup mới, verify, freeze/admission và cấp permit tại thời điểm thực hiện.

Evidence hiện tại hết hạn **15:22:50 ngày 04/12/2026 giờ Việt Nam (08:22:50 UTC)**. Preflight kiểm tuổi của parity và từng suite; chạy lại gate không đẩy TestedAt lên để gia hạn một bộ kiểm tra cũ.

Các điều kiện vận hành còn thiếu:

1. Xác nhận riêng của người dùng cho migration/deploy production và maintenance window.
2. Kiểm lại process/listener cùng account tại thời điểm triển khai; không có website thứ hai hoặc process khác dùng cùng binary. Chưa có production HTTP smoke vì website hiện dừng.
3. DeployAsync tự tạo backup mới và permit trong tiến trình; evidence hiện tại không thay thế bước này.
4. Sau deploy cần login Identity thật/CSRF, kiểm quyền và dữ liệu theo baseline mới, 10 archive/checksum, journal, rồi restart không cờ deployment và kiểm lại. Worker/device thực nếu cần nghiệm thu vận hành là một bước riêng, không tự khởi động trong phiên này.

## Lệnh kiểm tra và triển khai có điều kiện

Chạy tại repo root. Các lệnh sau không deploy:

```powershell
dotnet build NhatTanHRM.slnx -c Release --no-restore --artifacts-path artifacts/authorization-v2-phase9/build -p:NuGetAudit=true
dotnet artifacts/authorization-v2-phase9/build/bin/NhatTanHRM.AuthorizationV2.Phase9Tests/release/NhatTanHRM.AuthorizationV2.Phase9Tests.dll --verify-build
dotnet artifacts/authorization-v2-phase9/build/bin/NhatTanHRM.AuthorizationV2.Phase9Tests/release/NhatTanHRM.AuthorizationV2.Phase9Tests.dll --production-gates
powershell -NoProfile -ExecutionPolicy Bypass -File tools/authorization-v2-phase9/Inspect-ProductionHost.ps1
```

Chỉ sau xác nhận riêng, gate còn hợp lệ và kiểm lại single-instance, lệnh deployment chính xác:

```powershell
dotnet run --project src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-build --no-restore --artifacts-path artifacts/authorization-v2-phase9/build --launch-profile https -- --authorization-v2-cleanup-deploy
```

Sau thành công restart cùng lệnh nhưng bỏ `-- --authorization-v2-cleanup-deploy`. Không chạy `dotnet ef database update`, không activation/backfill lại; không rollback về phase8 sau khi schema đã drop. Nếu lỗi trước commit, kiểm rollback trước khi phục vụ lại phase8; nếu sau commit, giữ fail-closed và sửa tiến. **Phiên này không chạy lệnh triển khai.**
