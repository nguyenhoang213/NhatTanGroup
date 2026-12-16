# Đối chiếu chuẩn bị sử dụng Quy trình duyệt — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Điểm dừng và phát hiện thực tế

Lượt này chỉ kiểm tra Git, file và SELECT database; không cài trust anchor, tạo/đổi khóa, apply migration, ghi health, restart website hay tác động ISUP Worker. Không chạy lại cleanup Phase 9. Trạng thái thực tế đã tiến xa hơn báo cáo nghiệm thu ban đầu: trust anchor, package production và receipt triển khai đã tồn tại trước lượt kiểm tra này. Không thể báo cáo rằng hệ thống vẫn đang ở bước trước triển khai. Không xác định được sự phê duyệt cho lần triển khai trước từ các bằng chứng đã đọc.

## 1. Package chính thức hiện có

- Đường dẫn: `C:\Users\hoang\AppData\Local\NhatTanHRM\Releases\2026.12.04.1`.
- Version: `2026.12.04.1`.
- PackageHash xác minh hiện tại: `E0CB38C81E1FF39398C95E2D1A44F1303475CD6DB22C9C793F2B3385785A95A4`.
- AssemblyHash: `79D25F5D85FF47878CC68EAC634A6A541A88ABEA0DF5B122642D2AAE219E7032`.
- SourceHash: `788BDC5F3CBDC0D0A58E7F88D7DA874F6E9A61A395C3F828DC194C8438B880DA`.
- Metadata commit package vẫn là `80851a9ed4ede4249027f5527c328d7414fb324b+dirty`; không đổi thành clean commit bằng tay.
- Git hiện tại sạch trước khi viết báo cáo này, HEAD và remote main cùng `6c0026356e9e340123a53a811e11f1314d9171ce` (đã kiểm tra bằng `git ls-remote`).
- Khóa production có sẵn, khác khóa test theo hồ sơ chuẩn bị; public key fingerprint được ghi trước đây: `28E3BFEF54725516F184E6A5AEAAA75AA813D9BCABB6F5DFE58E4CFDEB2CCA02`. Không đọc nội dung private key. ACL thư mục khóa hiện chỉ HOANG\hoang, Administrators và SYSTEM có FullControl. Chưa xác minh bản sao khóa ở kho bảo mật độc lập.

## 2. Kết quả kiểm tra package

Trusted verifier đã tồn tại tại `C:\ProgramData\NhatTanHRM\ReleaseTools\v1\NhatTanHRM.Release.dll`. Chạy verify-package thành công với public key cố định `C:\ProgramData\NhatTanHRM\ReleaseTrust\release-public.pem`; hash như trên. Đối chiếu đủ 466 immutable file entries với package test: giống hoàn toàn. Verify-startup trả STARTUP_PASS; GET trang đăng nhập host hiện tại trả HTTP 200, có antiforgery. Bằng chứng nằm tại `artifacts/software-release/predeployment-review/package-comparison.json` và `http-smoke.json`.

Kết quả 1.313 assertions được chấp nhận từ lần nghiệm thu trước; không nhận là đã chạy lại 1.313 assertions trên manifest production trong lượt này. Package test có manifest/chữ ký khác production. Cần đọc kết quả so sánh file set cùng bằng chứng verifier, không chỉ dựa AssemblyHash. Chưa chạy lại toàn bộ rehearsal production-signed package trên bản sao trong lượt này.

## 3. Database và hosting thực tế

SELECT lúc `2026-12-04T15:36:18Z`: `Hoang/HRM_DB`, 58 migrations, pending rỗng. SchemaHash `70EFD837143663C1E12B908E4E898C203063E9A789E313ED1F4F89C1F08B1DDB` trùng schema hậu rehearsal.

Receipt đã ký được Status xác minh: operation `01e251ce-5276-4420-897c-4642dd249339`, AppliedAt `2026-12-04T15:22:00.9400607Z` (22:22 giờ Việt Nam), previous version `phase9`. Health hiện lưu trong DB là Healthy, thời điểm `15:23:47Z`. Đây là health do lần vận hành trước ghi, không phải xác nhận mới cho toàn bộ giao diện workflow.

Website Kestrel PID 10044 chạy từ package trên, nghe `0.0.0.0:7189` và `0.0.0.0:5057`, không dùng IIS. Có tiến trình Debug PID 23576 riêng, không thấy cổng lắng nghe trong lần kiểm tra. Worker PID 34848 nghe 7660/7661, giữ nguyên. Không tự dừng bất kỳ tiến trình nào. Chưa xác minh reverse proxy, tên miền/certificate bên ngoài và cấu hình môi trường đầy đủ của process. Hồ sơ khởi động có `WorkflowEnabled=false`; chưa coi đó là chứng minh trực tiếp tất cả feature flags đang có hiệu lực.

Đây là kiểm tra readiness chỉ đọc. Không tạo preflight plan production mới: Release Coordinator yêu cầu machine trust và xác thực SuperAdmin; version hiện đã phát hành và pending rỗng nên không thể tái sử dụng plan áp dụng hai migration cũ. Không bỏ gate để tạo plan mới.

## 4. Hai migration

1. `20261204075608_AddDepartmentApprovalWorkflows`: thêm DepartmentId nullable vào ApprovalWorkflows, thay filtered unique index mặc định chi nhánh, thêm index phòng ban, check constraint và FK Restrict tới Departments.
2. `20261204081048_AllowSystemWorkflowReassignment`: đổi ApprovalActionLogs.ActorEmployeeId thành nullable.

Cả hai đã có trong history thực tế. Up không có DML cập nhật/xóa dữ liệu nhân viên, chấm công, Identity, phân quyền hay đơn từ; không xóa bảng/cột hoặc audit lịch sử. FK không xóa dây chuyền Department. Kiểm thử trước chứng minh 83 bảng gốc giữ nguyên data hashes trên bản sao. Không dùng kết quả đó để khẳng định mọi dữ liệu production hiện tại bằng bản sao cũ. Không chạy Down: audit hệ thống có thể khiến Down bị chặn.

## 5. Backup và phục hồi

Receipt ghi backup set 1141, đường dẫn `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_before_AuthorizationV2Cleanup_20261204T152157Z_d3343e9357ac4e798b2b92d76c556fe5.bak`; restored test database `HRM_AuthorizationV2Test_20261204_6a6feed8`. Tên backup là helper lịch sử, không phải bằng chứng cleanup đã chạy lại. Chưa kiểm độc lập file backup/restore lần nữa trong lượt này.

File backup đã có tại `C:\Users\hoang\AppData\Local\NhatTanHRM\ProductionOps\2026.12.04.1\runtime-backup`, inventory `runtime-files.json`. Trước thay đổi tiếp theo: inventory và SHA256 mới cho PrivateUploads, wwwroot/uploads, App_Data và storage ngoài theo cấu hình; lưu sang thư mục mới có ACL, giữ secret/certificate/DPAPI, kiểm bản sao và dung lượng. Sao lưu private signing key riêng, không đưa vào package/file backup thông thường. Không coi bản backup trước đây là snapshot mới.

Mỗi release mới qua Coordinator phải COPY_ONLY/CHECKSUM, VERIFYONLY, restore vào database test tên mới, CHECKDB và kiểm guards trước DDL. Nếu lỗi trước commit: kiểm Status rồi xác nhận transaction rollback. Nếu đã commit: đọc receipt active trước mọi retry. Schema đã tiến nên bản phase9 cũ không mặc nhiên rollback được. Ưu tiên forward-fix qua gate; full restore database/file chỉ sau phê duyệt riêng về RPO/RTO và đối soát công nhận sau backup. Worker tiếp tục nhận công nên tuyệt đối không tự restore đè HRM_DB.

## 6. Gián đoạn dự kiến

Lượt kiểm tra này: 0 phút dừng website. Không cần triển khai lại cùng version/hai migration. Nếu chỉ kích hoạt SchemaReady hoặc Enabled bằng cấu hình host sau phê duyệt: dự trù 1–3 phút mỗi lần restart website, cần đo lại theo host/certificate thực tế. Nếu có release mới cần backup/restore: dự trù cửa sổ 15–30 phút, chưa phải cam kết vì chưa đo dung lượng và tốc độ backup mới. ISUP Worker phải tiếp tục chạy xuyên suốt; không dừng SQL Server.

## 7. Lệnh và trình tự tiếp theo

Các lệnh chỉ đọc có thể dùng để đối chiếu lại:

```powershell
$loc = Get-Content artifacts/software-release/production/locations.json -Raw | ConvertFrom-Json
dotnet $loc.Verifier --command verify-package --package $loc.Package --public-key $loc.PublicKey --settings NhatTanHRM
dotnet $loc.Verifier --command inspect --database HRM_DB --production true --settings NhatTanHRM --output artifacts/software-release/predeployment-review/schema.json
dotnet $loc.Verifier --command status --package $loc.Package --database HRM_DB --production true --public-key $loc.PublicKey --settings NhatTanHRM --output artifacts/software-release/predeployment-review/status.json
```

Không có lệnh Apply hợp lệ để chạy lại hai migration đã có. Không chạy lại prepare.ps1: script đó cài trust anchor và các vị trí đã tồn tại. Bộ lệnh release mới, backup/restore và xử lý lỗi ở SOFTWARE_RELEASE_RUNBOOK.md chỉ được áp dụng cho version/plan mới được phê duyệt và tương thích history thực tế. Không dùng dotnet ef database update.

Sau phê duyệt kích hoạt, operator giữ nguyên hosting/identity và secret ngoài package; đặt `ApprovalWorkflow__SchemaReady=true`, giữ cả bốn `ApprovalWorkflow__Enabled__LEAVE`, `OVERTIME`, `ATTENDANCE_EXPLANATION`, `PROFILE_CHANGE` bằng false rồi restart riêng website theo cách vận hành hiện tại. Chưa thực hiện bước này trong lượt kiểm tra.

Hướng dẫn trực tiếp trên giao diện sau khi được phép: SuperAdmin cấp ApprovalWorkflows.View/Edit với scope phù hợp cho người được chỉ định; Reassign chỉ khi có nhu cầu. Mở Chi nhánh → Quy trình duyệt, chọn từng loại đơn; chọn trưởng bộ phận cấp 1 theo đúng cặp chi nhánh–phòng ban, HCNS cấp 2 theo danh sách được phê duyệt. Tick nhân viên để cấu hình hàng loạt hoặc Chỉnh sửa cá nhân; kiểm cột nguồn/người duyệt hiệu lực. Giữ ưu tiên Nhân viên → Phòng ban → Chi nhánh, loại người gửi và người inactive/thiếu quyền khỏi reviewer hiệu lực. Chọn reviewer không tự cấp quyền duyệt.

Người duyệt phải có View + Approve/Reject theo loại đơn và scope, Download nếu cần minh chứng; kiểm bằng tài khoản thật được chỉ định. Mở Hộp thư duyệt, kiểm danh sách/chi tiết/quyền. Giữ ANY trong mỗi cấp. Người có Reassign chuyển người duyệt đơn chờ với lý do và kiểm timeline. Chỉ bật Enabled từng loại ở host sau khi cấu hình/quyền đạt; restart riêng website. Kiểm thông báo trong app và push foreground/background trên thiết bị thật cho giao dịch thực được phép; không tạo đơn giả. Checklist chi tiết đã có trong SOFTWARE_RELEASE_RUNBOOK.md. Chưa thực hiện hướng dẫn thao tác trên phiên đăng nhập production trong lượt này vì chưa có danh sách người được phê duyệt.

## 8. Rủi ro và việc còn thiếu

- Trạng thái thực đã vượt điểm dừng yêu cầu trước lượt này: cần người dùng xác nhận hướng xử lý dựa trên receipt, không triển khai lặp.
- Chưa xác minh trực tiếp SchemaReady và từng Enabled trong môi trường process, cấu hình reviewer, scope và thông báo thực; không tự chọn/cấp quyền.
- PWA/push thiết bị thật chưa nghiệm thu. HTTPS bên ngoài, cơ chế tự khởi động host và việc tồn tại process Debug cần đối chiếu trước restart.
- Chưa rehearsal lại toàn bộ manifest ký production trên bản sao trong lượt này; phân biệt kiểm byte và test chức năng.
- Cần xác minh backup/file inventory mới và bản sao khóa ở nơi bảo mật độc lập trước thay đổi tiếp theo.
- Giữ nguyên log bằng chứng có ACL vì log SQL có thể chứa thông tin nhân sự. Không công khai log thô.

Bằng chứng mới: `artifacts/software-release/predeployment-review/schema.json`, `status.json`, `package-comparison.json` và kết quả CLI trong phiên làm việc. Không mở rộng Release/Authorization V2 hoặc sửa mã nghiệp vụ.
