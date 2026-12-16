# Chuẩn hóa hồi quy theo Authorization V2 — 04/12/2026

## Kết quả

Đã chuyển ba bộ test từng FAIL trong nghiệm thu workflow sang contract V2. **Không sửa mã nghiệp vụ, engine/gate, controller, migration, Worker hay dữ liệu DB.** Không triển khai lại module Quy trình duyệt. Thiết kế phát hành được tách ở [AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md](AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md), đang chờ duyệt, chưa triển khai.

| Bộ thực chạy Release | PASS | FAIL | SKIP | Log |
|---|---:|---:|---:|---|
| AttendanceTests | 51 | 0 | 0 | `artifacts/regression-v2-Attendance.txt` |
| SchedulingTests | 83 | 0 | 0 | `artifacts/regression-v2-Scheduling.txt` |
| WorkRequestNotificationTests | 31 | 0 | 0 | `artifacts/regression-v2-WorkRequestNotification.txt` |
| AuthorizationV2Tests, kiểm engine/catalog/registry liên quan | 130 | 0 | 0 | `artifacts/regression-v2-core.txt` |

**165 PASS ở ba bộ được chuyển; 130 PASS hồi quy V2 bổ sung.** Số ca gốc tương ứng 51/82/28; giữ nguyên mục tiêu kiểm nghiệp vụ, thêm 1 ca Scheduling và 3 ca Notification. Không tính kết quả 1.094 assertions của lượt nghiệm thu trước thành test mới trong lượt này. Các bộ đều chạy hết, exit code 0; không dùng `dotnet test` không thực thi console tests để thay thế.

Build toàn solution Release, gồm Worker: **0 lỗi, 0 cảnh báo**, artifact `artifacts/regression-v2/solution`, log `artifacts/regression-v2-solution-build.txt`. Ba project test nằm ngoài solution hiện tại nên được chạy riêng đầy đủ như bảng trên. `git diff --check` không có lỗi whitespace (Git có thể nhắc chuyển LF/CRLF theo cấu hình máy).

## Ánh xạ mục tiêu cũ sang V2

| Mục tiêu giữ nguyên | Cách kiểm hiện hành |
|---|---|
| Tính công/ca đêm/ca tách/nghỉ/giải trình; parser, phiên ISUP giả lập; file giả mạo/giới hạn upload; index/snapshot/migration SQL bảo toàn dữ liệu | Giữ nguyên các assertions nghiệp vụ của Attendance và Scheduling; chỉ generate SQL offline, không mở DB/khởi động native SDK hoặc Worker |
| Quyền động và CSRF cho chấm công | Registry `Attendance/Events:GET` có family Attendance; giữ kiểm AutoValidateAntiforgeryToken và Resolve/Reprocess qua POST |
| Phân biệt quyền cá nhân và quản lý | Dùng Category của `PermissionCatalogV2`: PersonalProfile/PersonalWorkTasks đối chiếu WorkManagement/Leave/AttendanceExplanation |
| Nhóm ma trận và module chưa biết có cách hiển thị dự phòng | `AuthorizationAdministrationDisplayV2.Group/Module`, theo contract V2 hiện hành. AttendanceExplanation ở “Đơn từ”; module chưa biết có nhóm mặc định và giữ tên module, không đòi key nhóm V1 đã gỡ |
| Học vấn/loại hợp đồng/tổng quan đi đúng chức năng quản lý | Registry EmployeeEducation dùng Employees; ContractType dùng ContractTypes và nhóm Nhân sự; kiểm mã Education.Edit/Dashboard.View V1 không tồn tại, mã quản lý V2 tồn tại đúng category. Không khôi phục `MergedParentCode` hay giả định ContractTypes phải dùng parent alias V1 |
| Endpoint cá nhân không lẫn tải file/quản lý | Registry PersonalAttendance, EmployeeContract.MineDownload/Download, Home.Management; thay helper IsPersonalAction V1 đã gỡ bằng endpoint/action thật |
| Scope chi nhánh, phòng ban, bản thân và quyền bị thu hồi | `tests/NhatTanHRM.Tests/Shared/AuthorizationV2ScopeFixture.cs` dùng **AuthorizationEngineV2 thật** với IAuthorizationStoreV2 in-memory; kiểm Source Role/UserAllow/UserDeny, rồi truyền ScopeSnapshotV2 của decision qua facade mà nghiệp vụ nhận. Deny trả null, không dựng DeniedBranchIds V1 |
| View + Approve hoặc Reject; chặn khác scope/tự duyệt/thiếu Subscribe; kết quả đã xử lý và gom thông báo | Giữ đủ assertions gốc của Notification cho nghỉ/tăng ca/giải trình; nguồn cấp riêng và từ chối riêng được engine V2 kiểm trước khi đưa scope vào hàm nghiệp vụ |

Fixture là mã chỉ dùng trong hai project test qua `Compile Include`, không thêm implementation Authorization V1 vào ứng dụng. Catalog/registry được gọi trực tiếp từ production assembly, không copy mapping sang test để tự khẳng định mình đúng. Fixture scope kiểm engine/transport và các hàm nghiệp vụ thuần; không thay thế các kiểm SQL/HTTP quyền/tài khoản/ownership đã có ở Phase9.

Ca mới: Scheduling chứng minh điền các tập quyền tương thích V1 mà không có quyết định V2 không cấp được quyền; Notification kiểm cả ba loại đơn với OwnDepartment cùng phòng ban nhưng khác chi nhánh phải từ chối. Không xóa assertion để đạt PASS.

## Chạy lại

Từ repository root, chạy từng console test; `--artifacts-path` cách ly đầu ra, không chạy website/seeder:

```powershell
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/regression-v2/Attendance -p:NuGetAudit=false --disable-build-servers -- --suite attendance
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/regression-v2/Scheduling -p:NuGetAudit=false --disable-build-servers -- --suite scheduling
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/regression-v2/WorkRequestNotification -p:NuGetAudit=false --disable-build-servers -- --suite notifications
dotnet build NhatTanHRM.slnx -c Release --artifacts-path artifacts/regression-v2/solution -p:NuGetAudit=false --disable-build-servers --verbosity quiet
dotnet artifacts/regression-v2/solution/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite authorization
```

NuGetAudit chỉ tắt trên lệnh trong môi trường kiểm thử; không đổi cấu hình audit dự án. Lượt build đầu có thông báo MSBuild server không sẵn sàng và fallback in-process; các lần tiếp theo tắt build server, không nhầm thông báo môi trường với test FAIL.

## Trạng thái bàn giao

Ba lỗi test trong báo cáo nghiệm thu workflow trước đã được xử lý. Kết quả workflow/Edge/Phase9 của lượt trước giữ nguyên như bằng chứng lịch sử, không chạy lại module hay coi là production deployment mới. Điều kiện production về activation/gate và PWA/push thiết bị thật vẫn còn; chuẩn hóa test không tự cấp quyền phát hành.

Nhiệm vụ 2 mới hoàn thành **thiết kế để review**: journal release ghi nối tiếp, package manifest ký, maintenance coordinator độc lập, xác minh backup/restore, migration allowlist, rollback append-only và rehearsal trên DB riêng. Cần người dùng phê duyệt trước khi viết code/schema/CLI cho cơ chế đó. Không cập nhật HRM_DB, sửa hash/journal, bỏ deployment gate hay sửa ISUP Worker.
