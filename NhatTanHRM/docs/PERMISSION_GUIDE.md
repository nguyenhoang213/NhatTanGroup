# Kiểm kê trước chuyển đổi quyền

Các action khai báo trong controller (bao gồm các overload GET/POST).

- WorkShiftController.cs — Index, Edit, Edit, SaveFromSchedule, ChangeStatus, Delete
- WorkSchedulePatternController.cs — Index, Edit, Edit, Delete
- WorkScheduleController.cs — Index, Grid, CopyPeople, Plan, SaveBatch, History
- WorkRequestsController.OvertimeReport.cs — OvertimeReport, ExportOvertime
- WorkRequestsController.cs — Index, Create, Create, OvertimePreview, Details, Evidence, Decide, ConfirmOvertime
- PositionController.cs — Index, Create, Create, Edit, Edit, Delete, DeleteConfirmed
- OvertimeSettingsController.cs — Index, Save
- NotificationsController.cs — Index, Header, UnreadCount, ReadAll, Update, Open
- MyScheduleController.cs — Index
- MyProfileController.cs — Index, RequestChange, RequestChange, MyRequests, RequestDetails
- LeaveManagementController.cs — Index, OvertimeTypes, OvertimeTypes, Type, Type, DeleteType, DeleteType, Balances, SetBalance
- HomeController.cs — Index, Management, Privacy, Error
- HeaderNotificationsController.cs — PublicKey, Subscription
- EmployeeEducationController.cs — Index, Create, Create, Edit, Edit, Delete
- EmployeeController.cs — Index, Create, Create, Edit, Edit, Delete, DeleteConfirmed, GetWards, DeleteDocument, ExportToExcel
- EmployeeContractController.Read.cs — ExportToExcel, Mine, MineDetails, MineDownload
- EmployeeContractController.cs — Index, Details, Download, Create, Create, Edit, Edit, Delete, DeleteConfirmed, Cancel, CancelConfirmed, Renew, RenewConfirmed, Terminate, TerminateConfirmed
- EmployeeChangeRequestsController.cs — Index, Details, Reject, Approve
- DepartmentController.cs — Index, Create, Create, Edit, Edit, Delete, DeleteConfirmed
- ContractTypeController.cs — Index, Create, Create, Edit, Edit, Delete, DeleteConfirmed
- CompanyHolidaysController.cs — Index, Edit, Edit
- CandidateApplicantsController.cs — Index, Details, Create, Create, Edit, Edit, Delete, DeleteConfirmed, Resume, Avatar
- BranchController.cs — Index, Create, Create, Edit, Edit, Delete, DeleteConfirmed
- AttendancePushController.cs — Receive
- AttendanceController.cs — Index, Device, Device, Mappings, Mapping, Mapping, Events, Export, Resolve, Resolve, Reprocess
- AdminController.cs — Index
- AccountManagementController.cs — Index, Create, Create, Edit, Edit, Delete
- AccountController.cs — Login, Login, AccessDenied, Logout

## Các tệp còn phụ thuộc vai trò
src/NhatTanHRM.Web/Data\IdentitySeeder.cs
src/NhatTanHRM.Web/Services\BrowserPushWorker.cs
src/NhatTanHRM.Web/Views\EmployeeChangeRequests\Details.cshtml
src/NhatTanHRM.Web/Views\Department\_RequestReviewers.cshtml
src/NhatTanHRM.Web/Services\AccountModuleAccess.cs
src/NhatTanHRM.Web/Views\Home\Management.cshtml
src/NhatTanHRM.Web/Controllers\WorkShiftController.cs
src/NhatTanHRM.Web/Controllers\WorkSchedulePatternController.cs
src/NhatTanHRM.Web/Services\NotificationInbox.cs
src/NhatTanHRM.Web/Controllers\WorkScheduleController.cs
src/NhatTanHRM.Web/Services\DashboardService.cs
src/NhatTanHRM.Web/Controllers\WorkRequestsController.cs
src/NhatTanHRM.Web/Views\Position\_RequestApproval.cshtml
src/NhatTanHRM.Web/Controllers\EmployeeContractController.cs
src/NhatTanHRM.Web/Controllers\PositionController.cs
src/NhatTanHRM.Web/Controllers\EmployeeChangeRequestsController.cs
src/NhatTanHRM.Web/Controllers\DepartmentController.cs
src/NhatTanHRM.Web/Controllers\AttendanceController.cs
src/NhatTanHRM.Web/Controllers\OvertimeSettingsController.cs
src/NhatTanHRM.Web/Controllers\ContractTypeController.cs
src/NhatTanHRM.Web/Controllers\AdminController.cs
src/NhatTanHRM.Web/Controllers\CompanyHolidaysController.cs
src/NhatTanHRM.Web/Controllers\AccountManagementController.cs
src/NhatTanHRM.Web/Controllers\MyScheduleController.cs
src/NhatTanHRM.Web/Views\Shared\_Layout.cshtml
src/NhatTanHRM.Web/Controllers\CandidateApplicantsController.cs
src/NhatTanHRM.Web/Views\WorkRequests\Index.cshtml
src/NhatTanHRM.Web/Controllers\BranchController.cs
src/NhatTanHRM.Web/Controllers\EmployeeEducationController.cs
src/NhatTanHRM.Web/Controllers\HomeController.cs
src/NhatTanHRM.Web/Controllers\MyProfileController.cs
src/NhatTanHRM.Web/Controllers\EmployeeController.cs
src/NhatTanHRM.Web/Controllers\LeaveManagementController.cs
src/NhatTanHRM.Web/Controllers\EmployeeContractController.Read.cs
src/NhatTanHRM.Web/Views\Shared\_MobileBottomNavigation.cshtml
src/NhatTanHRM.Web/Views\AccountManagement\Create.cshtml

## Nền tảng quyền động

Migration `20261130150000_AddDynamicPermissions` bổ sung các bảng `Permissions`, `RolePermissions`, `UserPermissions` và seed mã quyền theo danh mục endpoint đã kiểm kê ở trên. Phạm vi gồm toàn hệ thống, chi nhánh, phòng ban và bản thân. `PermissionService.AllowsAsync(code, resource)` mặc định từ chối; ID tài nguyên phải lấy từ bản ghi đã được máy chủ kiểm tra. Các kiểm tra Role hiện tại vẫn hoạt động, chưa chuyển đổi hàng loạt.

**Trạng thái xác minh:** test lịch và test bảo vệ xóa SuperAdmin đạt. Chưa truy vấn được số SuperAdmin trong `HRM_DB` vì kết nối SQL Server cục bộ thất bại ở TLS/kết nối. Không áp dụng migration. Các bảng quyền hiện dùng SQL trực tiếp trong migration và `PermissionService`; cần hoàn tất ánh xạ entity/snapshot EF trước khi dùng `dotnet ef migrations add` tiếp theo.
## Hoàn thiện nền tảng phân quyền động (30/11/2026)

### Kiến trúc đã có trong mã nguồn

- Entity/DbSet/Fluent API: `Permission`, `RolePermission`, `UserPermission`, `RoleMetadata`, `PermissionAuditLog`; Identity roles/users vẫn là nguồn danh tính.
- Phạm vi quyền: toàn công ty, chi nhánh, phòng ban, bản thân. Bản ghi chi nhánh/phòng ban được lưu riêng cho từng ID; từ chối riêng ưu tiên khi tài nguyên trùng phạm vi bị từ chối.
- `PermissionService` đọc quyền trực tiếp từ DB ở mỗi request, không cache quyền trong cookie; SuperAdmin được nhận diện qua Identity Role và vượt qua mọi quyền/phạm vi riêng.
- `PermissionPolicyProvider`/Handler hỗ trợ policy `Permission:<code>`. `PermissionModuleFilter` ánh xạ Controller/Action/HTTP method, nạp phạm vi đối tượng từ DB và từ chối khi không xác định được quyền/tài nguyên.
- Các controller nghiệp vụ được gắn `[PermissionModule]`: 21 controller. `AdminController`, `RoleManagementController`, `UserPermissionsController` giữ cổng SuperAdmin riêng.
- Sidebar và Bottom Navigation dùng quyền đã lưu trong DB. Dashboard truy vấn và tổng hợp theo phạm vi chi nhánh/phòng ban, đồng thời có dữ liệu cá nhân khi tài khoản liên kết hồ sơ và có quyền cá nhân.
- Giao diện vai trò gồm danh sách/tìm kiếm, tạo/sửa, sao chép, xóa có kiểm tra tài khoản đang gán, ma trận quyền, lịch sử. Phân quyền tài khoản có nhiều vai trò, allow/deny riêng, phạm vi nhiều chi nhánh/phòng ban và trang xem quyền hiệu lực.
- Thay đổi quan trọng được ghi vào `PermissionAuditLogs`, gồm actor, subject/role, JSON trước/sau, thời gian và IP. Không ghi mật khẩu hay token.
- Đổi mật khẩu SuperAdmin có kiểm tra mật khẩu hiện tại. Có công cụ phục hồi ngoài giao diện trong `tools/SuperAdminRecovery`; công cụ chỉ cho chạy khi có đúng một tài khoản SuperAdmin, secret xác thực và xác nhận lại UserId.

### Danh mục và chuyển đổi

Migration `20261130150000_AddDynamicPermissions` tạo bảng và seed idempotent 105 mã quyền thuộc 29 module. Migration bổ sung `20261130180000_CompleteDynamicPermissions` hoàn thiện metadata/audit/index, ràng buộc một SuperAdmin và cấp `Dashboard.View` phạm vi bản thân cho role Employee cũ. Hai migration đều từ chối chạy nếu phát hiện nhiều SuperAdmin; không tự chọn, xóa hoặc sửa tài khoản. `Down` cố ý không hỗ trợ xóa cấu hình phân quyền; rollback phải dùng bản sao lưu đã xác minh.

Các quyền cũ Admin/Employee được ánh xạ vào `RolePermissions` bằng `WHERE NOT EXISTS`; quyền Admin cũ có phạm vi công ty, quyền cá nhân Employee có phạm vi Self. Seed không ghi đè bản ghi quyền đã có. Mã quyền chuẩn hiện nằm trong danh sách seed migration. Mọi quyền không có trong danh mục/không có grant đều bị từ chối.

### Controller/action còn dùng kiểm tra Role

Role cứng còn lại là cổng bảo vệ đặc biệt cho `AdminController`, quản lý vai trò và phân quyền tài khoản (`SuperAdmin`); đây là các thao tác chỉ SuperAdmin được phép theo thiết kế. Một số nghiệp vụ cũ bên trong `AccountManagementController`, `DepartmentController`, `EmployeeController`, `PositionController`, `WorkRequestsController`, `NotificationInbox`, `DashboardService` và một số Razor view vẫn còn điều kiện `IsInRole`/logic reviewer cũ. Những điểm này cần tiếp tục chuyển sang quyền/phạm vi theo nghiệp vụ trước khi công bố hoàn tất chuyển đổi toàn hệ thống.

### Giới hạn bảo mật/chức năng cần biết

- Danh sách toàn công ty hoạt động với quyền Company. Nhiều list/export/API chưa có query filter cho quyền Branch/Department nên `PermissionModuleFilter` từ chối chúng khi không thể xác định tài nguyên; đây là fail-closed, nhưng tài khoản scoped chưa dùng được đầy đủ màn danh sách tương ứng.
- Chưa tích hợp toàn bộ phạm vi mới vào luồng duyệt đơn nghỉ/tăng ca hiện có, quyền reviewer phòng ban, notification inbox và tất cả endpoint tải tệp/xuất Excel. Cần hoàn tất query scoping và hồi quy các luồng đó trước khi coi là production-ready.
- Chưa chạy migration trên SQL Server staging, chưa xác minh số SuperAdmin của database đang dùng do kết nối SQL Server cục bộ thất bại TLS/kết nối. Không có thao tác database nào được thực hiện.
- Công cụ phục hồi SuperAdmin chưa build được tại máy này vì restore NuGet bị chặn bởi không truy cập được `api.nuget.org` và thiếu package trong nguồn offline; cần restore/build ở môi trường có feed NuGet trước khi dùng.

### Kiểm kê nhanh bằng lệnh

### Ma trận quyền và phạm vi chung (migration mới)

Hai migration `20261201000000_AddPermissionCatalogMetadata` và `20261201001000_AddSharedDataScopes` thêm `ModuleCode`, `ActionType`, `ActionCode`, `SortOrder` cho 102 mã quyền có trong seed, và bốn bảng `RoleDataScopes`, `UserDataScopes`, `RoleDataScopeBranches`, `UserDataScopeBranches`. Mã quyền kỹ thuật giữ nguyên. Quyền trong `RolePermissions`/`UserPermissions` vẫn được dùng làm grant/deny; các cột phạm vi cũ chỉ còn phục vụ lưu dấu vết. Dịch vụ kiểm tra quyền dùng phạm vi chung; thiếu phạm vi thì từ chối.

Migration chỉ tự chuyển vai trò có toàn bộ quyền cùng phạm vi Company hoặc Self. Không tự chuyển phạm vi từ quyền riêng của tài khoản: phạm vi riêng cũ có thể rộng hơn phạm vi vai trò và nếu áp dụng chung sẽ mở rộng những quyền khác. Cấu hình hỗn hợp và phạm vi chi nhánh/phòng ban cũ cũng không được tự mở rộng; người quản trị cần đối chiếu và cấu hình lại trên giao diện. Tài khoản có phạm vi riêng mới dùng phạm vi đó; nếu không, các vai trò được gán phải có phạm vi giống nhau, nếu không truy cập bị từ chối. SuperAdmin giữ quyền toàn hệ thống.

Trước khi áp dụng migration trên môi trường thật: sao lưu đầy đủ database, phục hồi thử bản sao, chạy migration trên bản sao và kiểm tra các truy vấn sau. Không chạy ứng dụng bản mới trước khi migration hoàn tất vì model đã tham chiếu bảng phạm vi mới.

```sql
SELECT r.Name, rp.RoleId, COUNT(DISTINCT rp.ScopeKind) AS ScopeKinds
FROM RolePermissions rp JOIN AspNetRoles r ON r.Id = rp.RoleId
GROUP BY r.Name, rp.RoleId
HAVING COUNT(DISTINCT rp.ScopeKind) > 1 OR MIN(rp.ScopeKind) NOT IN (1,4);

SELECT Code FROM Permissions WHERE ModuleCode = N'Unmapped';
SELECT r.Name FROM AspNetRoles r LEFT JOIN RoleDataScopes s ON s.RoleId = r.Id
WHERE r.NormalizedName <> N'SUPERADMIN' AND s.RoleId IS NULL;
```

Ma trận dùng metadata đã lưu trong database, không đoán loại thao tác từ tên quyền khi chạy. `Unmapped` được hiển thị trong quyền nâng cao và cần quản trị viên đối chiếu mã quyền thực tế.

```powershell
rg -n '\[Authorize\(Roles|IsInRole\("(Admin|Employee)"\)' NhatTanHRM --glob '!Migrations/**' --glob '!bin/**' --glob '!obj/**'
```

Kiểm kê Role còn lại phải phân biệt cổng SuperAdmin có chủ ý với điều kiện nghiệp vụ Admin/Employee còn sót; không xóa kiểm tra SuperAdmin chỉ để làm sạch tìm kiếm.
