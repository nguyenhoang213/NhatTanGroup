# Tiến độ phát triển

## Hoàn thiện luồng tăng ca

- Thêm bảng hệ số toàn công ty với bảy mức, phần trăm thập phân, lịch sử phiên bản, ngày hiệu lực, người cập nhật, thời điểm và xác nhận dùng cho lương. Giá trị tham khảo chỉ được đưa vào biểu mẫu khi chưa có dữ liệu. Danh mục ngày lễ dùng chung xuất hiện trong lịch cá nhân, chi tiết đơn nghỉ và phân loại tăng ca.
- Tách thời gian theo ngày, mốc 06:00/22:00, nghỉ giữa giờ và phiên bản hệ số. Kiểm tra lịch ca và trùng đơn, đánh dấu thiếu căn cứ, ghi nhận giờ duyệt có thể điều chỉnh, giờ thực tế từ chấm công và chênh lệch. Chỉ ghi snapshot tăng ca dùng cho lương khi khoảng được xác nhận, không trùng ca và hệ số đã xác nhận. Giữ luồng thông báo và lịch sử.
- Thêm tổng quan, danh sách chờ duyệt, tổng hợp theo bộ lọc, xuất Excel và xem các đơn theo nhân viên. Giữ quyền SuperAdmin cho hệ số và ngày lễ; Admin chỉ xử lý, xem báo cáo và xuất dữ liệu trong phạm vi chi nhánh.
- Tệp mới chính gồm `Models/Overtime.cs`, `Services/OvertimeRules.cs`, `Services/CompanyHolidayCalendar.cs`, `Controllers/OvertimeSettingsController.cs`, `Controllers/CompanyHolidaysController.cs`, `Controllers/WorkRequestsController.OvertimeReport.cs`, các view hệ số/ngày lễ/báo cáo, partial phân tích, CSS và JavaScript. Tệp sửa gồm model và form đơn, DbContext/snapshot, controller và view đơn, lịch cá nhân, layout/menu, trang Quản lý, kiểm thử và tài liệu.
- Migration `20261130024328_CompleteOvertimeWorkflow` tạo `CompanyHolidays`, `OvertimeRateVersions` và thêm tám cột nullable vào `WorkRequests`. Không xóa bảng hoặc nội dung lịch sử. Migration chưa áp dụng. Đã xác minh model khớp snapshot và script nâng cấp chỉ bổ sung cấu trúc.
- Build đạt với 0 lỗi và 3 cảnh báo nullable có sẵn. 61 kiểm tra lịch/nghỉ/tăng ca, 21 kiểm tra chấm công và kiểm tra cú pháp JavaScript đều đạt. Kiểm thử tăng ca gồm giờ qua nửa đêm, chuyển ngày lễ, đổi hệ số theo ngày, hệ số chưa xác nhận, tỷ lệ thập phân, trùng giờ ca và giờ nghỉ.
- Hạn chế hiện tại gồm chưa chạy với SQL Server hoặc dữ liệu chấm công thật, chưa đo giao diện trên thiết bị thực và chưa có bảng công, nguồn lương giờ hoặc chốt lương. Những đơn cũ có số phút xác nhận nhưng thiếu snapshot theo khoảng được giữ và chưa đưa vào tổng giờ dùng để tính lương mới. Danh mục ngày lễ sẵn để các phân hệ còn lại dùng chung.

## Giai đoạn 3 · Nghỉ phép và tăng ca đơn giản hóa

- Đã thêm danh mục loại nghỉ, số dư theo nhân viên/năm/đơn vị, đơn nghỉ một phần hoặc nhiều ngày và luồng gửi–duyệt–từ chối–hủy có lịch sử. Duyệt trừ phép và hủy hoàn phép trong giao dịch. Đơn nghỉ chỉ đối chiếu lịch, không sửa WorkSchedule.
- Đã thêm đăng ký tăng ca qua đêm/liên chi nhánh, đối chiếu hai lượt chấm công, xác nhận số phút đủ điều kiện tính lương và phân loại ngày/ban đêm. Chặn duyệt và xác nhận tính lương khi chi nhánh chưa có giới hạn được xác nhận. Không áp dụng hệ số hoặc tính tiền ở module này.
- Tái sử dụng Identity, Notification, WorkSchedule và AttendanceEvent. SuperAdmin tạo loại nghỉ/cấp số dư và có thể duyệt toàn hệ thống; Admin duyệt trong chi nhánh của đơn và không tự duyệt. Thao tác thay đổi qua POST, có anti-forgery, kiểm tra phạm vi phía máy chủ và lịch sử. Minh chứng nằm trong dữ liệu riêng tư, tải qua action có quyền.
- Tạo `Models/WorkRequest.cs`, `Models/ViewModels/WorkRequestViews.cs`, `Services/WorkRequestRules.cs`, hai controller mới, hai thư mục Razor và `wwwroot/js/work-request.js`. Sửa DbContext, thông báo, menu và đường dẫn mobile, kiểm thử, tài liệu. Bổ sung bốn bảng `LeaveTypes`, `LeaveBalances`, `WorkRequests`, `WorkRequestHistory` với migration `20261130020854_AddLeaveAndOvertimeRequests` và snapshot. Kiểm tra mã xác nhận module/migration chính sách đã hoàn tác; migration mới chỉ bổ sung bảng, không sửa/xóa dữ liệu cũ.
- Build và 49 kiểm tra nghiệp vụ/SQL ngoại tuyến đạt, gồm các ca nghỉ nhiều ngày, nghỉ một phần qua ca đêm, hủy hoàn phép, giới hạn chuyển trạng thái, tăng ca qua đêm, phạm vi duyệt và kiểm tra script migration. Chưa áp dụng migration, kiểm thử UI trực tiếp trên trình duyệt hay thực thi với SQL Server thật.
- Chờ SQL Server staging và dữ liệu chấm công thật để xác minh luồng. Bảng công và lương chưa có; bước tiếp theo của bảng công dùng truy vấn đơn đã duyệt và cần khóa các thay đổi liên quan kỳ đã chốt. Mỗi đơn tăng ca hiện ghi một loại ngày; chưa có luồng chia một khoảng thành nhiều loại ngày.

## Giai đoạn 1 · Đã có bản triển khai, chờ kiểm chứng tích hợp

### Các phần đã triển khai

- Rà soát danh mục thực thể, migration, lịch, Identity, thông báo, dashboard và điểm điều hướng. Bản kế hoạch ghi phần tái sử dụng và các quyết định cần duyệt.
- Trang quản lý thiết bị có thêm, sửa, ngừng sử dụng, đếm sự kiện và cảnh báo quá ngưỡng dựa trên thời điểm thực sự nhận dữ liệu. Lịch sử thiết bị lọc được lượt nhận, heartbeat và lỗi ghi nhận sau xác thực.
- Ánh xạ mã theo thiết bị và hiệu lực, kiểm tra chồng khoảng trong giao dịch. Hỗ trợ gán thủ công có lý do và xử lý lại tối đa 200 sự kiện chưa ánh xạ mỗi lần. Khóa duy nhất bảo vệ lịch sử khi hai yêu cầu cùng xử lý một sự kiện.
- Endpoint HTTPS cho gateway, kiểm tra khóa riêng theo thiết bị trước khi đọc form. Có giới hạn dung lượng, tốc độ, phân loại theo hợp đồng metadata, chống trùng và lưu thời điểm UTC.
- Dữ liệu chấm công có tìm kiếm, bộ lọc, phân trang và xuất Excel theo bộ lọc. Các trang, POST và xuất Excel giới hạn SuperAdmin trong thời gian chờ xác nhận quyền theo chi nhánh.

### Tệp và cơ sở dữ liệu

| Thao tác | Tệp |
| --- | --- |
| Tạo | `Models/Attendance.cs`, `Models/ViewModels/AttendanceViews.cs`, `Services/AttendanceIntake.cs`, `Controllers/AttendanceController.cs`, `Controllers/AttendancePushController.cs`, bảy Razor View/partial trong `Views/Attendance/`, bộ kiểm thử `tests/NhatTanHRM.Tests/Attendance/` và mười tệp tài liệu trong `docs/`. |
| Sửa | `Program.cs`, `Data/ApplicationDbContext.cs`, `Views/Shared/_Layout.cshtml` và EF model snapshot. |
| Bảng mới | `AttendanceDevices`, `AttendanceDeviceMappings`, `AttendanceEvents`, `AttendanceEventResolutions`. |
| Migration mới | `20261129175159_AddAttendanceIntake` và `20261129175501_AddAttendanceReceiptDiagnostics`, cùng tệp Designer. |

### Kết quả xác minh

- `dotnet build` thành công trong thư mục đầu ra tách riêng, 0 lỗi. Có 3 cảnh báo nullable ở controller nhân viên hiện có.
- 21 kiểm tra chấm công đạt. Dùng dữ liệu mô phỏng cho UTC+07, heartbeat, gửi lại, giới hạn JSON, xác thực, khai báo quyền và kiểm tra khóa SQL. EF runtime khớp snapshot và script nâng cấp idempotent chỉ tạo bảng mới hoặc thêm cột vào bảng chấm công. 
- 33 kiểm tra hồi quy lịch làm việc đạt, gồm ca hành chính, 12 giờ, qua đêm, ca gãy, điều động và xung đột.
- Kết nối SQL Server LocalDB bị chặn ở lớp TLS trong môi trường làm việc. Chưa xác minh migration, va chạm đồng thời hoặc quyền qua HTTP trên SQL Server thật. Chưa thử trình duyệt/mobile, firmware hay VPS Ubuntu. Chưa áp dụng migration tới bất kỳ database nào.

### Điểm kiểm tra trước khi bật thật

- Chưa tìm thấy dữ liệu HTTP Push thử nghiệm của DS-K1T342DX trong repo. Cần bản ghi multipart đã ẩn danh, phiên bản firmware, hình thức xác thực khả dụng và kết quả replay. Endpoint hiện nhận qua gateway và có thể lưu dấu vết ở trạng thái chưa phân loại. Thành phần bridge từ thiết bị và cách trích metadata từ payload thật vẫn cần xây và thử.
- Xác nhận các trường được phép lưu, nhu cầu lưu payload đã làm sạch và thời hạn lưu sự kiện/log. Hiện lưu dấu vết SHA-256 và dữ liệu vận hành được chọn lọc. Cảnh báo quá ngưỡng mới hiển thị trên trang thiết bị, chưa có tác vụ gửi thông báo.
- Xác nhận phạm vi quyền quản lý chi nhánh và cấp môi trường SQL staging để thử migration, phân quyền, xử lý trùng đồng thời và kiểm tra thiết bị thật.
- Các giai đoạn 2–7 chưa triển khai. Tài liệu của các phân hệ này mô tả thiết kế dự kiến.

Đã kiểm kê controller trong PERMISSION_GUIDE.md và bảo vệ luồng khởi tạo SuperAdmin. Hệ thống quyền chi tiết và phạm vi chưa chuyển đổi.

## Giai đoạn phân quyền động — nền tảng dữ liệu

- Đã kiểm kê các Controller/Action trong `PERMISSION_GUIDE.md`; migration seed mã quyền theo nhóm chức năng đang tồn tại.
- Đã thêm migration chỉ tạo `Permissions`, `RolePermissions`, `UserPermissions`; không đổi bảng Identity hoặc dữ liệu nghiệp vụ. Seed dùng `WHERE NOT EXISTS` theo mã quyền.
- Phạm vi được lưu gồm toàn hệ thống, chi nhánh, phòng ban và bản thân. Quyền riêng có cờ cho phép/từ chối; từ chối chỉ ưu tiên trong phạm vi tương ứng.
- Đã thêm `PermissionService` (mặc định từ chối; kiểm tra tài khoản hoạt động/khóa, quyền SuperAdmin và quyền theo phạm vi) và đăng ký DI. Cơ chế cũ chưa được thay hàng loạt; chưa có UI theo đúng phạm vi giai đoạn.
- Đã sửa test lịch dùng API `OvertimeScheduleCalendar.Approved` và các trường `ApprovedStart/End/Minutes`; thêm test bảo vệ xóa SuperAdmin.
- Test lịch chạy thành công. `dotnet build` cần chạy lại sau các thay đổi hiện tại.
- Chưa xác minh được số SuperAdmin thực tế: truy vấn chỉ đọc tới `localhost/HRM_DB` không kết nối được do client TLS/SQL Server không khả dụng. Không có dữ liệu nào bị sửa.
- Chưa chạy migration lên database nào. Trước khi triển khai cần khớp model/snapshot EF và chạy migration trên bản sao SQL Server; migration hiện tạo bảng bằng SQL trực tiếp, chưa ánh xạ bảng quyền thành entity EF.
- Còn cần quyết định cách xử lý khi truy vấn thực tế cho thấy không có hoặc nhiều SuperAdmin, và xác định phạm vi quyền nhạy cảm trước giai đoạn chuyển Controller.

## Phân quyền động — tiến độ 30/11/2026

### Đã làm

- Thêm 5 entity phân quyền, mapping EF/Identity, DbSets, FK/index/check constraint và đồng bộ snapshot.
- Thêm migration `20261130150000_AddDynamicPermissions` và migration bổ sung `20261130180000_CompleteDynamicPermissions`; seed 105 permission codes/29 modules và mapping quyền Admin/Employee cũ theo kiểu không ghi đè. Migration chặn khi có nhiều SuperAdmin. Trigger membership dùng `sp_getapplock` để tuần tự hóa thao tác gán role SuperAdmin; thêm `Dashboard.View` Self cho Employee.
- Thêm PermissionService, policy/handler/filter theo Controller/Action/method, fail-closed và đọc quyền từ DB theo request.
- Thêm UI quản lý role, ma trận permission, gán nhiều role, quyền allow/deny riêng, phạm vi, quyền hiệu lực và audit có IP.
- Bảo vệ thao tác SuperAdmin trên các trang tài khoản/role; thêm đổi mật khẩu và công cụ phục hồi ngoài giao diện.
- Đổi sidebar, bottom navigation và dashboard sang quyền động; dashboard áp phạm vi branch/department ở truy vấn tổng hợp.
- Cập nhật test kiểm tra scope và cập nhật attendance test theo API permission filter hiện tại.

### Kiểm tra đã chạy

- `dotnet build NhatTanHRM.slnx --no-restore -p:NuGetAudit=false -p:UseAppHost=false -p:OutDir=build-output\`: đạt, 0 lỗi; lần build gần nhất có 3 cảnh báo nullable tại các controller nhân viên/yêu cầu hồ sơ cũ; build cuối đã loại cảnh báo từ mapping phân quyền.
- `NhatTanHRM.SchedulingTests`: đạt; có kiểm tra SuperAdmin helper, deny phạm vi, model snapshot và nghiệp vụ lịch hiện tại.
- `NhatTanHRM.AttendanceTests`: đạt 21 kiểm tra; có kiểm tra marker permission và CSRF.
- Không chạy migration, seeder hay ghi vào database.

### Chưa xác minh/chưa hoàn tất

- Truy vấn SQL Server read-only kiểm tra số SuperAdmin thất bại vì SQL Server/TLS không truy cập được; không biết số lượng thực tế.
- Chưa chạy migration trên SQL Server staging hoặc database thử nghiệm; chưa sinh được script bằng `dotnet ef` vì `dotnet-ef` không có trên PATH.
- Restore tool `SuperAdminRecovery` thất bại vì NuGet.org không truy cập được và cache offline thiếu dependencies; tool chưa được build/kiểm tra thực thi.
- Chưa hoàn thành query-scope cho mọi list/export/API/đối tượng. Các list không thể chứng minh scope hiện bị từ chối, nên quyền chi nhánh/phòng ban chưa sử dụng đầy đủ.
- Còn logic Role Admin/Employee trong controller/service/view theo danh sách ở `PERMISSION_GUIDE.md`; do vậy chưa thể tuyên bố toàn bộ nghiệp vụ đã chuyển hết.
- Chưa có tích hợp database test cho concurrent privilege changes, trigger, IDOR và quyền hiệu lực khi session đang mở.

### File mới/chỉnh sửa

Chi tiết theo `git status --short` tại workspace. Nhóm file chính: `Models/Permission.cs`, `Data/PermissionModel.cs`, `Data/ApplicationDbContext.cs`, `Services/PermissionService.cs`, `Services/PermissionAuthorization.cs`, `Controllers/RoleManagementController.cs`, `Controllers/UserPermissionsController.cs`, Razor view/layout, hai migration, tests, tài liệu và `tools/SuperAdminRecovery/`.
# Cập nhật ma trận phân quyền và phạm vi chung

Đã bổ sung metadata danh mục quyền, bốn bảng phạm vi chung qua hai migration mới; chưa áp dụng lên database đang dùng. Đã chuyển `PermissionService` sang kiểm tra grant/deny và phạm vi độc lập, cập nhật trang phân quyền vai trò và tài khoản thành ma trận, thêm phạm vi chung và thao tác quyền riêng ba trạng thái. Migration chỉ chuyển phạm vi vai trò đồng nhất; không tự chuyển phạm vi quyền riêng tài khoản để tránh mở rộng các quyền kế thừa. Các phạm vi cũ khác cần đối chiếu và cấu hình lại sau migration. Build ứng dụng thành công; bài kiểm thử lịch làm việc và chấm công chạy thành công. Chưa xác minh SQL Server staging, các danh sách/API chỉ có phạm vi chi nhánh hoặc phòng ban còn cần rà soát bộ lọc truy vấn theo phạm vi trước khi sử dụng rộng rãi.

