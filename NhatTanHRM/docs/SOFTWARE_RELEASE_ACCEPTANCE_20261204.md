# Nghiệm thu release sau Phase 9 và chuẩn bị kích hoạt Workflow — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Kết luận

Đã triển khai và nghiệm thu cơ chế release dùng chung trên database riêng và package publish thật: signed manifest, preflight/plan có chữ ký, apply migration allowlist, backup/restore thật, startup gate, version/status/health, rollback ghi nối tiếp và Development tách khỏi HRM_DB. Workflow đã kiểm lại, giữ ANY và thứ tự Nhân viên → Phòng ban → Chi nhánh; không viết lại chức năng đã hoàn thành.

**Dừng trước production apply như yêu cầu.** HRM_DB chỉ được SELECT migration history và metadata schema. Không chạy backup/migration/seeder/cleanup/backfill, không sửa journal/hash, không bật SchemaReady/Enabled và không triển khai website production. Không sửa/dừng/khởi động ISUP Worker. Toàn bộ phát hành/thử lỗi/restore/restart/rollback chạy trên database tên allowlist. Database test và backup được giữ lại, không DROP/xóa dữ liệu.

Hướng dẫn vận hành và giao diện: [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md). Thiết kế gốc: [AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md](AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md).

## Kết quả thực chạy trên mã cuối

| Bộ kiểm tra | PASS | FAIL | SKIP | Bằng chứng trong `artifacts/software-release/` |
|---|---:|---:|---:|---|
| Release/backup/rollback/gate/83 bảng dữ liệu | 40 | 0 | 0 | `final-release-tests.txt`, `release-acceptance.json` |
| Package publish thật, CLI/Program/Kestrel/Development | 13 | 0 | 0 | `published-tests.txt`, `published-acceptance.json`, `published-*.txt` |
| Workflow SQL/HTTP/migration/inbox | 274 | 0 | 0 | `workflow-tests.txt`; chi tiết `artifacts/approval-workflow/acceptance.json` |
| Edge desktop/mobile, lưu cấu hình và quyền hạn chế | 22 | 0 | 0 | `browser-tests.txt`; `artifacts/approval-workflow/visual-results.json`, PNG |
| Phase9 Business/Auth/Account/Notification/Sidebar/Admin | 612 | 0 | 0 | `phase9-regression.txt`: 375/46/14/5/109/63 |
| Authorization V2 unit | 130 | 0 | 0 | `v2-unit-tests.txt` |
| Authorization V2 SQL mới | 29 | 0 | 0 | `v2-sql-tests.txt` |
| Attendance | 51 | 0 | 0 | `regression-Attendance.txt` |
| Scheduling | 83 | 0 | 0 | `regression-Scheduling.txt` |
| WorkRequestNotification | 34 | 0 | 0 | `regression-WorkRequestNotification.txt` |
| Startup database/environment | 9 | 0 | 0 | `f5-release.txt` |
| ISUP History unit, không chạy native Worker | 16 | 0 | 0 | `isup-history-tests.txt` |

Tổng **1.313 assertions PASS, 0 FAIL trong các bộ đã chạy**; có tình huống chồng lặp giữa các bộ, không phải 1.313 ca duy nhất. Không cộng các lượt thất bại trung gian hoặc số PASS nghiệm thu cũ. Build Release toàn `NhatTanHRM.slnx`, gồm website/Worker/CLI và các project trong solution: **0 lỗi, 0 cảnh báo**, `final-build-log.txt`. Ba regression console ngoài solution đã chạy riêng đầy đủ. `git diff --check` không có lỗi whitespace.

Wrapper PowerShell Verify → export Status đã chạy thật trên package test và trả STARTUP_PASS/STATUS đúng version (`wrapper-tests.txt`, `wrapper-status.json`). Ba script được parse bằng Windows PowerShell parser, 0 lỗi cú pháp. Không cộng các kiểm wrapper/parser vào tổng assertions trên để tránh lẫn đơn vị.

**SKIP 3 nhóm**, chưa được coi là PASS:

1. Cài PWA trên Android/iOS thật.
2. Push tới thiết bị thật, foreground/background và chuyển người/cấp.
3. Tích hợp host IIS thật: máy nghiệm thu không có W3SVC. Đường Kestrel/CLI được thực chạy; không tự cài IIS hay đổi hosting hiện tại. Script IIS chỉ parse/review, không dừng site production.

Không chạy lại các runner cleanup/backfill/production-activation lịch sử. Không dùng `dotnet test` không thực thi console tests để thay thế kết quả trên.

## Artifact chính xác đã kiểm

- Package: `artifacts/software-release/candidate-reviewed-09623151`.
- Version: `2026.12.04.1`.
- Commit metadata: `80851a9ed4ede4249027f5527c328d7414fb324b+dirty` — working tree có thay đổi chưa commit, không tự commit/push.
- PackageHash: `0197D3AECB2DDA933F7F772334BF8ACFFE76D30CC03FCD998FDAB1E0A407F3A5`.
- AssemblyHash publish: `79D25F5D85FF47878CC68EAC634A6A541A88ABEA0DF5B122642D2AAE219E7032`.
- SourceHash: `788BDC5F3CBDC0D0A58E7F88D7DA874F6E9A61A395C3F828DC194C8438B880DA`.
- Release SQL test DB: `HRM_AuthorizationV2Test_20261204_0e756ef1`.
- Published package test DB: `HRM_AuthorizationV2Test_20261204_b3462329`.

**Chữ ký hiện tại là khóa test**, private key ngoài Git/package trong thư mục Temp theo fixture. Không cài public key test làm trust anchor production. Cần chuẩn bị khóa production có ACL, tạo/ký và nghiệm thu đúng artifact/plan production trước apply. Không diễn giải việc package test Healthy là đã được cấp quyền phát hành production.

CLI trong package thực hiện verify-package → preflight bằng mật khẩu Identity/SuperAdmin thật trên bản sao → sign-plan → apply → verify-startup. Website từ chính thư mục publish khởi động trên loopback bằng gate release thật hai lần, render form login có antiforgery. Lần thứ ba dùng Development/test DB, tạm chuyển manifest test ra ngoài package và vẫn khởi động bình thường; manifest được đưa lại nguyên byte sau kiểm. Không dùng flag rehearsal trong lần Development này. Package sau các lần khởi động vẫn khớp toàn bộ file hashes; health/status đúng receipt active.

## Cơ chế thực tế, giữ đơn giản

- Hai thành phần trong ứng dụng: `Services/Releases/ReleasePackage.cs`, `ReleaseCoordinator.cs`; CLI `tools/NhatTanHRM.Release`; ba script PowerShell trong `tools/software-release`. Không thêm table/model EF hoặc hệ quyền deploy riêng.
- Tái sử dụng AuthV2AuditLogs và SuperAdmin singleton/Identity, archive checksum và guards. Sự kiện release/health có chữ ký, nối predecessor hash/operation/actor/backup; trigger bootstrap chặn UPDATE/DELETE journal cũ và mới. Journal Phase9 cũ giữ nguyên byte. Reader cleanup pin registry lịch sử Phase9, không so nhầm lịch sử với registry của release mới; registry active kiểm bằng manifest đã ký và binary current.
- File lease cũ cộng SQL session application lock dùng chung giữa website và coordinator, chặn hai host/deployment kể cả account/machine khác. Apply chỉ khi website đã dừng; nó không dừng Worker. Khóa cấu hình V2 dưới Serializable và tái kiểm baseline bảo vệ race/stale.
- Candidate phải được trusted verifier nằm ngoài package kiểm **trước khi chạy CLI candidate**. Production trust anchor cố định ở ProgramData, không do candidate config lựa chọn. Private key không nằm trong Git/package, RSA-PSS SHA-256 tối thiểu 3072.
- Manifest phủ DLL phụ thuộc/config template/deps/runtimeconfig/static assets; reject sửa/thừa file và reparse point. Các thư mục runtime cố định bị loại khỏi immutable file set để app có thể ghi dữ liệu; chúng phải backup/copy riêng khi maintenance, không được chứa code tùy ý do operator thêm.
- SQL migration generator dùng context mới cho mỗi lần sinh, tránh số biến SQL nội bộ làm hash khác giữa các lần Generate. Allowlist yêu cầu đúng pending IDs, exact SQL hash và target history. Reject cleanup/historical/raw SQL, DML update/delete, drop table/column, đụng Identity/V2/attendance và thay đổi cột có nguy cơ mất dữ liệu; các trường hợp đặc biệt cần review riêng, không có cờ override để bỏ kiểm.
- Schema fingerprint gồm column/type/nullability/index/filter/constraints/definitions/FK actions/trust/disabled/computed/default/trigger state. Manual drift không được nhận làm release/rollback chỉ vì migration history còn giống nhau. Rollback chỉ về package đã có receipt và schema/history khớp, không chạy Down và không rollback quyền.
- Backup SQL COPY_ONLY/CHECKSUM/VERIFYONLY có receipt msdb; restore DB test **mới**, CHECKDB và kiểm auth/archive/journal; không WITH REPLACE. Business row proof trong test băm đầy đủ từng row trên SQL rồi truyền row hashes, tránh kéo toàn bộ RawPayload attendance lên client.
- Development dùng `ConnectionStrings:DevelopmentConnection` và test DB allowlist; không yêu cầu manifest, không tự seed/migrate. Development/flag cũ không mở HRM_DB. Rehearsal flag chỉ test DB + loopback, dùng ephemeral keyring và không background notification/push/contract publishers.

Các trạng thái/stale/replay/chữ ký sai/package UI bị sửa/lease giữ/timeout cấu hình/schema drift đã có kiểm âm. Inject lỗi tại BackupVerified/MigrationApplied/JournalSaved chứng minh rollback; lỗi sau DatabaseCommitted chứng minh status tìm lại đúng operation không áp dụng lại migration. Health mới không kế thừa health version cũ. Current schema/history và dữ liệu quyền/Identity/audit được đối chiếu trước/sau.

## Đối chiếu production và migration

`production-schema-readonly.json` xác nhận `Hoang/HRM_DB`, 56 migration đã áp dụng. **Chỉ SELECT**, không dùng `--production-gates` cleanup cũ. `production-readiness.json` đối chiếu:

- Schema fingerprint baseline bằng nhau: `F6CB9753DFA02BF7F7616FB458C7C3428A5306CB9EBE0E8D8CB26F69DEE70F9B`.
- History production và bản sao giống từng ID/thứ tự; còn thiếu đúng hai migration `20261204075608_AddDepartmentApprovalWorkflows` và `20261204081048_AllowSystemWorkflowReassignment`.
- Sau rehearsal fingerprint schema mới: `70EFD837143663C1E12B908E4E898C203063E9A789E313ED1F4F89C1F08B1DDB`.
- **83 bảng gốc giữ nguyên data hashes** trước/sau; EF history và sự kiện release/audit mới được đối chiếu riêng. Legacy journal/audit JSON prefix giữ nguyên; không chỉnh hash để qua gate.

Bản sao xuất phát từ backup test hậu cleanup đã giữ từ lần nghiệm thu trước, đã đối chiếu cùng schema/history với production hiện tại; không giả định mọi giao dịch business của production hiện tại bằng snapshot cũ. Trước apply thật phải backup mới, tái preflight trạng thái hiện tại và restore-test; không dùng số liệu cũ như bằng chứng dữ liệu production không đổi tới thời điểm deploy.

Hai migration nghiệp vụ đã Down/Up/constraint/duplicate/FK/nullable/downgrade-guard được kiểm ở workflow suite; release suite dùng history/DDL thật trên bản sao hậu cleanup, áp dụng chính hai Up operations + history trong transaction. Actor nullable Down bị chặn khi có audit hệ thống như thiết kế; không tạo employee giả.

## Kiểm lại cấu hình và nghiệp vụ workflow

274 SQL/HTTP assertions và 22 Edge assertions kiểm lại: branch/department/employee defaults, nhiều reviewer/cấp, cấp 2 optional, multi-type và bulk transaction, reset kế thừa, effective source, snapshot bất biến, reassign/audit/revocation, scope/download/evidence, inbox server filter/paging (206 đơn tới trang 9), race approve/reject/approve-reassign, lock timeout, file rollback và replay; bốn loại đơn hai cấp, hồ sơ một cấp và từ chối, legacy no-snapshot. Cấp cuối mới ghi dữ liệu phép/tăng ca/giải trình/hồ sơ.

Lỗi phát hiện thêm và sửa: `WorkRequestNotificationAccess.CanPushReview` kiểm Subscribe theo **người nhận**; trước đó dùng requester nên PersonalNotifications.Subscribe Self có thể chặn reviewer. Management View+Approve/Reject vẫn kiểm theo bản ghi mục tiêu, giữ chặn tự duyệt/ngoài scope. Thêm 3 assertions dùng engine V2 thật, Notification suite từ 31 lên 34 PASS. Không thay engine/catalog/nghiệp vụ phân quyền V2 hoặc tự cấp quyền.

## Những việc còn phải được phê duyệt/thực hiện

1. Review diff/source/package và khóa/trust/hosting/secret/ACL cụ thể. Giữ cách hosting/Windows identity hiện tại nếu phù hợp, không cài kiến trúc hosting mới chỉ để release; bảo toàn DPAPI/SDK/Worker path.
2. Tạo/ký và nghiệm thu artifact/plan bằng khóa production được bảo vệ; không dùng khóa test. Chạy fresh preflight và backup/restore trước khi apply. Không cần chạy lại cleanup hoặc sửa journal.
3. User phê duyệt **trước mọi production apply**. Chưa áp dụng hai migration, cài trust anchor, đổi hosting, bật SchemaReady/Enabled hoặc tạo đơn giả production trong lượt này.
4. Sau apply/smoke hợp lệ mới SchemaReady=true, cấu hình người duyệt/quyền theo runbook, rồi bật Enabled từng loại đã sẵn sàng. ANY giữ nguyên; không tắt SchemaReady khi đã có snapshot.
5. Nghiệm thu thủ công PWA/push trên thiết bị thật và hosting cụ thể. Checklist đầy đủ ở [báo cáo workflow trước](APPROVAL_WORKFLOW_ACCEPTANCE_20261204.md); không thay bằng manifest metadata hay test scope.

Đã hoàn tất triển khai và nghiệm thu **trên database test** cùng bộ lệnh/runbook để review. Hệ thống production chưa được cập nhật/kích hoạt; không được báo workflow đã chạy trên production trước bước phê duyệt và vận hành thực tế trên.
