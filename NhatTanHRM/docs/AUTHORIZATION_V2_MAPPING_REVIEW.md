# Rà soát 22 issue ánh xạ Authorization V2

Ngày 2026-12-03. Nguồn: 22 issue của plan giai đoạn 3, hash `34F45DE3ABE6C9467409BF82E3B37CC3B065272D7FEE18B9D039582469567C21`. A/B/C là bí danh ba role xuất hiện trong report, không phải tên vai trò mới. Kết luận dưới đây xác minh mapping theo source; chưa chứng minh parity nghiệp vụ của 221 endpoint và chưa cho phép ghi production.

| # | Role | Mã trong issue ban đầu | Endpoint và kết luận |
| --- | --- | --- | --- |
| 1 | global | Administration.View | Admin.Index dùng Authorize SuperAdmin; retire mã cấp được, giữ lịch sử. |
| 2 | global | WorkReports.Export | WorkReports chỉ có Index, không có endpoint Export; retire, không tạo chức năng. |
| 3 | A | Employees.Edit | Sửa: DeleteDocument phải đi từ Employees.Delete, không phải Edit. |
| 4 | B | AttendanceDevices.Edit | Device POST Id=0/Create, Id>0/Edit; DeleteDevice/Delete. GET Device vẫn View. |
| 5 | B | AttendanceMappings.Edit | Mapping GET/POST Id trống/0 Create, Id>0 Edit; giữ Company boundary. Không có Delete. |
| 6 | B | Employees.Edit | Như #3; Edit chỉ còn Edit. |
| 7 | B | Holidays.Edit | CompanyHolidays.Edit GET/POST Id trống/0 Create, Id>0 Edit. Không thêm Delete. |
| 8 | B | LeaveTypes.Edit | Sửa: LeaveManagement.Type GET/POST thực tế dùng LeaveTypes.View; Create/Edit lấy từ View, Edit là alias không được dùng tại đây. |
| 9 | B | Profile.View | MyProfile.Index/MyRequests/RequestDetails tách PersonalProfile.View và PersonalProfileChanges.View, giữ kiểm tra chủ sở hữu yêu cầu. |
| 10 | B | SchedulePatterns.Edit | WorkSchedulePattern.Edit GET/POST id trống Create, có id Edit; Delete giữ mã riêng. |
| 11 | B | Shifts.Edit | WorkShift.Edit tách Create/Edit; SaveFromSchedule là Create. Delete và Status giữ mã riêng. |
| 12 | B | WorkTasks.Groups | MyWork nhóm cá nhân: View/Create/Edit/Delete, MoveToGroup dùng nhóm của chính nhân viên. Không cấp nhóm người khác. |
| 13 | B | WorkTasks.Manage | WorkManagement.Index/Details dùng View; DeleteTask dùng Delete. Details scope creator hoặc assignee, Delete scope creator và không có con hoạt động. |
| 14 | C | AttendanceDevices.Edit | Như #4; kiểm tra chi nhánh trước/sau và máy chưa đăng ký cần All. |
| 15 | C | AttendanceMappings.Edit | Như #5; không áp quyền nhân viên lên HTTP Push/ISUP. |
| 16 | C | Holidays.Edit | Như #7; giữ Company boundary hiện tại. |
| 17 | C | LeaveTypes.Edit | Như #8; không dùng alias Edit để mở endpoint khác. |
| 18 | C | Profile.View | Như #9; DefaultPermissions được cấu hình, không bypass engine. |
| 19 | C | SchedulePatterns.Edit | Như #10; không tự cấp Delete từ Edit. |
| 20 | C | Shifts.Edit | Như #11; giữ Company boundary hiện tại. |
| 21 | C | WorkTasks.Groups | Như #12; CRUD vẫn kiểm tra EmployeeId sở hữu. |
| 22 | C | WorkTasks.Manage | Như #13; không thay đổi quan hệ người giao/người nhận việc. |

Nguồn đối chiếu: `Services/PermissionAuthorization.cs` (ResolveCode, ResolveResource), các controller Employee, Attendance, CompanyHolidays, LeaveManagement, MyProfile, WorkSchedulePattern, WorkShift, MyWork, WorkManagement, Admin và WorkReports. Đường dẫn tính từ thư mục ứng dụng `src/NhatTanHRM.Web/`.

Sau sửa mapping, Dry Run mới vẫn có 22 issue kỹ thuật: hai Employees.Edit được thay bằng Employees.Delete; hai LeaveTypes.Edit được thay bằng LeaveTypes.View. Không tái sử dụng ID/hash cũ để xác nhận plan mới. Các issue vẫn hiện trong report để lưu dấu review, chưa được tự động acknowledge cho production.

Ngoại lệ xác minh thêm:

- Attendance.DeviceStatuses và LeaveManagement.OvertimeTypes dùng mã Manage không được seed; hiện chỉ SuperAdmin đi qua được. Shadow giữ boundary này.
- ApprovalInbox.SearchReplacement/Reassign thực tế kiểm tra ApprovalWorkflows.Edit. Không mặc nhiên mở bằng mã Reassign.
- OvertimeSettings.Save luôn thêm phiên bản mới; Edit cũ ánh xạ sang Create.
- View/Download/Export tiếp tục chịu dependency của catalog; quyền file không thay thế quyền View và không thay thế kiểm tra chủ sở hữu.
- Bộ 37 DefaultPermissions cá nhân đã được người dùng chấp thuận. Planner tạo cấu hình cho đúng tập cố định này, độc lập số nhân viên hiện tại; engine vẫn đọc các dòng cấu hình và User Deny có ưu tiên.

Các kết luận mapping không thay thế kiểm thử resource resolver cho cả hai nhánh workflow, người được giao việc, người duyệt hiện hành và truy cập file/export. Đây còn là điều kiện chặn backfill production.

## Bổ sung khi tiếp quản giai đoạn 4

Registry version `endpoint-4.2`; mọi family đã có dispatch resolver, nhưng production vẫn chặn HTTP nghiệp vụ và diễn tập backup/permit/restore. Chi tiết test/hash ở `AUTHORIZATION_V2_PROGRESS.md`, mục “Tiếp quản giai đoạn 4 — resolver và HTTP”. Không tự acknowledge 22 issue và không tái sử dụng registry/source hash cũ chỉ vì plan mapping hash không đổi.

Đối chiếu source bổ sung:

- Employee form lồng ở `model.Employee`; không đọc BranchID trực tiếp từ ViewModel ngoài.
- Contract Edit ghi đè EmployeeID client bằng owner đã lưu; resolver dùng owner đó. Create vẫn kiểm target từ form.
- `PersonalNotifications.Open` không có trong catalog. Open cần `PersonalNotifications.View` + `Edit`, rồi resolve quyền đích; redirect cũ không tự chứng minh quyền đích.
- `WorkRequestsController.Accessible` hiện dùng own UNION tập được cấp View và Approve/Reject theo phạm vi. `RequestApprovalAccess.InScope` còn trong repo nhưng không có call site trong controller hiện tại. Không thêm điều kiện reviewer phòng ban/role vào resolver từ mô tả khảo sát cũ, vì sẽ thay predicate đang thực thi. Không sửa helper/controller/workflow cũ; thay đổi quan hệ này phải có yêu cầu nghiệp vụ riêng.
- Branch workflow/inbox reassign vẫn qua quyền Edit và branch cụ thể. Kiểm thử resolver metadata không chứng minh validation người thay thế hoặc hiệu ứng commit/audit của service.

## Nghiệm thu 22 issue — 04/12/2026

Đủ 22 IssueId của plan `3B3121D594AE8296E3C66CA5EA81109D32A200D8F9339A8A91CE8EA3AC8A8F74` đã được review bằng kiểm thử ở `MappingReviewEvidence.cs` và `MappingHttpScenarios.cs` trong Phase4Tests; 206 kiểm tra toàn bộ giai đoạn 4 đạt. Mỗi dòng được đối chiếu expected mapping độc lập, role grant nguồn và grant đích theo chính Subject của issue. Report chi tiết và timestamp ở `artifacts/authorization-v2-phase4/mapping-issue-evidence.json`; issue tiếp tục tồn tại trong plan để giữ lịch sử, trạng thái review được lưu qua file acknowledgement/audit của batch.

| Nhóm issue (số dòng hiện hành) | Bằng chứng xử lý |
| --- | --- |
| Retired (2) | HTTP Admin.Index manager 403 / SA 200; WorkReports tab project 200, Export 404; không có target grantable. |
| Employees.Delete (2) | HTTP DeleteDocument forged employee không xóa; đúng parent xóa metadata; target DeleteDocument chỉ đi từ Delete. |
| AttendanceDevices.Edit (2) | HTTP Create/Edit/Delete thật; version và branch đề xuất được giữ. |
| AttendanceMappings.Edit (2) | HTTP Create/Edit thật, tài khoản scope branch bị từ chối Company boundary; không thêm Delete. |
| Holidays.Edit (2) | HTTP tạo/sửa ngày lễ với rowversion. |
| LeaveTypes.View (2) | HTTP tạo/sửa loại nghỉ có version; mapping lấy từ View, không alias Edit. |
| Profile.View (2) | HTTP MyProfile.Index/MyRequests/RequestDetails owner, sai owner 404; tách hai capability. |
| SchedulePatterns.Edit (2) | HTTP tạo/sửa mẫu lịch hợp lệ, giữ Delete riêng. |
| Shifts.Edit (2) | HTTP tạo/sửa ca với cấu hình thật, không tự cấp Delete/Status. |
| WorkTasks.Groups (2) | HTTP tạo/di chuyển/xóa nhóm owner, sửa nhóm người khác 404; grant View/Create/Edit/Delete tách riêng. |
| WorkTasks.Manage (2) | HTTP xem task và archive qua WorkManagement.Delete; test Self/creator/assignee riêng trong SQL resolver suite. |

Raw old-code delta 33 Lost/41 Added vẫn được giải thích bởi retire/alias/bypass đã rà soát; target capability không Added/Lost và không scope delta. Không sửa mapping để che delta. Chỉ file xác nhận có đúng plan/registry/source hash mới và toàn bộ 22 ID đã có `ReviewedPass` mới được dùng cho backfill có điều kiện.

Đã sử dụng acknowledgement đúng 22 ID sau nghiệm thu cho batch HRM_DB `b866baf1-6f97-4930-b8e4-7c1854aa9fdd`, backup #1007. SELECT-only verification khớp đủ 740 quyết định và cấu hình 37 defaults / 280 role grants / 66 overrides / 5 scopes; journal giữ chính xác tập acknowledgement, audit gắn backup. Các mục “chưa acknowledge/chưa cho phép ghi production” phía trước mô tả trạng thái lịch sử, không phải trạng thái kết thúc giai đoạn 4. V2 vẫn chưa được kích hoạt để thay hệ cũ.
