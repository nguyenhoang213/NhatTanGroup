# Thiết kế danh mục phân quyền V2 cho NhatTanHRM V1

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Ngày: 03/12/2026. Trạng thái: thiết kế cập nhật DefaultPermissions, quyền cá nhân có cấu hình và ranh giới thiết bị; chưa triển khai.

## 1. Phạm vi và bằng chứng

Đích duy nhất: repo `C:\Users\hoang\source\repos\NhatTanHRM`, remote `nguyenhoang213/NhatTanHRM`, nhánh `main`. “V2” trong tên tài liệu là phiên bản thiết kế phân quyền cho V1, không phải dự án HNNhattanV2.

Báo cáo đầu vào: `../../HNNhattanV2/docs/AUTHORIZATION_REFACTOR.md` (báo cáo khảo sát V1, đang lưu tại repo bên cạnh). Tài liệu này đối chiếu lại working tree V1, gồm cả file đang sửa/chưa commit; không coi HEAD là toàn bộ hiện trạng. Các số lượng trong AGENTS.md đã cũ so với working tree. Không đọc cấu hình bí mật, không khởi động ứng dụng, không chạy seeder, không kết nối database, không tạo/chạy migration hoặc sửa nghiệp vụ. Chưa xác minh catalog, tài khoản, role, grant/deny hay migration thực tế trong database.

Nguồn chính trong `src/NhatTanHRM.Web/`: `Controllers/*.cs` (gồm partial `.Read.cs`, `.OvertimeReport.cs`), `Services/PermissionAuthorization.cs`, `PermissionService.cs`, `PersonalSpaceAccess.cs`, `PersonalPermissionCatalog.cs`, `PermissionMatrixGroups.cs`, `RequestApprovalAccess.cs`, `WorkTaskAccess.cs`, `ApprovalWorkflowService.cs`, `Models/ApprovalWorkflow.cs`, `Models/Permission.cs`, `Data/PermissionModel.cs`, `Data/IdentitySeeder.cs`, `Program.cs` và migrations. Phụ lục cuối tài liệu liệt kê từng action và từng mã cũ từ nguồn này.

## 2. Quyết định nền tảng

1. Có đúng **một tài khoản SuperAdmin** sau khởi tạo. Chỉ tài khoản này quản lý role, quyền mặc định, Allow/Deny riêng, phạm vi và gán role. Không có quyền có thể cấp cho người khác để trở thành người quản lý phân quyền.
2. Mỗi tài khoản có đúng **một role**; một role có nhiều tài khoản. Role là mẫu quyền mặc định, không phải điều kiện thay thế cho quyền nghiệp vụ. Không hợp các quyền từ nhiều role.
3. Chặn tài khoản vô hiệu hóa/lockout **trước** mọi đặc quyền. Sau đó: **SuperAdmin > User Deny/Allow > Role Grant HOẶC Default Grant > Deny**. Một override duy nhất cho mỗi user/mã: Deny từ chối, Allow cho phép, Inherit là không có dòng. Nếu dữ liệu chuyển đổi trùng Allow/Deny thì Deny thắng và phải xử lý xung đột trước cutover. Role inactive không góp grant; Default Grant/User Allow hợp lệ vẫn được xét. Permission không có trong catalog hoạt động hoặc endpoint chưa đăng ký không được dùng để mở chức năng.
4. Mỗi tài khoản có đúng **một cấu hình phạm vi chung**, áp dụng cho mọi quyền quản lý. Không có scope ở từng grant/deny; không hợp nhiều scope. Role có thể cung cấp giá trị gợi ý khi tạo tài khoản, nhưng runtime chỉ đọc scope đã lưu của tài khoản.
5. Quyền cá nhân và quản lý dùng **mã riêng**. Mọi thao tác nghiệp vụ cá nhân phải có quyền hữu hiệu qua cùng engine, cộng owner/quan hệ hợp lệ; không hardcode intrinsic hoặc return true theo danh sách mã. Assigned là ngoại lệ tài nguyên theo đúng id ở mục 6, không tạo scope thứ hai hay vượt User Deny của thao tác.
6. SuperAdmin có mọi quyền nghiệp vụ đã đăng ký và phạm vi All, nhưng vẫn chịu quy tắc trạng thái, cấm tự duyệt, bước duyệt, tính hợp lệ và tính nhất quán dữ liệu. Không tự biến SuperAdmin thành người duyệt được gán.
7. Mặc định từ chối action quản lý chưa có trong registry endpoint. Không suy quyền bằng `Contains("edit")`/tên action ở thiết kế mới. Cả GET form và POST lưu phải có ánh xạ rõ ràng.

### Bảo vệ SuperAdmin và việc gán role

Giữ bảo vệ hiện tại trong `SuperAdminProtection`, controller và trigger `TR_AspNetUserRoles_ProtectSingleSuperAdmin`. Trigger hiện bảo vệ tối đa một membership và cấm thay đổi membership đã có; chưa tự chứng minh điều kiện đúng một tài khoản hoạt động. Khi triển khai cần kiểm tra thêm tài khoản tồn tại, hoạt động, role duy nhất và không bị xóa/khóa/vô hiệu hóa qua API quản trị thường. Không clone, đổi tên, vô hiệu hóa hoặc xóa role SuperAdmin. Seeder phải idempotent, không tự tạo tài khoản SuperAdmin thứ hai. Phục hồi/chuyển giao tài khoản duy nhất thuộc quy trình vận hành riêng có audit, không thêm chức năng chuyển giao khi hiện chưa có.

`Accounts.Create/Edit` có thể giao cho quản lý tài khoản để sửa thông tin được phép trong phạm vi. Trường role, override và scope chỉ SuperAdmin được ghi, kể cả khi được gửi lén vào form AccountManagement. Khi người thường tạo tài khoản, server gán role Employee và scope Self cố định; không nhận role/scope từ client. Giữ ngăn tự xóa/tự vô hiệu hóa và bảo vệ tài khoản gắn nhân viên duyệt đặc biệt. Tài khoản không gắn Employee chỉ SuperAdmin quản lý; không được coi EmployeeID null là phạm vi All.

### Công thức quyết định

`ActiveAccount AND Authentication AND EndpointRule AND BusinessRule`.

EndpointRule thuộc một trong: công khai được liệt kê; hạ tầng tài khoản hiện tại; cá nhân (`PersonalPermission AND Owner/Relationship`); quản lý (`ManagementPermission AND Scope(resource)`); hoặc người duyệt/đối tượng được gán chính xác trên bản ghi với các quyền cần thiết. User Deny không bị role/default hay assignment thắng lại. Chọn đường personal/management/assigned theo mode đăng ký của endpoint, không tự fallback sang đường khác khi quyền của mode hiện tại bị Deny. Scope All không biến PersonalPermission thành quyền xem người khác.

Không bắt buộc cấp View cho mọi POST một cách ngầm định. Registry ghi rõ AND/OR quyền; dependency View/Download/Export được chuẩn hóa ở mục 7. UI không tự cấp View khi chọn Download. Engine trả `Allowed, Reason, Source (SuperAdmin/UserDeny/UserAllow/Role/Default/None), EffectiveScope, AccessPath, RequiredPermissions, MissingPermissions, PolicyVersion` để Preview, sidebar và thực thi dùng cùng quyết định. Cache theo request/version; sửa default/role/override/scope làm mất hiệu lực cache từ request kế tiếp, không chờ hết hạn cookie.

### DefaultPermissions do SuperAdmin cấu hình

DefaultPermissions là nguồn **grant động** cho mọi tài khoản gắn Employee hoạt động, độc lập tên role Employee/Admin/tùy chỉnh. Tài khoản không gắn Employee hoặc tài khoản dịch vụ không nhận default. Default không có Deny/scope riêng, không thay role. Có thể chọn mã cá nhân hoặc quản lý đã tồn tại; default quản lý vẫn chịu scope chung của từng tài khoản. Không đưa đặc quyền quản trị phân quyền vào catalog có thể cấp/default.

Chỉ SuperAdmin xem/sửa cấu hình mặc định, có preview nhóm bị ảnh hưởng, before/after, lý do, audit và kiểm soát đồng thời. Default Grant OR Role Grant đủ cho phép nếu không có override. Xóa default chỉ thu hồi với người không còn Role Grant/User Allow; User Deny chặn cả quyền cá nhân và quản lý đến từ default. Preview phải giải thích đủ các nguồn.

Không hardcode grant cá nhân trong HasPersonalPermission, PersonalSpaceAccess, sidebar hoặc seeder. Seeder chỉ bootstrap catalog/default đã được duyệt một lần có version, không ghi đè lựa chọn SuperAdmin mỗi lần chạy. Default cho cài mới khởi tạo rỗng, bộ quyền ban đầu cho dữ liệu cũ được xác định bằng backfill mục 8; không rỗng hóa quyền hiện hành. Màn hình DefaultPermissions là cấu hình hệ phân quyền được thiết kế, không tạo một module nghiệp vụ giả.

## 3. Phạm vi dữ liệu chung

| Giá trị | Ý nghĩa và dữ liệu bắt buộc |
| --- | --- |
| All | Toàn công ty, cấp tường minh bởi SuperAdmin. |
| OwnBranch | BranchID hiện tại của Employee liên kết; thiếu Employee/Branch thì không có dữ liệu. |
| OwnDepartment | Đồng thời `Resource.BranchID == Actor.Employee.BranchID AND Resource.DepartmentID == Actor.Employee.DepartmentID`; cả bốn ID và Employee phải khác null. Cùng DepartmentID nhưng khác BranchID vẫn từ chối. |
| Self | Chỉ dữ liệu có EmployeeID đích bằng EmployeeID của tài khoản. |
| CustomBranches | Một danh sách chi nhánh được chọn trong **một** cấu hình; rỗng/ID không hợp lệ thì từ chối. |

Scope lọc ngay trong IQueryable trước Count, phân trang, tổng hợp, Excel, lookup, tải tệp và dashboard. Không tải toàn bộ rồi chỉ ẩn dòng trên UI. GET theo id phải nạp quan hệ sở hữu từ database; không tin branchId/employeeId trong request. Create kiểm tra tất cả chi nhánh/nhân viên đích; Edit chuyển chi nhánh/phòng ban kiểm tra cả trước và sau. Batch từ chối toàn bộ nếu có phần tử ngoài scope, không lưu một phần âm thầm.

OwnDepartment phải dùng cặp BranchID/DepartmentID ở cả SQL predicate và kiểm tra tài nguyên, không chỉ sửa hàm Allows trong bộ nhớ. Department dùng chung giữa các branch không mở quyền chéo branch. Target không có cả hai ID thì từ chối, không suy branch từ DepartmentID hoặc fallback OwnBranch/All. Scope cá nhân luôn kết hợp quyền Personal và owner; scope quản lý hẹp không tự cắt quyền xem đúng bản ghi của mình khi đã có quyền Personal tương ứng.

Tài nguyên Employee, Profile, Education, Contract, Document lấy scope từ Employee sở hữu. Đơn giữ BranchId lưu trên đơn và quan hệ phòng ban theo đúng nhánh nghiệp vụ đang có; không tự thay snapshot bằng chi nhánh hiện tại. Công việc giữ kiểm tra creator/assignee/participant/workspace hiện có; WorkManagement lọc creator hoặc assignee theo `WorkTaskAccess`, không mở toàn bộ cây con. File luôn đi qua bản ghi cha đã được cho phép.

Branch-scoped devices, events, mappings không thể biểu diễn quyền phòng ban nếu bản ghi chưa ánh xạ nhân viên: OwnDepartment/Self không mở dữ liệu thô; không fallback lên chi nhánh. ManagedAttendance hiện có giới hạn Company/Branch riêng, giữ giới hạn này khi chuyển engine; scope chung là trần quyền, không bắt module phải hỗ trợ mọi scope.

Danh mục dùng chung không có owner/chi nhánh (Position, ContractType, loại nghỉ/tăng ca, hệ số, ngày lễ, mẫu lịch và Department nếu schema không gắn chi nhánh): quyền ghi cần All, trừ khi controller có quan hệ phạm vi xác minh được. Quyền xem danh mục dùng chung là đọc lookup theo chức năng được cấp, không kéo theo xem hồ sơ. Đây là quy tắc đích cần so sánh với hiện trạng, không phải khẳng định controller hiện đã chặn đủ. Với ứng viên nhiều chi nhánh, danh sách chỉ trả phần được phép; thêm/sửa yêu cầu mọi chi nhánh đích trong scope.

## 4. Danh mục quyền quản lý đề xuất

Tên mã dùng `Module.Action`. Giữ `Edit` để tương thích, hiển thị “Sửa”. Bốn cột đầu là Xem/Thêm/Sửa/Xóa; cột Khác chứa **từng checkbox độc lập**, không có một quyền Other bao trùm. Dấu — nghĩa là không có thao tác độc lập cần cấp, không tự sinh CRUD cho đủ cột.

| Nhóm nghiệp vụ / module | Xem | Thêm | Sửa | Xóa | Khác |
| --- | --- | --- | --- | --- | --- |
| Tổng quan / Dashboard | — | — | — | — | Manage (trang quản lý; Index cá nhân ở mục 5) |
| Nhân sự / Employees (gồm Education) | View | Create | Edit | Delete | Export, DeleteDocument |
| Nhân sự / Candidates | View | Create | Edit | Delete | Download, Export |
| Nhân sự / Contracts | View | Create | Edit | Delete | Download, Export, Cancel, Renew, Terminate |
| Nhân sự / ContractTypes | View | Create | Edit | Delete | — |
| Nhân sự / ProfileChanges | View | — | — | — | Approve, Reject |
| Tổ chức / Branches | View | Create | Edit | Delete | — |
| Tổ chức / Departments | View | Create | Edit | Delete | — |
| Tổ chức / Positions | View | Create | Edit | Delete | — |
| Lịch và chấm công / Shifts | View | Create | Edit | Delete | Status |
| Lịch và chấm công / SchedulePatterns | View | Create | Edit | Delete | — |
| Lịch và chấm công / Schedules | View | — | — | — | Plan, Save, History |
| Lịch và chấm công / ManagedAttendance | View | — | — | — | — |
| Lịch và chấm công / AttendanceDevices | View | Create | Edit | Delete | — |
| Lịch và chấm công / AttendanceMappings | View | Create | Edit | — | — |
| Lịch và chấm công / AttendanceEvents | View | — | — | — | Export, Resolve, Reprocess |
| Đơn từ / AttendanceExplanation | View | — | — | — | Approve, Reject, Download, Export |
| Đơn từ / Leave | View | — | — | — | Approve, Reject, Cancel, Download |
| Đơn từ / Overtime | View | — | — | — | Approve, Reject, Cancel, Confirm, Download, Report, Export |
| Đơn từ / LeaveTypes | View | Create | Edit | Delete | — |
| Đơn từ / LeaveBalances | View | — | Edit | — | — |
| Đơn từ / OvertimeTypes | View | — | Edit | — | — |
| Đơn từ / OvertimeRates | View | Create | — | — | — |
| Đơn từ / Holidays | View | Create | Edit | — | — |
| Công việc / WorkTasks | — | — | — | — | Assign |
| Công việc / WorkManagement | View | — | — | Delete | — |
| Công việc / WorkReports | View | — | — | — | — |
| Quy trình duyệt / ApprovalWorkflows | View | — | Edit | — | Reassign |
| Hệ thống / Accounts | View | Create | Edit | Delete | — |

Tách quyền trên thao tác đã có dù dùng chung action Edit: GET tạo mới/POST tạo → Create; GET sửa/POST sửa → Edit; xóa → Delete. Xác định id chuẩn hóa và bản ghi thật từ DB, không tin cờ isNew. Mapping/Pattern/Holiday dùng nullable id; LeaveTypes có Id=0; Shift theo form.Id, copy shift tạo bản ghi mới dùng Shifts.Create. SaveFromSchedule tạo ca cần Shifts.Create, không mượn Schedules.Save. Không tạo Delete cho Mapping/Holiday khi chưa có endpoint.

OvertimeSettings.Save luôn thêm OvertimeRateVersion, không sửa phiên bản cũ: dùng OvertimeRates.Create, không tạo Edit/Delete đích cho thao tác chưa có. AttendanceMappings hiện yêu cầu Company ở form/lưu; khi tách Create/Edit vẫn giữ giới hạn All này, không tự mở mapping dùng chung cho branch admin.

Đặc biệt thiết bị: GET Device giữ AttendanceDevices.View theo endpoint thực tế; POST form.Id=0 → AttendanceDevices.Create; id>0 sửa hoặc đăng ký máy pending → AttendanceDevices.Edit; DeleteDevice → AttendanceDevices.Delete. Máy chưa đăng ký chưa có branch cần All theo nghiệp vụ hiện hành; đổi branch kiểm tra scope trước/sau. Giữ version, unique code/MAC/serial/ISUP ID, kiểm tra khóa/HTTPS. View không cho đọc khóa plaintext. WorkTasks.Manage tách WorkManagement.View/Delete vì đã có xem/xóa quản lý. Rà soát source ngày 03/12 xác nhận DeleteDocument hiện đi từ Employees.Delete do thứ tự ResolveCode; mã mới Employees.DeleteDocument tách từ Delete, không từ Edit. Các thay đổi này chỉ là thiết kế mã quyền, không thêm nghiệp vụ.

Candidates.Export có endpoint ExportToExcel thật dù metadata catalog cũ chưa đầy đủ. Các mã Create/Delete mới và Personal ở mục 5 được thêm vào kế hoạch catalog/backfill, không tự cấp mặc định mà không đối chiếu.

ContractTypes giữ module riêng trong cùng nhóm Hợp đồng; loại bỏ kế thừa ngầm Contracts.* ở engine đích. Lý do: gộp một danh mục toàn công ty với hợp đồng có scope nhân viên dễ mở rộng quyền. Dữ liệu kế thừa cũ cần backfill rõ ràng theo mục 8. Education được gộp thực sự vào Employees theo yêu cầu; không còn hàng Education trên ma trận mới.

Không tạo Payroll, Timesheets, Payslips, Allowances, NotificationManagement, PushManagement, Settings, AuditLogs, Roles.* hoặc UserPermissions.* chỉ vì chúng xuất hiện trong nhóm UI. Không có controller nghiệp vụ tương ứng để cấp như một module độc lập. Trang RoleManagement/Audit có thật nhưng là chức năng đặc quyền SuperAdmin, không phải quyền AuditLogs.View có thể ủy quyền. WorkReports.Export có mã cũ nhưng không có action xuất: giữ lịch sử, không đưa vào catalog hoạt động mới. Administration.View thay bằng cổng SuperAdmin của Admin/Index, không cấp cho role khác.

### Role mặc định đề xuất

| Role | Quyền mặc định | Scope khởi tạo |
| --- | --- | --- |
| SuperAdmin | Đặc quyền cố định; không chỉnh từng checkbox | All |
| Admin | Không mặc nhiên toàn quyền theo tên role. Khi chuyển đổi lấy quyền hiện hữu đã đối chiếu; role mới khởi tạo rỗng để SuperAdmin chọn | Self, chỉ mở rộng tường minh |
| Employee | Role Grant do SuperAdmin cấu hình; DefaultPermissions áp dụng độc lập role, không có quyền cá nhân hardcode | Self |
| Role tùy chỉnh hiện có | Mẫu quyền do SuperAdmin định nghĩa; không thêm role chức danh giả định | Scope tài khoản do SuperAdmin chọn |

Không áp mặc định “Admin rỗng/Self” lên tài khoản đang chạy một cách tự động. Đây là mẫu cho tạo mới, dữ liệu cũ phải có bảng đối chiếu và phê chuẩn từng trường hợp xung đột.

## 5. Kiểm kê quyền cá nhân và ngoại lệ

Mọi quyền cá nhân nghiệp vụ là checkbox có thể cấu hình qua DefaultPermissions, Role Grant và User Allow/Deny. Không giữ intrinsic/bypass nghiệp vụ. PersonalSpaceAccess chỉ kiểm tra owner/Employee; HasPersonalPermission phải dùng engine. Category=Personal/Management là metadata catalog, không phải nguồn grant. Quyền cá nhân không dùng cùng mã với quản lý dù cùng entity.

| Module cá nhân đích | Action cấu hình được và điều kiện tài nguyên |
| --- | --- |
| PersonalDashboard | View: Home/Index, dữ liệu cá nhân; thống kê quản lý cần quyền quản lý từng module. |
| PersonalProfile | View, RequestChange: MyProfile/Index, RequestChange; owner, FieldKey/validation giữ nguyên. |
| PersonalProfileChanges | View: MyRequests, RequestDetails, chỉ người gửi. |
| PersonalSchedule; PersonalAttendance | View: lịch/chấm công của Employee hiện tại. |
| PersonalContracts | View, Download: Mine/MineDetails/MineDownload; đúng owner, trạng thái/file hợp lệ. |
| PersonalLeave | View, Create, Cancel, Download: WorkRequests Kind Leave, chỉ đường owner. |
| PersonalOvertime | View, Create, Cancel, Download: Kind Overtime, chỉ owner; OvertimePreview dùng Create. |
| PersonalAttendanceExplanation | View, Create, Cancel, Download: Index/Create/Details/Decide cancel/Evidence/Attachment của mình. |
| PersonalNotifications | View, Edit, Subscribe: Notifications/HeaderNotifications thuộc UserId hiện tại, Open còn kiểm tra quyền đích. |
| PersonalWorkTasks | View, Create, Delete, Progress, Checklist, Comment, Attach, Download, SubmitResult, SavePreference, Review, SharedView, SharedCreate: quan hệ creator/assignee/reviewer/participant/workspace, children và trạng thái theo từng action. |
| PersonalWorkGroups | View, Create, Edit, Delete: nhóm riêng của mình; CreateGroup/UpdateGroup/DeleteGroup và MoveToGroup dùng mã thao tác tương ứng. Không gộp Create/Edit/Delete vào một quyền Groups. |

PersonalWorkTasks.SharedView/SharedCreate cần workspace hợp lệ và quy tắc thành viên/chi nhánh; Review chỉ đúng reviewer, không mở nghiệm thu mọi task trong scope. WorkTasks.Assign vẫn là quyền quản lý, kiểm scope người nhận/reviewer; PersonalWorkTasks.Create không thay Assign. WorkManagement.View/Delete là đường quản lý trong scope, không cấp quyền sửa tiến độ hoặc nghiệm thu trái quan hệ nghiệp vụ. PersonalWorkTasks.Delete chỉ creator và điều kiện children hiện có.

MyWork/Index chỉ query/hiện nhóm riêng khi có PersonalWorkGroups.View; thiếu mã này vẫn có thể xem task đã được PersonalWorkTasks.View cho phép mà không lộ tên/thành viên nhóm. UpdateGroup (gồm archive/collapse/sort) và MoveToGroup cần PersonalWorkGroups.Edit + owner/task guard; CreateGroup/Create và DeleteGroup/Delete tách biệt. CreateSharedGroup tạo WorkGroups chung, dùng PersonalWorkTasks.SharedCreate + workspace theo nghiệp vụ hiện có, không tự cấp sửa/xóa nhóm chung chưa có endpoint.

GetWards chỉ trả lookup địa lý tối thiểu cho người có quyền form tương ứng: Employees.Create/Edit, Candidates.Create/Edit hoặc PersonalProfile.RequestChange; không buộc nhân viên có Employees.View để đổi địa chỉ cá nhân. Đường lookup trực tiếp cũng kiểm cùng quyền. Không coi endpoint lookup là công khai vì dữ liệu ít nhạy cảm.

Chỉ Login/AccessDenied, trang lỗi/Privacy không chứa dữ liệu nghiệp vụ, Logout và ChangePassword của chính tài khoản là hạ tầng không cần business permission; vẫn có active/authentication, credentials và anti-forgery phù hợp. Không đưa thêm nghiệp vụ vào ngoại lệ này.

### Sidebar ba khu vực dùng chung engine

| Khu | Nội dung và điều kiện |
| --- | --- |
| Cá nhân | Link theo mã Personal tương ứng; nút tạo/hủy/tải theo quyền riêng. Badge chỉ query khi có quyền View và lọc đúng owner/quan hệ. |
| Quản lý | Nhóm nghiệp vụ ở mục 4, link theo predicate mở trang thật: quyền + scope hợp lệ. Chờ tôi duyệt dùng quyền loại đơn và assignment; không dùng IsInRole(Admin) hoặc CompanyOnlyListCodes để tự cấp/chặn thay engine. |
| Quản trị hệ thống | Chỉ SuperAdmin: Admin, role, DefaultPermissions, override, scope, gán role và audit phân quyền. Accounts CRUD vẫn thuộc Quản lý khi được cấp; phần gán quyền trong form chỉ SuperAdmin. |

Desktop/mobile/quick link/Razor và backend dùng cùng registry/engine. Ẩn nhóm rỗng; không có View nhưng có Create thì có thể hiện link tạo riêng, không tự cấp View. Phép kiểm collection phải xác nhận scope có predicate query tương ứng, không mặc định Company. Notification/push xét quyền nội dung người nhận hiện tại, không gửi dữ liệu của module đã bị Deny. Trạng thái menu không thay thế bảo vệ endpoint.

## 6. Giữ nguyên cấu hình duyệt và cả hai nhánh workflow

Giữ nguyên bốn loại `LEAVE`, `OVERTIME`, `ATTENDANCE_EXPLANATION`, `PROFILE_CHANGE` và bộ mã View/Approve/Reject trong `ApprovalRequestTypes`. Giữ cấu hình theo BranchId, loại đơn, override EmployeeId nếu có, 1–2 cấp, danh sách người duyệt, version và hiệu lực. Không biến cấu hình người duyệt thành role hoặc scope mới.

| Nhánh | Điều kiện bắt buộc và hành vi giữ nguyên |
| --- | --- |
| Workflow bật/schema sẵn sàng | Tôn trọng `ApprovalWorkflow:SchemaReady` và `ApprovalWorkflow:Enabled:*` hiện có; tạo instance/snapshot theo cấu hình hiện hành. Người xử lý phải hoạt động, có Employee hoạt động, khác người gửi, có quyền chính xác Approve hoặc Reject, thuộc Approvers của bước Pending hiện tại. Snapshot `(UserId, EmployeeId)` phải cùng đúng. |
| Đường được chỉ định ngoài scope chung | Truy cập đúng đơn đã gán/hàng đợi/lịch sử được phép khi có View quản lý của loại đơn AND (Approve OR Reject) hữu hiệu. File thêm Download cùng module. Ngoại lệ theo id không mở scope cả module hay export toàn chi nhánh, không vượt User Deny của mã bắt buộc. Đây là chuẩn hóa cổng đọc; backfill dependency View cho reviewer đủ điều kiện, ghi delta trước cutover, không sửa cấu hình/bước duyệt. |
| Workflow tắt/chưa dùng | Giữ predicate thực tế của từng controller và loại trừ tự duyệt; kết hợp quyền View/Approve/Reject với scope. Khi tiếp quản giai đoạn 4, `WorkRequestsController.Accessible` dùng own UNION các bản ghi thuộc scope View và có Approve/Reject; `RequestApprovalAccess.InScope` còn trong repo nhưng không có call site tại đây. Không tự đưa điều kiện reviewer phòng ban/branch admin trong khảo sát cũ trở lại controller hoặc resolver. Các helper nghiệp vụ cũ được giữ nguyên. |
| Chuyển người duyệt | ApprovalWorkflows.Reassign và scope chi nhánh instance; người thay thế hoạt động/có quyền duyệt và View đúng loại đơn, instance/bước/trạng thái hợp lệ, chống cập nhật đồng thời, ghi log. SearchReplacement cũng cùng điều kiện để không lộ tài khoản. |
| Cấu hình chi nhánh | WorkflowPanel/SearchWorkflowApprovers cần ApprovalWorkflows.View; SaveWorkflow/SaveWorkflowBulk cần ApprovalWorkflows.Edit và scope mọi chi nhánh/nhân viên đích. Branches.Edit không tự cấp quyền cấu hình duyệt. |

Giữ instance đang chờ, snapshot người duyệt, action log và lịch sử nghiệp vụ; không tái tạo instance khi đổi mã quyền/role. Thu hồi Approve không thu hồi Reject nếu chưa Deny Reject, nhưng chặn đúng thao tác tương ứng. Người được gán có thể mất quyền xử lý sau thu hồi, khi đó SuperAdmin hoặc người được cấp Reassign xử lý bằng luồng hiện có.

Cancel instance giữ requester + Pending theo CancelAsync, thêm PersonalLeave/PersonalOvertime/PersonalAttendanceExplanation.Cancel tương ứng; legacy cancel giữ owner có Personal*.Cancel hoặc reviewer hợp lệ có Leave/Overtime.Cancel + scope và trạng thái. OwnDepartment ở nhánh legacy cũng kiểm cả BranchID/DepartmentID; ghi delta phân quyền, không đổi cấu hình người duyệt. Không thay workflow bằng role hoặc default grant.

Quyền xem lịch sử được phân biệt với quyền xử lý bước hiện tại: người từng tham gia/đã xử lý chỉ thấy tập lịch sử mà controller hiện cho phép, không được quyết định lại. Tất cả đường Approve/Reject/Cancel vẫn dùng transaction, row version và FinalApprovalService hiện có: số dư nghỉ, xác nhận tăng ca, điều chỉnh chấm công, áp thay đổi hồ sơ, audit, tệp và notification không thay đổi. Không đổi cờ workflow hay default route trong đợt thiết kế này.

## 7. Endpoint cần bảo vệ và các điểm phải xử lý khi triển khai

### Hợp đồng View / Download / Export dùng chung catalog và registry

| Loại endpoint | RequiredPermissions (cần mọi mã nối AND) |
| --- | --- |
| List/Details | Module.View của đúng đường Personal/Management, cộng owner/scope/assignment |
| Tải hoặc xem inline tệp/evidence/resume/avatar riêng | Module.View AND Module.Download cùng đường, kiểm bản ghi cha; download=false không bỏ Download |
| Export danh sách | Module.View AND Module.Export; cùng query filter với danh sách, không mở scope theo quyền Export |
| Báo cáo/xuất tăng ca | Overtime.View AND Report; export thêm Export |
| Lịch sử lịch | Schedules.View AND Schedules.History |
| Shared tasks | PersonalWorkTasks.View AND SharedView + workspace; tạo task chung cần Create AND SharedCreate; CreateSharedGroup dùng SharedCreate + workspace, không phải Create task |
| Notifications ReadAll/Update/Open | PersonalNotifications.View AND Edit + UserId hiện tại; Open kiểm quyền đích riêng |
| PublicKey/Subscription | PersonalNotifications.Subscribe + owner, anti-forgery cho POST; không yêu cầu View chỉ để đăng ký push |
| ApprovalInbox/assigned Details | View của loại đơn AND (Approve OR Reject), đúng tập assignment/processed; tải thêm Download. Xử lý cần đúng quyền thao tác và bước. |

Catalog lưu Dependencies tương ứng (View cho Download/Export, dependency bổ sung cho Report/History). UI báo thiếu dependency, không tự cấp View; engine kiểm AND ở request/Preview. Form CRUD chỉ cần quyền thao tác, không tự thêm View; lookup chỉ trả tối thiểu của form. Dependency AND giữa mã không cho trộn Personal.View với Management.Download. ApprovalInbox tổng hợp predicate OR theo từng loại đơn, nhưng từng loại giữ điều kiện AND đã nêu. Các chuẩn này áp dụng cho **mọi** dòng phụ lục A.

Ký hiệu `Personal*` trong bảng là viết tắt tài liệu, không phải wildcard được cấp hoặc so khớp runtime: Kind Leave → PersonalLeave/Leave, Overtime → PersonalOvertime/Overtime, giải trình → PersonalAttendanceExplanation/AttendanceExplanation. `View AND Download` sau tên module nghĩa là hai mã đầy đủ của chính module đó. Registry triển khai phải ghi từng mode và mã cụ thể; Kind không hợp lệ bị từ chối, không fallback Leave. Với profile change, đường self dùng PersonalProfileChanges.View và đường duyệt dùng ProfileChanges.View. DefaultPermissions không được chứa biểu thức/wildcard.

Phụ lục A là kiểm kê **từng public MVC action**, gồm verb và tên route ActionName; partial controller được tính chung. Route mặc định là `/{controller}/{action}/{id?}`; `/` là Home/Index. Không phát hiện attribute route riêng hoặc minimal API trong Program.cs. Public static helper không phải endpoint. Action không khai báo HttpGet/HttpPost hiện không có ràng buộc verb trong attribute: phụ lục ghi ANY, không giả định chỉ GET.

Các dòng ANY trả trang cần giới hạn GET khi triển khai; thao tác đổi dữ liệu phải POST và anti-forgery, gồm form JavaScript/JSON. Danh sách này là thiết kế bảo vệ, không khẳng định mã hiện tại đã đầy đủ các điều kiện đích.

| Bề mặt | Quy tắc đích / chỗ cần sửa registry |
| --- | --- |
| Login GET/POST, AccessDenied | Công khai có chủ đích; Login kiểm tra credentials/hoạt động, returnUrl nội bộ, anti-forgery POST. Không gán quyền quản lý. |
| Admin; RoleManagement toàn bộ; UserPermissions toàn bộ | SuperAdmin duy nhất; gồm GET danh sách/Preview/Audit và POST Clone/Create/Edit/Delete/Permissions. Không thể vượt bằng User Allow. |
| AccountManagement Create/Edit | Quyền tài khoản + scope; nhánh ghi role/scope chỉ SuperAdmin như mục 2. Lookup nhân viên gắn tài khoản cũng phải lọc. |
| CRUD EmployeeEducation | Employees.View/Create/Edit/Delete theo action; scope từ Employee cha. DeleteDocument dùng Employees.DeleteDocument, xác minh documentId thuộc employeeId, không dùng quyền xóa người thay quyền xóa tài liệu. |
| ContractType | ContractTypes.* tường minh sau backfill; hiện engine còn fallback Contracts.*, cần so sánh trước bỏ. |
| EmployeeContract | CRUD và Cancel/Renew/Terminate theo action; Download cần Contracts.View AND Download, export View AND Export. DeleteConfirmed/CancelConfirmed dùng ActionName; RenewConfirmed/TerminateConfirmed giữ tên action riêng. Mine* dùng PersonalContracts.View; MineDownload thêm PersonalContracts.Download và owner. |
| CandidateApplicants | CRUD tương ứng; ExportToExcel → Candidates.Export (bổ sung catalog); Resume/Avatar → Candidates.Download + View và scope cha. GetWards lookup riêng. |
| WorkShift, Pattern, CompanyHolidays, LeaveManagement | Form tạo/POST mới dùng Create, form sửa/POST cập nhật dùng Edit theo id thật (mục 4). DeleteType → LeaveTypes.Delete; OvertimeTypes POST chỉ sửa nhãn enum → OvertimeTypes.Edit; SetBalance → LeaveBalances.Edit. |
| WorkSchedule | Index/Grid → Schedules.View; CopyPeople/Plan → Schedules.Plan; SaveBatch → Schedules.Save; History → View AND History. Kiểm tra mọi nhân viên/ca/chi nhánh trong batch. |
| Attendance | Index/DeviceStatuses → AttendanceDevices.View; Device GET/POST Create hay Edit theo id; DeleteDevice → AttendanceDevices.Delete. Mappings → AttendanceMappings.View; Mapping GET/POST Create hay Edit theo id. Events → AttendanceEvents.View; Export → View AND Export; Resolve → Resolve; Reprocess → Reprocess. Pending device giữ điều kiện All. DeviceStatuses hiện có thể suy mã Manage không tồn tại. |
| ManagedAttendance | Index/Details → ManagedAttendance.View và giới hạn Company/Branch hiện có. PersonalAttendance tách đường self. |
| Home Management | Chỉ Dashboard.Manage và scope quản lý; bỏ yêu cầu suy luận Dashboard.View dư thừa từ filter nhưng vẫn kiểm tra quyền từng thẻ dữ liệu. |
| WorkRequests | review=false dùng PersonalLeave/PersonalOvertime.View, Create/OvertimePreview dùng Personal*.Create; review=true/Details quản lý dùng View loại đơn hoặc assigned với dependency mục 7. Evidence cần View AND Download cùng đường. Decide allowlist approve/reject/cancel/adjust, Kind từ DB; adjust Overtime.Approve + reviewer, Approved chưa xác nhận lương; cancel Personal*.Cancel hoặc legacy reviewer + mã quản lý Cancel; instance giữ CancelAsync. ConfirmOvertime → Overtime.Confirm; report View AND Report, export thêm Export. Không mặc định Kind lạ thành Leave. |
| AttendanceExplanation | Index/Create dùng PersonalAttendanceExplanation.View/Create; Review dùng View quản lý hoặc assigned có dependency; Export View AND Export trong scope; Details/Evidence/Attachment dùng đúng đường Personal/Management/assigned, file luôn View AND Download cùng đường. Cancel dùng PersonalAttendanceExplanation.Cancel; Approve/Reject giữ mã quản lý và bước. |
| EmployeeChangeRequests | Index/Details → ProfileChanges.View + scope hoặc assigned có dependency; Approve/Reject → quyền chính xác và nhánh workflow. MyProfile.RequestDetails cần PersonalProfileChanges.View + owner. |
| ApprovalInbox | Index hợp hàng đợi đúng assignment/quyền hiện hữu, không đòi quyền Reassign cho người chỉ duyệt. SearchReplacement/Reassign hiện kiểm tra ApprovalWorkflows.Edit và scope branch của instance. Giữ gate Edit khi Shadow; không mở bằng Reassign riêng lẻ. Chuyển gate sang Reassign là thay đổi riêng cần đánh giá delta. |
| MyWork | Mọi action cần PersonalWorkTasks.* theo phụ lục A, không bypass; SearchEmployees/Create giao người khác cần WorkTasks.Assign và scope từng người nhận/reviewer; lookup không trả toàn bộ nhân viên. |
| WorkManagement | Index/Details → WorkManagement.View; DeleteTask → WorkManagement.Delete và WorkTaskAccess/trạng thái. Tách mã từ Manage để không cấp xóa cho người chỉ xem. |
| WorkReports | Index → WorkReports.View, filter trước group/average; không có endpoint Export. |
| Notifications/HeaderNotifications | PersonalNotifications.View cho đọc; thay đổi cần View AND Edit; PublicKey/Subscription cần Subscribe, ownership và anti-forgery POST; Open kiểm tra quyền đích. |
| Static files/private uploads | MapStaticAssets không qua MVC permission. Hợp đồng và tệp riêng phải qua action; kiểm kê ảnh/tài liệu đang ở wwwroot và đường dẫn cũ khi triển khai, không giả định đặt quyền controller đã bảo vệ URL công khai. Không chuyển/xóa file trong đợt này. |

Services, dashboard, sidebar, Razor, push worker và notification access phải gọi cùng quyết định; menu không phải hàng rào bảo mật. Các link export/download không được xem là quyền View đơn thuần. Nội dung notification không đưa thông tin bản ghi ngoài quyền người nhận; thay quyền phải có hiệu lực ở request sau, đồng bộ security stamp/cache hiện có.

## 8. Quy tắc ánh xạ và chuyển đổi dữ liệu sau này

Phụ lục B liệt kê từng mã cũ tìm thấy trong migration/catalog và nơi kiểm tra trực tiếp. “Giữ mã” không có nghĩa tự cấp quyền; chỉ là tên đích. Mã nguồn tĩnh không thay thế kiểm kê Permissions/RolePermissions/UserPermissions thật.

| Trường hợp | Quy tắc chuyển đổi bắt buộc |
| --- | --- |
| Mã một–một còn dùng | Giữ tên, role grant và user override sau khi gỡ scope từng grant theo baseline runtime đã đối chiếu. |
| Education.X → Employees.X | Gộp View/Create/Edit/Delete. Nếu chỉ có Education.Allow, chuyển sang Employees.Allow sẽ mở quyền hồ sơ lớn hơn: không tự chuyển. Nếu Education.Deny và Employees.Allow, Deny toàn Employees sẽ thu hẹp quá mức: đưa vào danh sách quyết định thủ công. Deny thắng khi cùng nghĩa và đã chốt phạm vi tác động; không OR các grant cũ mù quáng. |
| Contracts.X từng cấp cho ContractTypes.X | Tách quyền explicit: tính effective ContractTypes bằng engine cũ (gồm deny/parent fallback), rồi lập delta theo từng user/role. Không bỏ fallback trước khi backfill và xác nhận không mở rộng danh mục toàn công ty. |
| Một mã có nhiều scope grant/deny | Runtime hiện gom theo mã rồi dùng UserDataScope/RoleDataScope. Không lấy hợp các scope trên dòng grant làm phạm vi mới. Giữ ảnh chụp tất cả dòng và so sánh quyết định mẫu. |
| Nhiều role/tài khoản | Không chọn ngẫu nhiên/không tự hợp thành role mạnh nhất. SuperAdmin chọn đúng một role đích; đối chiếu quyền hữu hiệu cũ, override và scope. Role scope xung đột hiện có thể làm runtime từ chối: không dùng chuyển đổi để tự mở quyền. |
| UserDataScope có sẵn | Sao chép cấu hình hợp lệ thành scope chung của tài khoản. |
| Chỉ có RoleDataScope | Vật chất hóa giá trị runtime hiện hành thành scope tài khoản; OwnBranch/OwnDepartment vẫn tham chiếu tổ chức hiện tại. Thiếu/không hợp lệ → chặn cấp quản lý và yêu cầu sửa dữ liệu, không All mặc định. |
| Mã cá nhân cũ/intrinsic | Chuyển sang mã Personal* ở mục 5 và phụ lục B. Lập baseline cohort thực sự được truy cập; SuperAdmin duyệt DefaultPermissions, role grants và ngoại lệ user để bảo toàn quyền mong muốn. Alias Deny trước đây bị intrinsic bỏ qua sẽ có hiệu lực thực ở engine mới: ghi delta rõ ràng, không chuyển âm thầm. Không cấp cả Personal và quản lý cho mọi người chỉ vì một mã cũ dùng chung. |
| WorkReports.Export, mã không có endpoint | Lưu lịch sử, ngừng hiển thị/cấp mới trong catalog hoạt động, không tái sử dụng cho chức năng khác. |
| Mã lạ có trong DB nhưng không trong nguồn | Đưa vào Unmapped để đối chiếu thủ công; không wildcard hoặc tự ánh xạ theo prefix. |

Các mã được tách thêm: OvertimeRates.Edit cũ → OvertimeRates.Create (lưu phiên bản mới); WorkTasks.Groups cũ → PersonalWorkGroups.View/Create/Edit/Delete; không tự cấp mọi mã chỉ vì có row cũ, đối chiếu baseline từng thao tác. Các PersonalWorkTasks.Delete/SubmitResult/SavePreference trước đây có endpoint/guard nhưng chưa có permission độc lập, nay phải được backfill tường minh hoặc vào DefaultPermissions đã duyệt.

Mô hình schema đích chi tiết ở mục 11; không tạo bảng/migration trong nhiệm vụ tài liệu. Ràng buộc đúng một role cần transaction và kiểm tra trạng thái hoàn chỉnh; unique index chỉ bảo đảm tối đa một. SuperAdmin cần serialize chống race, không chỉ kiểm tra Count trên UI.

Lộ trình được đề xuất, chưa được thực thi: kiểm kê DB read-only khi được giao; xuất baseline; xử lý xung đột; viết engine/registry riêng và so sánh với cũ; chuyển cả backend/UI/service của từng module; backfill trên DB thử bằng migration được yêu cầu riêng; giữ bảng/mã cũ và kế hoạch rollback; chỉ cutover sau nghiệm thu. Không xóa dữ liệu quyền/audit/workflow trong thiết kế này.

## 9. Tiêu chí nghiệm thu khi triển khai

- Mọi action trong phụ lục A có policy/guard tường minh; endpoint mới chưa đăng ký bị từ chối. Kiểm tra 401/403, GET form/POST lưu, anti-forgery và IDOR ở chi tiết/file/lookup/export/batch.
- Đúng một SuperAdmin và một role mỗi tài khoản khi tạo/sửa đồng thời; không thể gửi lén role/scope/override qua Accounts.Edit. Chặn tự khóa/xóa và mọi đường sửa SuperAdmin.
- Bảng chân trị ActiveAccount trước SuperAdmin; SuperAdmin trước override; UserDeny/Allow trước Role OR Default; thiếu mọi grant thì Deny; role inactive vẫn có thể nhận Default hợp lệ; bỏ Default nhưng còn Role thì vẫn Allow. Preview/sidebar/backend dùng cùng engine; không còn intrinsic nghiệp vụ.
- All/OwnBranch/OwnDepartment/Self/CustomBranches trên danh sách, count, file, Excel, dashboard và create/edit chuyển tổ chức; thiếu Employee, thiếu Branch/Department, scope rỗng, ứng viên nhiều branch, batch trộn scope.
- So sánh Education-only allow/deny, Employees parent, ContractTypes fallback, multi-role, scope trên từng dòng với baseline; không mở rộng quyền âm thầm.
- Chạy cả workflow bật và tắt cho bốn loại đơn; bước 1/2, tự duyệt, sai người/sai bước, Deny sau khi phân công, người được gán ngoài scope, reassign, hủy, lịch sử và xử lý đồng thời. Xác nhận hiệu ứng cuối chỉ xảy ra một lần.
- Quyền Personal cấu hình được, Deny chặn cả route trực tiếp; không mở người khác. Công việc giữ creator/assignee/reviewer/participant/workspace/parent-child; notification/push không rò dữ liệu sau thu hồi. OwnDepartment cùng DepartmentID khác BranchID phải từ chối ở query/Details/file/export/batch. CRUD thiết bị kiểm Create không Edit/Delete, Edit không Create/Delete, Delete không đổi khóa; form mới/sửa chọn mã đúng trước ghi.
- Kiểm catalog/registry hai chiều, View AND Download/Export (kể cả inline), scope xuất giống danh sách, Create/Edit của form chung và CRUD nhóm cá nhân. Test thiết bị/session/spool/dedup riêng với Identity; thay DefaultPermissions không ngắt CMS, không tái kích hoạt HTTP Push. Rehearsal backfill/rollback giữ mọi giao dịch nghiệp vụ sau cutover.

## 10. Kiểm kê API, HTTP Push, ISUP Worker và xác thực thiết bị

Nguồn bổ sung: `src/NhatTanHRM.Web/Program.cs`, `Services/IsupSecretProtection.cs`, toàn bộ `NhatTanHRM.ISUP.Worker/*.cs`, `docs/ATTENDANCE_GUIDE.md`, `docs/ISUP_CMS_WORKER.md`, migration `20261201005000_RemoveAttendanceHttpPushStorage`. Không chạy worker, SDK demo, kiểm tra port hoặc đọc giá trị khóa. Không tìm thấy controller ApiController/attribute route API hay minimal API trong source hiện tại; không suy ra rằng deployment không có gateway ngoài repo.

| Bề mặt | Hiện trạng từ mã nguồn | Bảo vệ đích / ranh giới |
| --- | --- | --- |
| API JSON/AJAX MVC | Attendance.DeviceStatuses; GetWards; Branch.WorkflowPanel/EmployeesPanel/SearchWorkflowApprovers/SaveWorkflow/Bulk; ApprovalInbox.SearchReplacement/Reassign; WorkSchedule.Grid/CopyPeople/Plan/SaveBatch; WorkShift.SaveFromSchedule; MyWork.SearchEmployees và các POST task/group/checklist; Notifications.Header/UnreadCount/Update/Open; HeaderNotifications.PublicKey/Subscription. Mọi public MVC action nằm trong 221 dòng phụ lục A, kể cả action trả partial/JSON. | Cookie Identity và engine nhân viên như registry; 401/403 phù hợp JSON; POST anti-forgery, resource/query scope và giới hạn dữ liệu. AJAX không phải kênh trusted, không bỏ engine vì không render View. |
| HTTP Push lịch sử | ATTENDANCE_GUIDE đánh dấu lưu trữ: từng có `POST /api/attendance/gateway/{deviceCode}` với Bearer key theo thiết bị. Hiện không còn AttendancePushController/AttendanceIntake. Migration RemoveAttendanceHttpPushStorage bỏ AttendanceConnectionLogs/IntakeTokenHash/CreatedAt; chưa kiểm chứng DB đã áp. | Không đăng ký lại endpoint hoặc tạo PushManagement grant. Policy rate limit attendance-intake còn trong Program không chứng minh route tồn tại. Nếu phục hồi cần thiết kế gateway/device auth riêng; không dùng cookie/default/role nhân viên xác thực thiết bị. |
| ISUP CMS | Worker Program dùng Host, không phải HTTP API. CmsWorker ENUM_DEV_AUTH (type 3) dùng GetDeviceKey theo IsupDeviceId: device tồn tại/IsActive, ưu tiên IsupKeyCiphertext, fallback cấu hình cho bản ghi chưa có ciphertext. Session key type 4/6; online/reregister 0/7; offline/keepalive/error gắn DeviceSessionManager. | Device principal độc lập dựa trên device credentials và session SDK; không Employee/UserId/DefaultPermissions. GetDeviceKey hiện không kiểm IsRegistered, điều kiện này có ở persistence; không khẳng định đã chặn ngay ở CMS. Không ghi khóa/session key ra log. |
| Bảo vệ khóa thiết bị | IsupSecretProtection dùng Data Protection purpose AttendanceIsupKeys.v1, app name NhatTanHRM.ISUP; key ring LOCALAPPDATA/NhatTanHRM/IsupKeys, DPAPI theo user Windows. Website ghi ciphertext, worker giải mã; khóa mới được đọc lần xác thực tiếp theo. | Create/Edit thiết bị cho phép nhập/đổi khóa theo scope, View không đọc plaintext. OS/service account/ACL key ring là quyền hạ tầng; không cấp grant nhân viên để giải mã. Giữ purpose/app/key ring và fallback đang có trong refactor; không đưa secret vào permission backfill hay tài liệu. |
| Alarm realtime | IsupAlarmWorker, AttendanceAlarmQueue/Spool, AttendanceAlarmPersistenceWorker nhận callback/đệm/ghi; DeviceSessionManager quản lý session. | Giữ ràng buộc serial/device/session/generation; kiểm chứng payload DeviceId khớp thiết bị đã xác thực. Không coi một DeviceId tự khai trong payload là đủ xác thực; không thêm RequirePermission nhân viên vào callback. Test spoof/reconnect/replay riêng, không tuyên bố hiện đã chứng minh tất cả bằng khảo sát tĩnh. |
| History/connectivity | IsupHistoryWorker lấy ACS/history qua session; IsupConnectivityWorker/IsupPersistenceWorker cập nhật trạng thái; NativeSdkLoader nạp SDK. | Worker/service principal dùng quyền OS/DB tối thiểu, không impersonate SuperAdmin; giữ retry/spool/dedup/session generation. Backfill phân quyền không đồng nghĩa chạy lại lịch sử chấm công. |
| Persistence chung | AttendancePersistenceService kiểm device IsActive AND IsRegistered AND BranchId khác null; branch lấy từ DB device, mapping nhân viên theo hiệu lực; parse/dedup/retry và kết quả lỗi riêng. | Không nhận BranchId/EmployeeId payload làm phạm vi quyền. Device không hợp lệ không ghi sự kiện hợp lệ dù nhân viên có mọi quyền View. Người dùng đọc/sửa/xuất dữ liệu sau ingest qua engine riêng. |
| Browser Push | BrowserPushWorker/Store/Sender là outbound thông báo web; HeaderNotifications dùng cookie và subscription UserId, khác HTTP Push thiết bị. | PersonalNotifications.Subscribe/View và engine quyền nội dung hiện tại của người nhận; subscription không là credential ingest, Isup key không là credential subscribe. |
| Static/vendor demo | MapStaticAssets và SDK Hikvision/demo không là API nghiệp vụ mới. | Kiểm tra deployment không public key ring/private uploads/demo server; không chạy demo hoặc thay deployment trong nhiệm vụ tài liệu. |

Ba miền độc lập: **account principal** (Identity + engine), **device principal** (ISUP key/session), **worker principal** (OS/DB/SDK). Đổi role/xóa Default Grant nhân viên không ngắt CMS. Vô hiệu hóa thiết bị/đổi key vẫn theo luồng thiết bị hiện có. AttendanceDevices.View không cấp ingest; máy kết nối được không có quyền đọc UI/hồ sơ. Không thêm bảng credential hoặc khôi phục HTTP Push trong đợt này.

## 11. Schema đích, ràng buộc và index

Thiết kế bảng AuthV2* song song trong giai đoạn chuyển đổi; DefaultPermissions là tên bảng đích. Giữ Identity và bảng cũ. Chưa viết DDL/migration hoặc sửa DB. UserId/RoleId khớp Identity nvarchar(450), PermissionId/BranchId int, thời điểm UTC datetimeoffset; cấu hình có thể sửa dùng SQL rowversion. Code tối đa 100; CodeNormalized unique theo collation cố định không phân biệt hoa thường, runtime so sánh tên mã canonical.

| Bảng | Cột/khóa/ràng buộc | Index |
| --- | --- | --- |
| AuthV2Permissions | PK Id; Code/CodeNormalized NOT NULL; Category Personal/Management; ModuleCode/ActionCode; ActionType View/Create/Update/Delete/Custom; IsActive, DefaultEligible, SortOrder, Description, RowVersion. Đặc quyền quản trị phân quyền không là permission cấp được. Code bất biến sau sử dụng. | UQ CodeNormalized; IX Category,ModuleCode,SortOrder |
| AuthV2PermissionDependencies | PK (PermissionId,RequiredPermissionId), FK hai đầu Restrict, CHECK hai ID khác nhau; validator transaction chặn chu kỳ và dependency sai đường Personal/Management. Dependency dùng AND, điều kiện OR nghiệp vụ thuộc registry. | IX RequiredPermissionId |
| DefaultPermissions | PK/FK PermissionId → catalog Restrict; grant thuần, không Denied/scope; actor FK Restrict, CreatedAt/UpdatedAt, RowVersion. Chỉ permission DefaultEligible hoạt động. Điều kiện cross-table kiểm qua service/trigger, không CHECK tham chiếu bảng khác. | PK cho load tập grant; IX UpdatedAt cho quản trị |
| AuthV2RoleGrants | PK (RoleId,PermissionId), FK Role/Permission Restrict, chỉ grant, không scope; actor/time. RoleMetadata.IsActive tiếp tục kiểm soát nguồn Role Grant. | IX PermissionId,RoleId để preview ảnh hưởng |
| AuthV2UserOverrides | PK (UserId,PermissionId), Effect tinyint CHECK IN (1=Allow,2=Deny); không dòng là Inherit, không scope; FK Restrict; Reason/actor/time/RowVersion. | IX PermissionId,UserId; PK load theo user |
| AuthV2UserScopes | PK/FK UserId Restrict; Kind CHECK enum All/OwnBranch/OwnDepartment/Self/CustomBranches; actor/time/RowVersion; đúng một scope mỗi tài khoản sau publish. | PK UserId |
| AuthV2UserScopeBranches | PK (UserId,BranchId), FK UserScope/Branch Restrict; chỉ CustomBranches có dòng, ít nhất một khi publish. | IX BranchId,UserId |
| AspNetUserRoles | Giữ PK/FK Identity; thêm UQ UserId sau xử lý multi-role. Không thêm RoleId vào AspNetUsers làm hai nguồn sự thật. Tạo user + membership + scope chung trong một transaction. | UQ UserId; IX RoleId,UserId nếu chưa tương đương |
| AuthV2SuperAdmin | Singleton PK Slot CHECK Slot=1; UserId UNIQUE FK AspNetUsers Restrict; cùng user duy nhất mang role SuperAdmin. Membership/trạng thái tài khoản và slot phải đồng bộ. | UQ UserId |
| AuthV2PolicyState | Singleton Slot=1, Version bigint, UpdatedAt/actor/RowVersion; tăng atomically khi đổi defaults/role/grant/override/scope/membership/catalog. | PK Slot |
| PermissionAuditLogs | Giữ lịch sử; bổ sung SchemaVersion/PolicyVersion/CorrelationId/BatchId nếu thiếu, before/after chứa nguồn Default/Role/User và scope. Không cascade xóa audit khi xóa chủ thể. | CreatedAtUtc,Id; SubjectUserId/RoleId hiện có; IX BatchId,Id |
| AuthV2BackfillBatches/Items | BatchId, source checksum, mapping version, trạng thái/actor/counts; item chứa user/role, mã cũ/đích, before/after/delta và lý do. Snapshot nhạy cảm lưu kho quản trị, không commit vào docs. | UQ BatchId,ItemKey; IX BatchId,Status |

UQ chỉ bảo đảm **tối đa một** role/scope/SA. Điều kiện **đúng một** sau bootstrap cần transaction serializable, service validation và trigger bảo vệ xóa/cập nhật membership/account/slot; validate toàn trạng thái trước publish engine V2. SQL Server không có deferred CHECK cross-table: không áp trigger đòi membership ngay lúc INSERT user trước khi insert role; tài khoản cấu hình dang dở không được đăng nhập. Bootstrap không publish engine khi còn thiếu dữ liệu. Thay SA dùng applock cùng tài nguyên bảo vệ membership hiện tại, không hạ trigger cũ trước khi bảo vệ mới được kiểm chứng.

CustomBranches tối thiểu một dòng/chỉ đúng Kind được kiểm atomically khi lưu/publish. OwnBranch/OwnDepartment tham chiếu Employee hiện tại, không sao chép branch/department rồi quên cập nhật khi chuyển công tác; predicate đích luôn kiểm cặp cho OwnDepartment. Restrict xóa Branch/Role/Permission đang được tham chiếu. Không cascade tài khoản/nhân viên qua hệ quyền. Audit, policy version và cấu hình ghi trong cùng transaction, RowVersion chống lost update.

Registry là artifact version hóa trong mã: Route/Verb/Mode, Category, RequiredPermissions AND/OR, ResourceResolver, QueryScope, BusinessGuard. Không lưu script quyền do user nhập vào DB. Kiểm tra tham chiếu catalog/registry hai chiều và dependency khi build/publish; không suy Contains(action). Schema thiết bị/session giữ độc lập, không thêm FK employee grant vào credentials thiết bị.

## 12. Backfill và rollback chi tiết

1. **Baseline có kiểm chứng:** ở nhiệm vụ triển khai riêng, kiểm kê DB thật/bản sao được phép: migration thực tế, SA, multi-role, scope, grants/deny, inactive, legacy module claims, mã lạ, default hành vi intrinsic, flags/instance workflow. Export snapshot bảo mật có checksum/count/version, backup kiểm chứng phục hồi; chưa thực hiện trong nhiệm vụ này.
2. **Catalog song song:** tạo mã Personal và CRUD tách theo phụ lục; giữ mã cũ/log/instance. Mã lạ đưa Unmapped, không wildcard. Tách Create/Edit/Delete bằng ma trận thao tác thực tế của mã cũ, gồm máy pending/All, không tự coi Edit mới bao gồm Delete. WorkTasks.Manage → WorkManagement.View/Delete có delta quyền xóa; Education/ContractTypes xử lý xung đột theo mục 8.
3. **Một role/scope:** SuperAdmin chọn role đích của multi-role, không hợp role mạnh nhất. Vật chất hóa UserDataScope hoặc role scope hiệu lực cũ; không hợp scope trên từng grant. OwnDepartment cần Branch + Department, ghi delta thu hẹp cross-branch; thiếu dữ liệu chặn và sửa cấu hình, không fallback All.
4. **Default và Personal:** tính cohort được truy cập thực sự từ engine/bypass/claims cũ; SuperAdmin duyệt bộ DefaultPermissions và ngoại lệ role/user để bảo toàn quyền mong muốn. Không coi mặc định role Employee là mặc định toàn nhân viên. Deny alias bị bypass ở cũ sẽ có hiệu lực ở mới: ghi delta và quyết định rõ. Không giữ fallback intrinsic sau cutover, không cấp cả personal/management cho mọi account chỉ từ một mã cũ dùng chung.
5. **Dependencies:** đối chiếu người có Download/Export nhưng thiếu View, reviewer assigned trước đây không cần View. Cấp dependency theo baseline hoặc ghi thay đổi được duyệt; xét cả quyền mở list/Details do View mới, không chỉ sửa 403 của file. Không auto-grant View rộng âm thầm. Export vẫn scope chung, assigned chỉ đúng id.
6. **Shadow/rehearsal:** engine mới chỉ ghi so sánh, không OR với Allow cũ. Delta theo User/Endpoint/Mode/Resource/Branch/Department/nguồn grant; chạy test cả hai workflow, CRUD, default override, OwnDepartment cross-branch, tệp/export/batch, thiết bị. Lưu BatchId/mapping hash/counts và expected/unexpected delta.
7. **Cutover:** freeze ghi cấu hình quyền ngắn hoặc dual-write có journal, bắt delta từ snapshot; validate SA/membership/scope/catalog/default/registry; chuyển atomic engine + registry/UI và PolicyVersion. Không đổi workflow flags/config branch/instances hoặc chạy lịch sử chấm công. Giữ schema cũ qua giai đoạn quan sát; mọi audit mới ghi mapping/batch để rollback.

**Rollback trước cutover:** engine cũ tiếp tục, không tác động dữ liệu nghiệp vụ; giữ snapshot/batch để điều tra. Không cần xóa bảng staging để hoàn tác quyết định truy cập.

**Rollback sau cutover:** freeze ghi cấu hình phân quyền ngắn, chụp delta từ BatchId. DefaultPermissions/mã tách có thể không biểu diễn chính xác trong schema cũ: tính materialized grants/overrides/scope tương thích và đối chiếu lại Deny/default revocation/dependencies. Delta không thể biểu diễn phải được xử lý trước chuyển; nếu chưa bảo đảm không mở quyền thì giữ V2 hoặc fail-closed đường ảnh hưởng, không bật cờ quay cũ mù quáng. Quay engine/registry/UI cùng phiên bản, tăng cache/security version, kiểm SA/role/scope và quyền mẫu.

Giữ mọi đơn, file, audit và thay đổi nghiệp vụ sau cutover; không restore toàn DB về backup cũ làm mất giao dịch. Không khôi phục HTTP Push, khóa thiết bị cũ hoặc thay cờ/cấu hình workflow khi rollback quyền. Xóa schema cũ chỉ ở yêu cầu riêng sau retention/backup. Rehearsal rollback trên DB thử là điều kiện nghiệm thu, không thực hiện ở nhiệm vụ tài liệu.

## Phụ lục A. Kiểm kê từng endpoint MVC

Cột hiện tại ghi cổng khai báo ở controller; module còn chịu suy mã và ngoại lệ trong PermissionModuleFilter, không đồng nghĩa mọi action đã có mã hợp lệ trong catalog. Cột đích là yêu cầu bảo vệ cụ thể; áp dụng thêm quy tắc chung ở mục 2–7. ANY là chưa có verb attribute, cần giới hạn GET cho trang đọc khi triển khai. Vị trí file:line là nguồn tĩnh tại thời điểm thiết kế.

| Verb hiện tại | Endpoint | Cổng hiện tại | Bảo vệ đích | Nguồn |
| --- | --- | --- | --- | --- |
| GET | /Account/Login | Theo action | Công khai có chủ đích | AccountController.cs:24 |
| POST | /Account/Login | Theo action | Công khai có chủ đích | AccountController.cs:31 |
| GET | /Account/AccessDenied | Theo action | Công khai có chủ đích | AccountController.cs:83 |
| POST | /Account/Logout | Theo action | ActiveAccount; tài khoản hiện tại | AccountController.cs:90 |
| GET | /Account/ChangePassword | Theo action | ActiveAccount; tài khoản hiện tại | AccountController.cs:99 |
| POST | /Account/ChangePassword | Theo action | ActiveAccount; tài khoản hiện tại | AccountController.cs:108 |
| ANY | /AccountManagement/Index | Module Accounts | Accounts.View + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:32 |
| GET | /AccountManagement/Create | Module Accounts | Accounts.Create + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:67 |
| POST | /AccountManagement/Create | Module Accounts | Accounts.Create + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:77 |
| GET | /AccountManagement/Edit | Module Accounts | Accounts.Edit + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:217 |
| POST | /AccountManagement/Edit | Module Accounts | Accounts.Edit + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:264 |
| POST | /AccountManagement/Delete | Module Accounts | Accounts.Delete + scope/quan hệ đích; mục 3/7 | AccountManagementController.cs:505 |
| ANY | /Admin/Index | Authorize SuperAdmin | SuperAdmin duy nhất | AdminController.cs:10 |
| GET | /ApprovalInbox/SearchReplacement | Authorize + guard trong action | ApprovalWorkflows.Edit + scope instance/trạng thái (gate thực tế) | ApprovalInboxController.cs:16 |
| POST | /ApprovalInbox/Reassign | Authorize + guard trong action | ApprovalWorkflows.Edit + scope instance/trạng thái (gate thực tế) | ApprovalInboxController.cs:45 |
| GET | /ApprovalInbox/Index | Authorize + guard trong action | View loại đơn AND (Approve OR Reject) + assigned/processed; mục 6/7 | ApprovalInboxController.cs:112 |
| ANY | /Attendance/Index | Module Attendance | AttendanceDevices.View + scope | AttendanceController.cs:40 |
| GET | /Attendance/DeviceStatuses | Module Attendance | Giữ SuperAdmin boundary: filter cũ tạo AttendanceDevices.Manage không được seed | AttendanceController.cs:62 |
| ANY | /Attendance/Device | Module Attendance | GET/wildcard dùng AttendanceDevices.View; scope máy hiện có; pending All | AttendanceController.cs:85 |
| POST | /Attendance/Device | Module Attendance | AttendanceDevices.Create nếu id=0/trống; Edit nếu id>0; scope cũ/mới; pending All | AttendanceController.cs:111 |
| POST | /Attendance/DeleteDevice | Module Attendance | AttendanceDevices.Delete + scope/version; pending All | AttendanceController.cs:189 |
| ANY | /Attendance/Mappings | Module Attendance | AttendanceMappings.View + scope | AttendanceController.cs:228 |
| ANY | /Attendance/Mapping | Module Attendance | AttendanceMappings.Create nếu mới; Edit nếu id có; All theo controller hiện có | AttendanceController.cs:269 |
| POST | /Attendance/Mapping | Module Attendance | AttendanceMappings.Create nếu mới; Edit nếu id có; All theo controller hiện có | AttendanceController.cs:288 |
| ANY | /Attendance/Events | Module Attendance | AttendanceEvents.View + scope | AttendanceController.cs:341 |
| ANY | /Attendance/Export | Module Attendance | AttendanceEvents.View AND Export + scope | AttendanceController.cs:355 |
| ANY | /Attendance/Resolve | Module Attendance | AttendanceEvents.Resolve + scope event/nhân viên | AttendanceController.cs:386 |
| POST | /Attendance/Resolve | Module Attendance | AttendanceEvents.Resolve + scope event/nhân viên | AttendanceController.cs:395 |
| POST | /Attendance/Reprocess | Module Attendance | AttendanceEvents.Reprocess + scope | AttendanceController.cs:417 |
| GET | /AttendanceExplanation/Index | Authorize + guard trong action | PersonalAttendanceExplanation.View + owner | AttendanceExplanationController.cs:179 |
| GET | /AttendanceExplanation/Create | Authorize + guard trong action | PersonalAttendanceExplanation.Create + owner/validation | AttendanceExplanationController.cs:209 |
| POST | /AttendanceExplanation/Create | Authorize + guard trong action | PersonalAttendanceExplanation.Create + owner/validation | AttendanceExplanationController.cs:317 |
| GET | /AttendanceExplanation/Review | Authorize + guard trong action | AttendanceExplanation.View + scope hoặc assigned có dependency mục 6/7 | AttendanceExplanationController.cs:720 |
| GET | /AttendanceExplanation/Export | Authorize + guard trong action | AttendanceExplanation.View AND Export + scope | AttendanceExplanationController.cs:820 |
| GET | /AttendanceExplanation/Details | Authorize + guard trong action | PersonalAttendanceExplanation.View + owner hoặc View quản lý + scope/assigned theo mode | AttendanceExplanationController.cs:868 |
| POST | /AttendanceExplanation/Decide | Authorize + guard trong action | Approve/Reject quản lý + đúng bước; cancel PersonalAttendanceExplanation.Cancel + owner | AttendanceExplanationController.cs:931 |
| GET | /AttendanceExplanation/Evidence | Authorize + guard trong action | PersonalAttendanceExplanation.View AND Download + owner hoặc View AND Download quản lý + scope/assigned | AttendanceExplanationController.cs:1200 |
| GET | /AttendanceExplanation/Attachment | Authorize + guard trong action | PersonalAttendanceExplanation.View AND Download + owner hoặc View AND Download quản lý + scope/assigned | AttendanceExplanationController.cs:1244 |
| ANY | /Branch/Index | Module Branches | Branches.View + scope/quan hệ đích; mục 3/7 | BranchController.cs:31 |
| GET | /Branch/Create | Module Branches | Branches.Create + scope/quan hệ đích; mục 3/7 | BranchController.cs:42 |
| POST | /Branch/Create | Module Branches | Branches.Create + scope/quan hệ đích; mục 3/7 | BranchController.cs:54 |
| GET | /Branch/Edit | Module Branches | Branches.Edit + scope/quan hệ đích; mục 3/7 | BranchController.cs:81 |
| GET | /Branch/WorkflowPanel | Module Branches | ApprovalWorkflows.View + scope chi nhánh | BranchController.cs:103 |
| GET | /Branch/EmployeesPanel | Module Branches | Branches.View + scope/quan hệ đích; mục 3/7 | BranchController.cs:162 |
| GET | /Branch/SearchWorkflowApprovers | Module Branches | ApprovalWorkflows.View + scope chi nhánh | BranchController.cs:178 |
| POST | /Branch/SaveWorkflow | Module Branches | ApprovalWorkflows.Edit + scope mọi đích | BranchController.cs:213 |
| POST | /Branch/SaveWorkflowBulk | Module Branches | ApprovalWorkflows.Edit + scope mọi đích | BranchController.cs:238 |
| POST | /Branch/Edit | Module Branches | Branches.Edit + scope/quan hệ đích; mục 3/7 | BranchController.cs:270 |
| GET | /Branch/Delete | Module Branches | Branches.Delete + scope/quan hệ đích; mục 3/7 | BranchController.cs:312 |
| POST | /Branch/Delete | Module Branches | Branches.Delete + scope/quan hệ đích; mục 3/7 | BranchController.cs:332 |
| GET | /CandidateApplicants/Index | Module Candidates | Candidates.View + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:16 |
| GET | /CandidateApplicants/Details | Module Candidates | Candidates.View + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:52 |
| GET | /CandidateApplicants/GetWards | Module Candidates | Lookup theo quyền form: Employees/Candidates.Create/Edit hoặc PersonalProfile.RequestChange | CandidateApplicantsController.cs:64 |
| GET | /CandidateApplicants/ExportToExcel | Module Candidates | Candidates.View AND Export + query scope danh sách; mục 7 | CandidateApplicantsController.cs:67 |
| GET | /CandidateApplicants/Create | Module Candidates | Candidates.Create + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:97 |
| POST | /CandidateApplicants/Create | Module Candidates | Candidates.Create + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:107 |
| GET | /CandidateApplicants/Edit | Module Candidates | Candidates.Edit + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:174 |
| POST | /CandidateApplicants/Edit | Module Candidates | Candidates.Edit + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:190 |
| GET | /CandidateApplicants/Delete | Module Candidates | Candidates.Delete + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:278 |
| POST | /CandidateApplicants/Delete | Module Candidates | Candidates.Delete + scope/quan hệ đích; mục 3/7 | CandidateApplicantsController.cs:286 |
| GET | /CandidateApplicants/Resume | Module Candidates | Candidates.View AND Download + scope/file cha; mục 7 | CandidateApplicantsController.cs:309 |
| GET | /CandidateApplicants/Avatar | Module Candidates | Candidates.View AND Download + scope/file cha; mục 7 | CandidateApplicantsController.cs:327 |
| GET | /CompanyHolidays/Index | Module Holidays | Holidays.View | CompanyHolidaysController.cs:14 |
| GET | /CompanyHolidays/Edit | Module Holidays | Holidays.Create nếu mới; Edit nếu id có; danh mục chung | CompanyHolidaysController.cs:26 |
| POST | /CompanyHolidays/Edit | Module Holidays | Holidays.Create nếu mới; Edit nếu id có; danh mục chung | CompanyHolidaysController.cs:35 |
| ANY | /ContractType/Index | Module ContractTypes | ContractTypes.View + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:22 |
| GET | /ContractType/Create | Module ContractTypes | ContractTypes.Create + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:33 |
| POST | /ContractType/Create | Module ContractTypes | ContractTypes.Create + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:45 |
| GET | /ContractType/Edit | Module ContractTypes | ContractTypes.Edit + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:82 |
| POST | /ContractType/Edit | Module ContractTypes | ContractTypes.Edit + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:98 |
| GET | /ContractType/Delete | Module ContractTypes | ContractTypes.Delete + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:141 |
| POST | /ContractType/Delete | Module ContractTypes | ContractTypes.Delete + scope/quan hệ đích; mục 3/7 | ContractTypeController.cs:157 |
| ANY | /Department/Index | Module Departments | Departments.View + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:23 |
| GET | /Department/Create | Module Departments | Departments.Create + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:35 |
| POST | /Department/Create | Module Departments | Departments.Create + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:47 |
| GET | /Department/Edit | Module Departments | Departments.Edit + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:77 |
| POST | /Department/Edit | Module Departments | Departments.Edit + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:93 |
| GET | /Department/Delete | Module Departments | Departments.Delete + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:144 |
| POST | /Department/Delete | Module Departments | Departments.Delete + scope/quan hệ đích; mục 3/7 | DepartmentController.cs:160 |
| GET | /EmployeeChangeRequests/Index | Module ProfileChanges | ProfileChanges.View + scope hoặc assigned | EmployeeChangeRequestsController.cs:40 |
| GET | /EmployeeChangeRequests/Details | Module ProfileChanges | ProfileChanges.View + scope hoặc assigned | EmployeeChangeRequestsController.cs:69 |
| POST | /EmployeeChangeRequests/Reject | Module ProfileChanges | ProfileChanges.Reject + scope hoặc assigned; mục 6 | EmployeeChangeRequestsController.cs:100 |
| POST | /EmployeeChangeRequests/Approve | Module ProfileChanges | ProfileChanges.Approve + scope hoặc assigned; mục 6 | EmployeeChangeRequestsController.cs:141 |
| ANY | /EmployeeContract/Index | Module Contracts | Contracts.View + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:28 |
| GET | /EmployeeContract/Details | Module Contracts | Contracts.View + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:45 |
| GET | /EmployeeContract/Download | Module Contracts | Contracts.View AND Download + scope/file cha; mục 7 | EmployeeContractController.cs:67 |
| GET | /EmployeeContract/Create | Module Contracts | Contracts.Create + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:174 |
| POST | /EmployeeContract/Create | Module Contracts | Contracts.Create + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:197 |
| GET | /EmployeeContract/Edit | Module Contracts | Contracts.Edit + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:457 |
| POST | /EmployeeContract/Edit | Module Contracts | Contracts.Edit + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:494 |
| GET | /EmployeeContract/Delete | Module Contracts | Contracts.Delete + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:701 |
| POST | /EmployeeContract/Delete | Module Contracts | Contracts.Delete + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:728 |
| GET | /EmployeeContract/Cancel | Module Contracts | Contracts.Cancel + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:775 |
| POST | /EmployeeContract/Cancel | Module Contracts | Contracts.Cancel + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:803 |
| GET | /EmployeeContract/Renew | Module Contracts | Contracts.Renew + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:848 |
| POST | /EmployeeContract/RenewConfirmed | Module Contracts | Contracts.Renew + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:854 |
| GET | /EmployeeContract/Terminate | Module Contracts | Contracts.Terminate + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:933 |
| POST | /EmployeeContract/TerminateConfirmed | Module Contracts | Contracts.Terminate + scope/quan hệ đích; mục 3/7 | EmployeeContractController.cs:942 |
| GET | /EmployeeContract/ExportToExcel | Module Contracts | Contracts.View AND Export + query scope danh sách; mục 7 | EmployeeContractController.Read.cs:40 |
| GET | /EmployeeContract/Mine | Module Contracts | PersonalContracts.View + owner | EmployeeContractController.Read.cs:93 |
| GET | /EmployeeContract/MineDetails | Module Contracts | PersonalContracts.View + owner | EmployeeContractController.Read.cs:104 |
| GET | /EmployeeContract/MineDownload | Module Contracts | PersonalContracts.View AND Download + owner/file cha | EmployeeContractController.Read.cs:115 |
| ANY | /Employee/Index | Module Employees | Employees.View + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:26 |
| GET | /Employee/Create | Module Employees | Employees.Create + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:52 |
| POST | /Employee/Create | Module Employees | Employees.Create + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:67 |
| GET | /Employee/Edit | Module Employees | Employees.Edit + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:223 |
| POST | /Employee/Edit | Module Employees | Employees.Edit + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:273 |
| GET | /Employee/Delete | Module Employees | Employees.Delete + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:592 |
| POST | /Employee/Delete | Module Employees | Employees.Delete + scope/quan hệ đích; mục 3/7 | EmployeeController.cs:614 |
| GET | /Employee/GetWards | Module Employees | Lookup theo quyền form: Employees/Candidates.Create/Edit hoặc PersonalProfile.RequestChange | EmployeeController.cs:737 |
| POST | /Employee/DeleteDocument | Module Employees | Employees.DeleteDocument + scope cha + documentId thuộc employeeId | EmployeeController.cs:747 |
| GET | /Employee/ExportToExcel | Module Employees | Employees.View AND Export + query scope danh sách; mục 7 | EmployeeController.cs:807 |
| ANY | /EmployeeEducation/Index | Module Education | Employees.View + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:22 |
| GET | /EmployeeEducation/Create | Module Education | Employees.Create + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:41 |
| POST | /EmployeeEducation/Create | Module Education | Employees.Create + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:59 |
| GET | /EmployeeEducation/Edit | Module Education | Employees.Edit + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:100 |
| POST | /EmployeeEducation/Edit | Module Education | Employees.Edit + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:116 |
| POST | /EmployeeEducation/Delete | Module Education | Employees.Delete + scope/quan hệ đích; mục 3/7 | EmployeeEducationController.cs:168 |
| GET | /HeaderNotifications/PublicKey | Authorize + guard trong action | PersonalNotifications.Subscribe + UserId; POST anti-forgery | HeaderNotificationsController.cs:15 |
| POST | /HeaderNotifications/Subscription | Authorize + guard trong action | PersonalNotifications.Subscribe + UserId; POST anti-forgery | HeaderNotificationsController.cs:18 |
| GET | /Home/Index | Module Dashboard | PersonalDashboard.View; thẻ quản lý kiểm quyền riêng | HomeController.cs:13 |
| GET | /Home/Management | Module Dashboard | Dashboard.Manage + scope; dữ liệu từng module kiểm riêng | HomeController.cs:24 |
| ANY | /Home/Privacy | Module Dashboard | Hạ tầng tài khoản; ActiveAccount, không dữ liệu nghiệp vụ | HomeController.cs:34 |
| ANY | /Home/Error | Module Dashboard | Hạ tầng tài khoản; ActiveAccount, không dữ liệu nghiệp vụ | HomeController.cs:39 |
| GET | /LeaveManagement/Index | Module LeaveTypes | LeaveTypes.View; danh mục chung | LeaveManagementController.cs:24 |
| GET | /LeaveManagement/OvertimeTypes | Module LeaveTypes | OvertimeTypes.View | LeaveManagementController.cs:33 |
| POST | /LeaveManagement/OvertimeTypes | Module LeaveTypes | OvertimeTypes.Edit; danh mục chung | LeaveManagementController.cs:37 |
| GET | /LeaveManagement/Type | Module LeaveTypes | LeaveTypes.Create nếu mới; Edit nếu id có; danh mục chung | LeaveManagementController.cs:63 |
| POST | /LeaveManagement/Type | Module LeaveTypes | LeaveTypes.Create nếu mới; Edit nếu id có; danh mục chung | LeaveManagementController.cs:74 |
| GET | /LeaveManagement/DeleteType | Module LeaveTypes | LeaveTypes.Delete; kiểm tra đang sử dụng | LeaveManagementController.cs:133 |
| POST | /LeaveManagement/DeleteType | Module LeaveTypes | LeaveTypes.Delete; kiểm tra đang sử dụng | LeaveManagementController.cs:142 |
| GET | /LeaveManagement/Balances | Module LeaveTypes | LeaveBalances.View + scope nhân viên | LeaveManagementController.cs:180 |
| POST | /LeaveManagement/SetBalance | Module LeaveTypes | LeaveBalances.Edit + scope nhân viên | LeaveManagementController.cs:208 |
| GET | /ManagedAttendance/Index | Authorize + guard trong action | ManagedAttendance.View + scope Company/Branch hiện có | ManagedAttendanceController.cs:19 |
| GET | /ManagedAttendance/Details | Authorize + guard trong action | ManagedAttendance.View + scope Company/Branch hiện có | ManagedAttendanceController.cs:95 |
| ANY | /MyProfile/Index | Module Profile | PersonalProfile.View + owner | MyProfileController.cs:48 |
| GET | /MyProfile/RequestChange | Module Profile | PersonalProfile.RequestChange + owner/FieldKey/validation | MyProfileController.cs:85 |
| POST | /MyProfile/RequestChange | Module Profile | PersonalProfile.RequestChange + owner/FieldKey/validation | MyProfileController.cs:179 |
| GET | /MyProfile/MyRequests | Module Profile | PersonalProfileChanges.View + owner | MyProfileController.cs:621 |
| GET | /MyProfile/RequestDetails | Module Profile | PersonalProfileChanges.View + owner | MyProfileController.cs:637 |
| GET | /MySchedule/Index | Module PersonalSchedule | PersonalSchedule.View + owner | MyScheduleController.cs:13 |
| GET | /MyWork/Index | Authorize + guard trong action | PersonalWorkTasks.View; shared thêm SharedView + workspace; nhóm riêng query riêng nếu PersonalWorkGroups.View | MyWorkController.cs:18 |
| GET | /MyWork/Create | Authorize + guard trong action | PersonalWorkTasks.Create; shared thêm SharedCreate; giao khác mình thêm WorkTasks.Assign + scope | MyWorkController.cs:163 |
| POST | /MyWork/Create | Authorize + guard trong action | PersonalWorkTasks.Create; shared thêm SharedCreate; giao khác mình thêm WorkTasks.Assign + scope | MyWorkController.cs:179 |
| GET | /MyWork/SearchEmployees | Authorize + guard trong action | PersonalWorkTasks.Create; người khác cần WorkTasks.Assign + scope lookup | MyWorkController.cs:252 |
| GET | /MyWork/Details | Authorize + guard trong action | PersonalWorkTasks.View + CanAccessTask; shared thêm SharedView nếu dùng đường workspace | MyWorkController.cs:260 |
| POST | /MyWork/UploadAttachment | Authorize + guard trong action | PersonalWorkTasks.Attach + CanWorkOnTask + validation file | MyWorkController.cs:300 |
| GET | /MyWork/DownloadAttachment | Authorize + guard trong action | PersonalWorkTasks.View AND Download + CanAccessTask/file cha | MyWorkController.cs:326 |
| POST | /MyWork/DeleteTask | Authorize + guard trong action | PersonalWorkTasks.Delete + creator + điều kiện children/trạng thái | MyWorkController.cs:339 |
| POST | /MyWork/ChangeStatus | Authorize + guard trong action | PersonalWorkTasks.Progress hoặc Review theo status; đúng assignee/reviewer | MyWorkController.cs:361 |
| POST | /MyWork/UpdateProgress | Authorize + guard trong action | PersonalWorkTasks.Progress + đúng assignee/trạng thái | MyWorkController.cs:409 |
| POST | /MyWork/ToggleChecklist | Authorize + guard trong action | PersonalWorkTasks.Checklist + CanWorkOnTask | MyWorkController.cs:426 |
| POST | /MyWork/SubmitResult | Authorize + guard trong action | PersonalWorkTasks.SubmitResult + assignee/CanAccessTask/trạng thái | MyWorkController.cs:441 |
| POST | /MyWork/AddChecklist | Authorize + guard trong action | PersonalWorkTasks.Checklist + CanWorkOnTask | MyWorkController.cs:455 |
| POST | /MyWork/AddComment | Authorize + guard trong action | PersonalWorkTasks.Comment + CanWorkOnTask | MyWorkController.cs:466 |
| POST | /MyWork/CreateSharedGroup | Authorize + guard trong action | PersonalWorkTasks.SharedCreate + workspace/owner hợp lệ | MyWorkController.cs:478 |
| POST | /MyWork/CreateGroup | Authorize + guard trong action | PersonalWorkGroups.Create + owner nhóm/task; trạng thái theo controller | MyWorkController.cs:493 |
| POST | /MyWork/UpdateGroup | Authorize + guard trong action | PersonalWorkGroups.Edit + owner nhóm/task; trạng thái theo controller | MyWorkController.cs:504 |
| POST | /MyWork/MoveToGroup | Authorize + guard trong action | PersonalWorkGroups.Edit + owner nhóm/task; trạng thái theo controller | MyWorkController.cs:518 |
| POST | /MyWork/DeleteGroup | Authorize + guard trong action | PersonalWorkGroups.Delete + owner nhóm/task; trạng thái theo controller | MyWorkController.cs:532 |
| POST | /MyWork/SavePreference | Authorize + guard trong action | PersonalWorkTasks.SavePreference + preference của mình | MyWorkController.cs:545 |
| GET | /Notifications/Index | Authorize + guard trong action | PersonalNotifications.View + UserId | NotificationsController.cs:14 |
| GET | /Notifications/Header | Authorize + guard trong action | PersonalNotifications.View + UserId | NotificationsController.cs:52 |
| GET | /Notifications/UnreadCount | Authorize + guard trong action | PersonalNotifications.View + UserId | NotificationsController.cs:59 |
| POST | /Notifications/ReadAll | Authorize + guard trong action | PersonalNotifications.View AND Edit + UserId; Open kiểm quyền đích | NotificationsController.cs:66 |
| POST | /Notifications/Update | Authorize + guard trong action | PersonalNotifications.View AND Edit + UserId; Open kiểm quyền đích | NotificationsController.cs:74 |
| POST | /Notifications/Open | Authorize + guard trong action | PersonalNotifications.View AND Edit + UserId; Open kiểm quyền đích | NotificationsController.cs:106 |
| GET | /OvertimeSettings/Index | Module OvertimeRates | OvertimeRates.View | OvertimeSettingsController.cs:14 |
| POST | /OvertimeSettings/Save | Module OvertimeRates | OvertimeRates.Create; thêm phiên bản hệ số mới, scope All | OvertimeSettingsController.cs:35 |
| GET | /PersonalAttendance/Index | Module PersonalAttendance | PersonalAttendance.View + owner | PersonalAttendanceController.cs:14 |
| ANY | /Position/Index | Module Positions | Positions.View + scope/quan hệ đích; mục 3/7 | PositionController.cs:22 |
| GET | /Position/Create | Module Positions | Positions.Create + scope/quan hệ đích; mục 3/7 | PositionController.cs:33 |
| POST | /Position/Create | Module Positions | Positions.Create + scope/quan hệ đích; mục 3/7 | PositionController.cs:45 |
| GET | /Position/Edit | Module Positions | Positions.Edit + scope/quan hệ đích; mục 3/7 | PositionController.cs:70 |
| POST | /Position/Edit | Module Positions | Positions.Edit + scope/quan hệ đích; mục 3/7 | PositionController.cs:84 |
| GET | /Position/Delete | Module Positions | Positions.Delete + scope/quan hệ đích; mục 3/7 | PositionController.cs:130 |
| POST | /Position/Delete | Module Positions | Positions.Delete + scope/quan hệ đích; mục 3/7 | PositionController.cs:145 |
| ANY | /RoleManagement/Index | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:19 |
| POST | /RoleManagement/Clone | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:39 |
| GET | /RoleManagement/Audit | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:74 |
| GET | /RoleManagement/Create | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:85 |
| POST | /RoleManagement/Create | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:89 |
| GET | /RoleManagement/Edit | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:119 |
| POST | /RoleManagement/Edit | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:129 |
| POST | /RoleManagement/Delete | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:160 |
| GET | /RoleManagement/Permissions | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:182 |
| POST | /RoleManagement/Permissions | Authorize SuperAdmin | SuperAdmin duy nhất | RoleManagementController.cs:191 |
| ANY | /UserPermissions/Index | Authorize SuperAdmin | SuperAdmin duy nhất | UserPermissionsController.cs:17 |
| GET | /UserPermissions/Edit | Authorize SuperAdmin | SuperAdmin duy nhất | UserPermissionsController.cs:41 |
| POST | /UserPermissions/Edit | Authorize SuperAdmin | SuperAdmin duy nhất | UserPermissionsController.cs:50 |
| GET | /UserPermissions/Preview | Authorize SuperAdmin | SuperAdmin duy nhất | UserPermissionsController.cs:163 |
| GET | /WorkManagement/Details | Authorize + guard trong action | WorkManagement.View + scope WorkTaskAccess | WorkManagementController.cs:15 |
| POST | /WorkManagement/DeleteTask | Authorize + guard trong action | WorkManagement.Delete + scope WorkTaskAccess + trạng thái | WorkManagementController.cs:31 |
| GET | /WorkManagement/Index | Authorize + guard trong action | WorkManagement.View + scope WorkTaskAccess | WorkManagementController.cs:55 |
| GET | /WorkReports/Index | Authorize + guard trong action | WorkReports.View + scope trước tổng hợp | WorkReportsController.cs:14 |
| GET | /WorkRequests/Index | Module Requests | !review: PersonalLeave/PersonalOvertime.View + owner; review: View quản lý hoặc assigned (mục 6/7) | WorkRequestsController.cs:34 |
| GET | /WorkRequests/Create | Module Requests | PersonalLeave/PersonalOvertime.Create theo Kind + owner/validation | WorkRequestsController.cs:142 |
| POST | /WorkRequests/Create | Module Requests | PersonalLeave/PersonalOvertime.Create theo Kind + owner/validation | WorkRequestsController.cs:153 |
| GET | /WorkRequests/OvertimePreview | Module Requests | PersonalOvertime.Create + dữ liệu lịch của mình | WorkRequestsController.cs:258 |
| GET | /WorkRequests/Details | Module Requests | Personal*.View + owner; hoặc View quản lý + scope/assigned theo mode | WorkRequestsController.cs:293 |
| GET | /WorkRequests/Evidence | Module Requests | Personal*.View AND Download + owner; hoặc View AND Download quản lý + scope/assigned | WorkRequestsController.cs:343 |
| POST | /WorkRequests/Decide | Module Requests | Kind từ DB: Approve/Reject quản lý; adjust Overtime.Approve; cancel Personal*.Cancel hoặc legacy quản lý Cancel; mục 6 | WorkRequestsController.cs:357 |
| POST | /WorkRequests/ConfirmOvertime | Module Requests | Overtime.Confirm + scope + quy tắc xác nhận | WorkRequestsController.cs:459 |
| GET | /WorkRequests/OvertimeReport | Module Requests | Overtime.View AND Report + scope | WorkRequestsController.OvertimeReport.cs:41 |
| GET | /WorkRequests/ExportOvertime | Module Requests | Overtime.View AND Report AND Export + scope | WorkRequestsController.OvertimeReport.cs:63 |
| ANY | /WorkSchedule/Index | Module Schedules | Schedules.View + scope | WorkScheduleController.cs:18 |
| GET | /WorkSchedule/Grid | Module Schedules | Schedules.View + scope | WorkScheduleController.cs:26 |
| GET | /WorkSchedule/CopyPeople | Module Schedules | Schedules.Plan + scope lookup | WorkScheduleController.cs:91 |
| POST | /WorkSchedule/Plan | Module Schedules | Schedules.Plan + scope mọi đích | WorkScheduleController.cs:102 |
| POST | /WorkSchedule/SaveBatch | Module Schedules | Schedules.Save + scope mọi đích | WorkScheduleController.cs:154 |
| GET | /WorkSchedule/History | Module Schedules | Schedules.View AND History + scope | WorkScheduleController.cs:252 |
| ANY | /WorkSchedulePattern/Index | Module SchedulePatterns | SchedulePatterns.View | WorkSchedulePatternController.cs:14 |
| GET | /WorkSchedulePattern/Edit | Module SchedulePatterns | SchedulePatterns.Create nếu mới; Edit nếu id có; danh mục chung | WorkSchedulePatternController.cs:17 |
| POST | /WorkSchedulePattern/Edit | Module SchedulePatterns | SchedulePatterns.Create nếu mới; Edit nếu id có; danh mục chung | WorkSchedulePatternController.cs:26 |
| POST | /WorkSchedulePattern/Delete | Module SchedulePatterns | SchedulePatterns.Delete; danh mục chung | WorkSchedulePatternController.cs:80 |
| ANY | /WorkShift/Index | Module Shifts | Shifts.View + scope | WorkShiftController.cs:14 |
| GET | /WorkShift/Edit | Module Shifts | Shifts.Create nếu mới/copy; Edit nếu sửa; scope nguồn/đích | WorkShiftController.cs:31 |
| POST | /WorkShift/Edit | Module Shifts | Shifts.Create nếu mới/copy; Edit nếu sửa; scope nguồn/đích | WorkShiftController.cs:53 |
| POST | /WorkShift/SaveFromSchedule | Module Shifts | Shifts.Create + scope ca/branch đích | WorkShiftController.cs:125 |
| POST | /WorkShift/ChangeStatus | Module Shifts | Shifts.Status + scope | WorkShiftController.cs:151 |
| POST | /WorkShift/Delete | Module Shifts | Shifts.Delete + scope | WorkShiftController.cs:165 |

Tổng cộng: **221 action declarations**; GET/POST cùng tên là các dòng riêng, partial đã được nhập về tên controller chính. Các tham số id/query/form không được coi là nguồn quyền đáng tin.

## Phụ lục B. Ánh xạ từng mã quyền cũ sang thiết kế mới

Tập mã lấy từ SQL catalog trong các migration .cs (không lấy snapshot/Designer). Đây là kiểm kê mã đã định nghĩa trong nguồn, không khẳng định database đã áp tất cả migration. Nhóm của mã đích và loại Xem/Thêm/Sửa/Xóa/Khác tra mục 4; alias cá nhân tra mục 5. Không có wildcard tự cấp quyền.

| Mã cũ | Mã đích / đường truy cập | Xử lý |
| --- | --- | --- |
| Accounts.Create | Accounts.Create | Giữ mã; quyền quản lý + scope chung |
| Accounts.Delete | Accounts.Delete | Giữ mã; quyền quản lý + scope chung |
| Accounts.Edit | Accounts.Edit | Giữ mã; quyền quản lý + scope chung |
| Accounts.View | Accounts.View | Giữ mã; quyền quản lý + scope chung |
| Administration.View | SuperAdmin duy nhất | Admin/Index; không còn checkbox có thể ủy quyền |
| ApprovalWorkflows.Edit | ApprovalWorkflows.Edit | Giữ mã; quyền quản lý + scope chung |
| ApprovalWorkflows.Reassign | ApprovalWorkflows.Reassign | Giữ mã; quyền quản lý + scope chung |
| ApprovalWorkflows.View | ApprovalWorkflows.View | Giữ mã; quyền quản lý + scope chung |
| AttendanceDevices.Edit | AttendanceDevices.Create + Edit + Delete | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| AttendanceDevices.View | AttendanceDevices.View | Giữ mã; quyền quản lý + scope chung |
| AttendanceEvents.Export | AttendanceEvents.Export | Giữ mã; quyền quản lý + scope chung |
| AttendanceEvents.Reprocess | AttendanceEvents.Reprocess | Giữ mã; quyền quản lý + scope chung |
| AttendanceEvents.Resolve | AttendanceEvents.Resolve | Giữ mã; quyền quản lý + scope chung |
| AttendanceEvents.View | AttendanceEvents.View | Giữ mã; quyền quản lý + scope chung |
| AttendanceExplanation.Approve | AttendanceExplanation.Approve | Giữ mã; quyền quản lý + scope chung |
| AttendanceExplanation.Cancel | PersonalAttendanceExplanation.Cancel | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| AttendanceExplanation.Create | PersonalAttendanceExplanation.Create | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| AttendanceExplanation.Download | AttendanceExplanation.Download (quản lý) / PersonalAttendanceExplanation.Download (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| AttendanceExplanation.Export | AttendanceExplanation.Export | Giữ mã; quyền quản lý + scope chung |
| AttendanceExplanation.Reject | AttendanceExplanation.Reject | Giữ mã; quyền quản lý + scope chung |
| AttendanceExplanation.View | AttendanceExplanation.View (quản lý) / PersonalAttendanceExplanation.View (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| AttendanceMappings.Edit | AttendanceMappings.Create + Edit | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| AttendanceMappings.View | AttendanceMappings.View | Giữ mã; quyền quản lý + scope chung |
| Branches.Create | Branches.Create | Giữ mã; quyền quản lý + scope chung |
| Branches.Delete | Branches.Delete | Giữ mã; quyền quản lý + scope chung |
| Branches.Edit | Branches.Edit | Giữ mã; quyền quản lý + scope chung |
| Branches.View | Branches.View | Giữ mã; quyền quản lý + scope chung |
| Candidates.Create | Candidates.Create | Giữ mã; quyền quản lý + scope chung |
| Candidates.Delete | Candidates.Delete | Giữ mã; quyền quản lý + scope chung |
| Candidates.Download | Candidates.Download | Giữ mã; quyền quản lý + scope chung |
| Candidates.Edit | Candidates.Edit | Giữ mã; quyền quản lý + scope chung |
| Candidates.View | Candidates.View | Giữ mã; quyền quản lý + scope chung |
| Contracts.Cancel | Contracts.Cancel | Giữ mã; quyền quản lý + scope chung |
| Contracts.Create | Contracts.Create | Giữ mã; quyền quản lý + scope chung |
| Contracts.Delete | Contracts.Delete | Giữ mã; quyền quản lý + scope chung |
| Contracts.Download | Contracts.Download | Giữ mã; quyền quản lý + scope chung |
| Contracts.Edit | Contracts.Edit | Giữ mã; quyền quản lý + scope chung |
| Contracts.Export | Contracts.Export | Giữ mã; quyền quản lý + scope chung |
| Contracts.Renew | Contracts.Renew | Giữ mã; quyền quản lý + scope chung |
| Contracts.Terminate | Contracts.Terminate | Giữ mã; quyền quản lý + scope chung |
| Contracts.View | Contracts.View | Giữ mã; quyền quản lý + scope chung |
| ContractTypes.Create | ContractTypes.Create | Giữ mã explicit; bỏ kế thừa Contracts chỉ sau đối chiếu/backfill |
| ContractTypes.Delete | ContractTypes.Delete | Giữ mã explicit; bỏ kế thừa Contracts chỉ sau đối chiếu/backfill |
| ContractTypes.Edit | ContractTypes.Edit | Giữ mã explicit; bỏ kế thừa Contracts chỉ sau đối chiếu/backfill |
| ContractTypes.View | ContractTypes.View | Giữ mã explicit; bỏ kế thừa Contracts chỉ sau đối chiếu/backfill |
| Dashboard.Manage | Dashboard.Manage | Giữ mã; quyền quản lý + scope chung |
| Dashboard.View | PersonalDashboard.View | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Departments.Create | Departments.Create | Giữ mã; quyền quản lý + scope chung |
| Departments.Delete | Departments.Delete | Giữ mã; quyền quản lý + scope chung |
| Departments.Edit | Departments.Edit | Giữ mã; quyền quản lý + scope chung |
| Departments.View | Departments.View | Giữ mã; quyền quản lý + scope chung |
| Education.Create | Employees.Create | Gộp; kiểm tra xung đột/mở rộng quyền thủ công, mục 8 |
| Education.Delete | Employees.Delete | Gộp; kiểm tra xung đột/mở rộng quyền thủ công, mục 8 |
| Education.Edit | Employees.Edit | Gộp; kiểm tra xung đột/mở rộng quyền thủ công, mục 8 |
| Education.View | Employees.View | Gộp; kiểm tra xung đột/mở rộng quyền thủ công, mục 8 |
| Employees.Create | Employees.Create | Giữ mã; quyền quản lý + scope chung |
| Employees.Delete | Employees.Delete + Employees.DeleteDocument | DeleteDocument thực tế bị phân loại Delete; tách quyền mà không cấp từ Edit |
| Employees.Edit | Employees.Edit | Không cấp DeleteDocument từ Edit; xem kết luận review endpoint ngày 03/12 |
| Employees.Export | Employees.Export | Giữ mã; quyền quản lý + scope chung |
| Employees.View | Employees.View | Giữ mã; quyền quản lý + scope chung |
| Holidays.Edit | Holidays.Create + Edit | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| Holidays.View | Holidays.View | Giữ mã; quyền quản lý + scope chung |
| Leave.Approve | Leave.Approve | Giữ mã; quyền quản lý + scope chung |
| Leave.Cancel | Leave.Cancel (quản lý) / PersonalLeave.Cancel (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| Leave.Create | PersonalLeave.Create | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Leave.Download | Leave.Download (quản lý) / PersonalLeave.Download (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| Leave.Reject | Leave.Reject | Giữ mã; quyền quản lý + scope chung |
| Leave.View | Leave.View (quản lý) / PersonalLeave.View (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| LeaveBalances.Edit | LeaveBalances.Edit | Giữ mã; quyền quản lý + scope chung |
| LeaveBalances.View | LeaveBalances.View | Giữ mã; quyền quản lý + scope chung |
| LeaveTypes.Delete | LeaveTypes.Delete | Giữ mã; quyền quản lý + scope chung |
| LeaveTypes.Edit | Không cấp mới từ alias này | Type GET/POST thực tế dùng LeaveTypes.View; Create/Edit được tách từ View sau rà soát endpoint |
| LeaveTypes.View | LeaveTypes.View + LeaveTypes.Create + LeaveTypes.Edit | Type GET/POST dùng View trong filter cũ; tách theo id form, giữ Company boundary |
| ManagedAttendance.View | ManagedAttendance.View | Giữ mã; quyền quản lý + scope chung |
| Notifications.Edit | PersonalNotifications.Edit | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Notifications.Subscribe | PersonalNotifications.Subscribe | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Notifications.View | PersonalNotifications.View | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Overtime.Approve | Overtime.Approve | Giữ mã; quyền quản lý + scope chung |
| Overtime.Cancel | Overtime.Cancel (quản lý) / PersonalOvertime.Cancel (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| Overtime.Confirm | Overtime.Confirm | Giữ mã; quyền quản lý + scope chung |
| Overtime.Create | PersonalOvertime.Create | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Overtime.Download | Overtime.Download (quản lý) / PersonalOvertime.Download (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| Overtime.Export | Overtime.Export | Giữ mã; quyền quản lý + scope chung |
| Overtime.Reject | Overtime.Reject | Giữ mã; quyền quản lý + scope chung |
| Overtime.Report | Overtime.Report | Giữ mã; quyền quản lý + scope chung |
| Overtime.View | Overtime.View (quản lý) / PersonalOvertime.View (cá nhân) | Tách theo mode/cohort; không copy hai nhánh lên mọi tài khoản; mục 12 |
| OvertimeRates.Edit | OvertimeRates.Create | Save luôn thêm version mới; không có sửa version cũ |
| OvertimeRates.View | OvertimeRates.View | Giữ mã; quyền quản lý + scope chung |
| OvertimeTypes.Edit | OvertimeTypes.Edit | Giữ mã; quyền quản lý + scope chung |
| OvertimeTypes.View | OvertimeTypes.View | Giữ mã; quyền quản lý + scope chung |
| PersonalAttendance.View | PersonalAttendance.View | Giữ mã Personal, cấp được qua Default/Role/User; owner/dependency mục 7 |
| PersonalContracts.Download | PersonalContracts.Download | Giữ mã Personal, cấp được qua Default/Role/User; owner/dependency mục 7 |
| PersonalContracts.View | PersonalContracts.View | Giữ mã Personal, cấp được qua Default/Role/User; owner/dependency mục 7 |
| PersonalSchedule.View | PersonalSchedule.View | Giữ mã Personal, cấp được qua Default/Role/User; owner/dependency mục 7 |
| Positions.Create | Positions.Create | Giữ mã; quyền quản lý + scope chung |
| Positions.Delete | Positions.Delete | Giữ mã; quyền quản lý + scope chung |
| Positions.Edit | Positions.Edit | Giữ mã; quyền quản lý + scope chung |
| Positions.View | Positions.View | Giữ mã; quyền quản lý + scope chung |
| Profile.Create | PersonalProfile.RequestChange | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| Profile.View | PersonalProfile.View + PersonalProfileChanges.View | Cấp được qua Default/Role/User; owner; baseline và delta mục 12 |
| ProfileChanges.Approve | ProfileChanges.Approve | Giữ mã; quyền quản lý + scope chung |
| ProfileChanges.Reject | ProfileChanges.Reject | Giữ mã; quyền quản lý + scope chung |
| ProfileChanges.View | ProfileChanges.View | Giữ mã; quyền quản lý + scope chung |
| SchedulePatterns.Delete | SchedulePatterns.Delete | Giữ mã; quyền quản lý + scope chung |
| SchedulePatterns.Edit | SchedulePatterns.Create + Edit | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| SchedulePatterns.View | SchedulePatterns.View | Giữ mã; quyền quản lý + scope chung |
| Schedules.History | Schedules.History | Giữ mã; quyền quản lý + scope chung |
| Schedules.Plan | Schedules.Plan | Giữ mã; quyền quản lý + scope chung |
| Schedules.Save | Schedules.Save | Giữ mã; quyền quản lý + scope chung |
| Schedules.View | Schedules.View | Giữ mã; quyền quản lý + scope chung |
| Shifts.Delete | Shifts.Delete | Giữ mã; quyền quản lý + scope chung |
| Shifts.Edit | Shifts.Create + Edit | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| Shifts.Status | Shifts.Status | Giữ mã; quyền quản lý + scope chung |
| Shifts.View | Shifts.View | Giữ mã; quyền quản lý + scope chung |
| WorkReports.Export | Không có trong catalog hoạt động | Chỉ có mã lịch sử; không tìm thấy endpoint export |
| WorkReports.View | WorkReports.View | Giữ mã; quyền quản lý + scope chung |
| WorkTasks.Assign | WorkTasks.Assign | Giữ mã; quyền quản lý + scope chung |
| WorkTasks.Attach | PersonalWorkTasks.Attach | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Checklist | PersonalWorkTasks.Checklist | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Comment | PersonalWorkTasks.Comment | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Create | PersonalWorkTasks.Create | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Download | PersonalWorkTasks.Download | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Groups | PersonalWorkGroups.View/Create/Edit/Delete | Tách CRUD nhóm riêng; owner và task guard; backfill mục 12 |
| WorkTasks.Manage | WorkManagement.View + WorkManagement.Delete | Tách thao tác đã có; không tự cấp mọi mã; baseline/delta theo mục 12 |
| WorkTasks.Progress | PersonalWorkTasks.Progress | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.Review | PersonalWorkTasks.Review | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.SharedCreate | PersonalWorkTasks.SharedCreate | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.SharedView | PersonalWorkTasks.SharedView | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |
| WorkTasks.View | PersonalWorkTasks.View | Quyền cá nhân cấu hình được; giữ guard quan hệ/workspace/trạng thái |

Tổng: **129 mã cũ** có định nghĩa trong migrations. Các mã đích bổ sung gồm Candidates.Export, CRUD tách ở mục 4, catalog Personal ở mục 5 và mã cho thao tác MyWork trước đây chưa có permission độc lập (Delete/SubmitResult/SavePreference). Đều có nghiệp vụ thật; không thêm endpoint nghiệp vụ mới hoặc tự cấp quyền.

### Mã suy luận không được dùng làm catalog mới

Filter cũ có thể sinh mã không được seed: LeaveTypes.Manage cho Type/POST DeleteType, OvertimeTypes.Manage cho POST OvertimeTypes, AttendanceDevices.Manage cho DeviceStatuses, Candidates.Export từ ExportToExcel. Đây là kết quả suy luận tên action, không phải quyền hợp lệ đã tồn tại trong DB. Registry đích ở phụ lục A/mục 7 sửa ánh xạ đến thao tác thật; không tạo hàng Manage để làm hết lỗi 403. Schedules.History hiện có mã riêng nhưng filter thường suy View; thiết kế dùng View AND History tường minh. Home.Management hiện có thể chịu cả Dashboard.View do filter và Dashboard.Manage trong action; đích chỉ dùng Manage cho cổng trang và quyền từng module cho dữ liệu.

### Đối chiếu dữ liệu còn chờ ở giai đoạn triển khai

Chưa có số tài khoản SuperAdmin, tài khoản nhiều role, quyền Unmapped, grant/deny xung đột hoặc instance chờ thực tế. Báo cáo chuyển đổi phải có các cột UserId/RoleId, mã cũ, nguồn grant/deny, scope cũ, quyết định baseline, mã đích, scope chung, delta quyền, lý do và người xác nhận; không ghi thông tin nhân sự nhạy cảm vào tài liệu công khai. Những mục này không cản việc hoàn thành thiết kế nguồn tĩnh, nhưng là điều kiện trước khi áp dụng lên dữ liệu thật.
