# Rà soát giao diện NhatTanHRM — 09/12/2026

Hoàn tất xuất ảnh lúc **2026-12-09T18:06:52+07:00**. Mã nguồn tham chiếu: `e0f4827`. **Chỉ kiểm tra/chụp; chưa sửa giao diện, nghiệp vụ, database; không migration, commit hoặc push.**

## 1. Kết quả và phạm vi

- **1342 ảnh PNG cuối**, gồm desktop 439, laptop 447, mobile 456. Kích thước ảnh đã kiểm: **1920×1080 / 1366×768 / 390×844**.
- **48 controller, 443 action, 260 Razor view** được kiểm kê. Có 608 bản ghi trạng thái/viewport đã chụp hoặc lưu bằng chứng lỗi; một trạng thái có thể có ba ảnh hoặc ảnh riêng ở vị trí cuộn.
- Chụp danh sách, form thêm/sửa, chi tiết, modal, tab, bộ lọc rỗng, sidebar từng nhóm/thu gọn, phần dưới form dài và vùng bảng/lịch/Kanban được cuộn tới. Đây là ảnh theo viewport, không kéo giãn ảnh toàn trang.
- Bao phủ đăng nhập/quên mật khẩu/tuyển dụng công khai; dashboard; nhân sự/thử việc/hợp đồng; công/lịch/ca/chốt công; thiết bị/đồng bộ/sinh trắc; đơn/duyệt; công việc/không gian/Kanban/lịch/việc con/định kỳ/thư viện mẫu/báo cáo; lương/tài khoản/phân quyền và các màn khác được phép mở.
- Các mục thiếu quyền, thiếu dữ liệu, thiếu ngữ cảnh hoặc lỗi render được liệt kê riêng; không dùng ảnh trang 403/redirect để tuyên bố đã mở thành công màn hình được bảo vệ.

### Tài khoản/vai trò đang có

| Nhãn ảnh | Vai trò thật | Ghi chú |
|---|---|---|
| actor-01 | SuperAdmin | Không liên kết nhân viên; một số luồng cá nhân bị từ chối đúng thiết kế. |
| actor-02 | IT | Có liên kết nhân viên, kiểm được luồng cá nhân trong quyền hiện có. |
| anonymous | Ẩn danh | Đăng nhập, quên mật khẩu, cổng tuyển dụng. |

Không tạo tài khoản thử, không đổi role/grant/mật khẩu để mở thêm chức năng. Các vai trò khác không có phiên tài khoản phù hợp trong đợt này không được giả lập.

## 2. Tính thực tế, an toàn dữ liệu và cách che

- Dùng Playwright/Edge headless. Host localhost cô lập khởi tạo từ Program hiện tại, dùng **nguyên controller, Razor, CSS/JS và dữ liệu HRM_DB thật**; không mock HTTP nghiệp vụ, không seed mẫu hoặc dựng lại giao diện.
- Khác biệt phục vụ kiểm tra: interceptor chặn SaveChanges/lệnh SQL ghi; chặn POST/PUT/PATCH/DELETE nghiệp vụ. Phiên cookie đọc được tạo từ hai tài khoản hiện có, vẫn qua Identity/Authorization V2; không thực hiện đăng nhập sai hoặc gửi OTP.
- Giữ cấu hình Development, không chạy Worker Production. Không dừng hoặc thay cấu hình ISUP Worker/website hiện hành. Không chạy đồng bộ/capture/enroll từ máy, không gửi đơn, không duyệt/công khai/lưu form.
- Không sửa CSS ứng dụng để ảnh đẹp hơn. Chờ load trang, font, AJAX và các chỉ báo bận; chụp tab/modal bằng điều khiển thật. Chỉ cuộn/resize theo kích thước yêu cầu.
- **Các khối xám là mặt nạ riêng tư**, không phải lỗi CSS hay ô bị disabled. Che tên/mã nhân viên, tài khoản/email/điện thoại/CCCD, địa chỉ/ảnh cá nhân, tài khoản ngân hàng, trường tiền/lương và nội dung form nhạy cảm khi có. Biểu đồ có nhãn tên người có thể bị che cả canvas.
- Mặt nạ đặt khi xuất ảnh, có cắt theo vùng cuộn/thanh điều hướng/modal để không che nhầm giao diện phía trước. Không xuất cookie, khóa, dữ liệu thô SQL, HTML cá nhân hoặc ảnh gốc chưa che vào gói bàn giao.
- Trạng thái rỗng dùng dữ liệu rỗng sẵn có hoặc một truy vấn GET không có kết quả; không xóa/tạo bản ghi để tạo ảnh. Dữ liệu thật có thể khác nhau theo thời điểm do người dùng/Worker khác; công cụ rà này không ghi dữ liệu.

## 3. Lỗi/cảnh báo UI/UX

Mức ưu tiên: **P1** lỗi chức năng cần xử lý sớm; **P2** ảnh hưởng đáng kể khả năng sử dụng/đọc trên mobile; **P3** cải thiện tính nhất quán hoặc cần xác minh thêm. Không tự sửa các mục dưới đây.

### UI-01 — P1: HTTP 500 khi IT mở chi tiết từ Quản lý/Báo cáo công việc

**Đường dẫn:** `/WorkManagement/Details?id={id}; /WorkReports/Details?id={id}`

Tài khoản IT có liên kết nhân viên nhận HTTP 500 với id công việc hiện có. Drawer thật hiển thị “Không thể mở công việc. Kiểm tra quyền hoặc tải lại trang.” Server báo không tìm thấy partial _TaskManagement. Đã tái hiện độc lập ở cả hai endpoint, tắt theo redirect khi kiểm HTTP. SuperAdmin không liên kết nhân viên nhận 302 sang AccessDenied cho bản ghi này; không tính đó là mở thành công.

**Tái hiện:** IT → Quản lý công việc → Tất cả công việc → Xem chi tiết. Với cùng phạm vi, gọi chi tiết từ Báo cáo công việc cũng lỗi. Không thay đổi trạng thái hay dữ liệu công việc.

**Đối chiếu nguồn:** src/NhatTanHRM.Web/Views/MyWork/Details.cshtml:17; src/NhatTanHRM.Web/Controllers/WorkManagementController.cs:30; src/NhatTanHRM.Web/Controllers/WorkReportsController.Analytics.cs:52. Cần kiểm tra ngữ cảnh tìm partial khi dùng lại view MyWork từ controller khác.

**Bằng chứng:** [actor-02-workmanagement-details-render-failure-actual-error-panel.png](mobile/actor-02-workmanagement-details-render-failure-actual-error-panel.png)

**Hướng rà tiếp:** Ưu tiên kiểm tra đường dẫn partial/context render; bổ sung regression theo vai trò IT. Chưa sửa trong đợt này.

### UI-02 — P2: Kanban mobile: bộ lọc/thống kê đẩy công việc xuống dưới khung đầu

**Đường dẫn:** `/MyWork?view=kanban`

Ở 390×844, vùng điều hướng, bộ lọc và nhiều badge thống kê chiếm phần lớn chiều cao. Khung đầu bắt đầu bằng cột Chưa thực hiện đang rỗng; việc có dữ liệu nằm ở cột kế tiếp và phải cuộn thêm.

**Bằng chứng:** [actor-02-mywork-index-kanban-default.png](mobile/actor-02-mywork-index-kanban-default.png) · [actor-02-mywork-index-kanban-existing-card.png](mobile/actor-02-mywork-index-kanban-existing-card.png)

**Hướng rà tiếp:** Xem xét thu gọn bộ lọc/thống kê trên mobile và chỉ dẫn cuộn ngang hoặc lối vào cột có dữ liệu.

### UI-03 — P2: Thiết lập lương mobile: form lọc chiếm gần trọn khung nhìn

**Đường dẫn:** `/SalarySettings`

Khung 390×844 hiển thị nhiều hàng bộ lọc; danh sách nhân viên nằm bên dưới thanh điều hướng ở ảnh đầu. Điều này tăng số lần cuộn trước khi bắt đầu công việc chính.

**Bằng chứng:** [actor-01-salarysettings-index-default-default.png](mobile/actor-01-salarysettings-index-default-default.png)

**Hướng rà tiếp:** Xem xét nhóm bộ lọc chính/phụ hoặc vùng lọc có thể thu gọn; chưa thay đổi giao diện.

### UI-04 — P2: Một số nhãn phụ của lịch chấm công còn rất nhỏ trên mobile

**Đường dẫn:** `/PersonalAttendance; /ManagedAttendance/Details?employeeId={id}`

Các nhãn ca/trạng thái sử dụng cỡ .6rem trong media mobile (khoảng 9,6px với font gốc 16px). Nội dung giờ chính đã đọc được nhưng nhãn phụ vẫn nhỏ, nhất là với nhiều dữ liệu trong ngày.

**Đối chiếu nguồn:** src/NhatTanHRM.Web/wwwroot/css/personal-attendance.css, các media rule .pa-label/.pa-credit/.pa-extra.

**Bằng chứng:** [actor-02-personalattendance-index-attendance-calendar.png](mobile/actor-02-personalattendance-index-attendance-calendar.png)

**Hướng rà tiếp:** Đánh giá cỡ chữ/độ tương phản của nhãn phụ trên điện thoại thật, đồng thời giữ ô ngày và vùng cuộn hiện tại.

### UI-05 — P2: Nút nhỏ/đóng modal cần xem lại kích thước thao tác chạm

**Đường dẫn:** `Các form/modal, đặc biệt công việc định kỳ và thẻ nhân viên`

Phép đo DOM ghi nhận các button/btn có chiều cao dưới 32px ở một số trạng thái mobile. Footer modal định kỳ và cụm nút biểu tượng sát nhau là các vị trí nên kiểm tra thao tác ngón tay.

**Bằng chứng:** [actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png](mobile/actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png) · [actor-01-employee-index-default-default.png](mobile/actor-01-employee-index-default-default.png)

**Hướng rà tiếp:** Cân nhắc vùng bấm và khoảng cách giữa thao tác đối lập; không tự sửa trong lượt chụp.

### UI-06 — P3: Thẻ tài khoản còn dàn một trường mỗi dòng

**Đường dẫn:** `/AccountManagement`

Một tài khoản chiếm gần một màn hình mobile trong khi nhiều trường ngắn. Trải nghiệm mật độ thông tin chưa đồng nhất với thẻ nhân viên và chấm công đã dùng hai cột.

**Bằng chứng:** [actor-01-accountmanagement-index-default-default.png](mobile/actor-01-accountmanagement-index-default-default.png)

**Hướng rà tiếp:** Cân nhắc bố trí gọn các trường ngắn khi rà thiết kế tiếp theo.

### UI-07 — P3 / cần đối chiếu môi trường: Ô giờ native hiển thị 12:00 AM trong form tiếng Việt

**Đường dẫn:** `/MyWork → Công việc định kỳ → Tạo mới → Thiết lập lặp lại`

Bản chụp Edge/Windows hiển thị AM/PM ở ô giờ mặc dù nhãn có UTC+7 và nhiều màn khác dùng HH:mm. Có thể phụ thuộc trình duyệt/hệ điều hành; chưa kết luận là lỗi nghiệp vụ hoặc lỗi trên Android/iOS.

**Bằng chứng:** [actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png](mobile/actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png)

**Hướng rà tiếp:** Đối chiếu cách nhập/đọc giờ trên thiết bị thật trước khi quyết định thay đổi.

### Tràn màn hình, loading, Console và AJAX

- Kiểm kích thước document/modal ở các trạng thái cuối có metadata: **0 trạng thái bị phát hiện tràn toàn trang/modal ra khỏi viewport**. Cuộn ngang nằm trong bảng/lịch/Kanban được phân biệt với tràn toàn trang.
- Không ghi nhận uncaught JavaScript exception kiểu TypeError/ReferenceError trong các trạng thái cuối đã chụp. Có Console HTTP 400/404/409/500 trong lượt duyệt: 400 do không có nhân viên thử việc đủ điều kiện; 404 do biến thể Edit thiếu id/điều hướng bị hủy; 409 ban đầu do lớp bảo vệ đọc nhầm literal SQL “Delete” (đã chỉnh riêng công cụ rồi chụp lại thiết bị); 500 của chi tiết công việc được xác nhận là UI-01.
- Probe độc lập mới trên Department/EmployeeAddress/Position không tái hiện 404 tài nguyên; không kết luận đó là lỗi JS thường trực. Log probe đã rút gọn, không chứa thông tin nhân sự.
- Bộ lọc GET/AJAX, tab/modal và tải phần bảng được kích hoạt ở các ảnh tương ứng. Không thử các yêu cầu AJAX lưu/duyệt/đồng bộ; các yêu cầu ghi bị lớp chặn từ chối không được tính là lỗi nghiệp vụ của ứng dụng.

## 4. Không mở được và giới hạn

- Chưa có hợp đồng, ứng viên tuyển dụng/thử việc đủ điều kiện, kỳ lương/phiếu lương/biên nhận, yêu cầu duyệt hoặc mẫu/lịch định kỳ đã lưu ở một số luồng. Chụp được form/list rỗng nhưng không có bản ghi để chụp mọi chi tiết/sửa/duyệt/phiên bản.
- Không gửi OTP hay thay mật khẩu để tạo trạng thái khôi phục; các URL cần phiên khôi phục có thể chuyển về trang trước. Ảnh trang đích redirect không chứng minh đã mở form có token.
- Thiết bị/đồng bộ/sinh trắc chỉ chụp trang cấu hình, hồ sơ, trạng thái cache và form thật được cấp quyền; không xác minh online/capture/enroll/overwrite/retry trên máy. Một số điều khiển có thể vô hiệu hóa do trạng thái thiết bị/quyền.
- Partial/layout không có URL độc lập được ghi trong view inventory. Chỉ dùng trong UI cha thật khi mở được; không bọc partial vào trang giả để tạo ảnh. Không khẳng định mọi nhánh Razor có điều kiện đã xuất hiện khi dữ liệu không đáp ứng.
- Edge mô phỏng viewport không thay nghiệm thu trên Android/iOS thật. Native select/date/time có thể phụ thuộc hệ điều hành. Ảnh có mặt nạ giới hạn việc đọc dữ liệu cá nhân; ưu tiên đánh giá bố cục/typography/controls.

### Các trạng thái chưa có ảnh thành công

| Vai trò | Controller / Action / trạng thái | Đường dẫn | Kết quả / nguyên nhân |
|---|---|---|---|
| Ẩn danh | Account / AccessDenied / default | `/Account/AccessDenied` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Account / ChangePassword / default | `/Account/ChangePassword` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AccountManagement / Edit / default | `/AccountManagement/Edit?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AccountManagement / ResetPassword / default | `/AccountManagement/ResetPassword?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | AccountManagement / Edit / default | `/AccountManagement/Edit?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | AccountManagement / ResetPassword / default | `/AccountManagement/ResetPassword?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Attendance / Resolve / default | `/Attendance/Resolve?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | Attendance / Resolve / default | `/Attendance/Resolve?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | LeaveManagement / OvertimeTypes / default | `/LeaveManagement/OvertimeTypes` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Admin / Index / default | `/Admin/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AttendanceClosing / Index / default | `/AttendanceClosing/Index?year=2026&month=12&branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AttendanceClosing / Branch / default | `/AttendanceClosing/Branch?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceClosing / Day / default | `/AttendanceClosing/Day?branchId={id}&year=2026&month=12&employeeId={id}&day=2026-12-09&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceClosing / Changes / default | `/AttendanceClosing/Changes?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceClosing / History / default | `/AttendanceClosing/History?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceClosing / Version / default | `/AttendanceClosing/Version?branchId={id}&year=2026&month=12&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceExplanation / Create / default | `/AttendanceExplanation/Create` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | AttendanceExplanation / Details / default | `/AttendanceExplanation/Details` | NO_EXISTING_DATA: No existing AttendanceExplanation |
| SuperAdmin | AttendanceClosing / Branch / default | `/AttendanceClosing/Branch?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | AttendanceClosing / Day / default | `/AttendanceClosing/Day?branchId={id}&year=2026&month=12&employeeId={id}&day=2026-12-09&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | AttendanceClosing / Changes / default | `/AttendanceClosing/Changes?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | AttendanceClosing / History / default | `/AttendanceClosing/History?branchId={id}&year=2026&month=12` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | AttendanceClosing / Version / default | `/AttendanceClosing/Version?branchId={id}&year=2026&month=12&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | AttendanceExplanation / Index / default | `/AttendanceExplanation/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | AttendanceExplanation / Create / default | `/AttendanceExplanation/Create` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | Branch / Edit / default | `/Branch/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | AttendanceExplanation / Details / default | `/AttendanceExplanation/Details` | NO_EXISTING_DATA: No existing AttendanceExplanation |
| IT | Branch / WorkflowPanel / default | `/Branch/WorkflowPanel?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | Branch / EmployeesPanel / default | `/Branch/EmployeesPanel?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | CandidateApplicants / Details / default | `/CandidateApplicants/Details` | NO_EXISTING_DATA: No existing CandidateApplicant |
| SuperAdmin | Branch / Edit / default | `/Branch/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | Branch / WorkflowPanel / default | `/Branch/WorkflowPanel?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | Branch / EmployeesPanel / default | `/Branch/EmployeesPanel?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | CandidateApplicants / Edit / default | `/CandidateApplicants/Edit` | NO_EXISTING_DATA: No existing CandidateApplicant |
| IT | CandidateApplicants / ConvertToProbation / default | `/CandidateApplicants/ConvertToProbation` | NO_EXISTING_DATA: No existing CandidateApplicant |
| SuperAdmin | CandidateApplicants / Details / default | `/CandidateApplicants/Details` | NO_EXISTING_DATA: No existing CandidateApplicant |
| SuperAdmin | CandidateApplicants / Edit / default | `/CandidateApplicants/Edit` | NO_EXISTING_DATA: No existing CandidateApplicant |
| SuperAdmin | CandidateApplicants / ConvertToProbation / default | `/CandidateApplicants/ConvertToProbation` | NO_EXISTING_DATA: No existing CandidateApplicant |
| IT | ContractType / Edit / default | `/ContractType/Edit` | NO_EXISTING_DATA: Edit requires an existing record id; no existing department/contract-type record is available. Create form captured separately. |
| IT | Department / Edit / default | `/Department/Edit` | NO_EXISTING_DATA: Edit requires an existing record id; no existing department/contract-type record is available. Create form captured separately. |
| SuperAdmin | ContractType / Edit / default | `/ContractType/Edit` | NO_EXISTING_DATA: Edit requires an existing record id; no existing department/contract-type record is available. Create form captured separately. |
| IT | EmployeeBiometrics / BulkSync / default | `/EmployeeBiometrics/BulkSync?deviceId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | EmployeeBiometrics / Import / default | `/EmployeeBiometrics/Import?employeeId={id}&deviceId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | EmployeeChangeRequests / Details / default | `/EmployeeChangeRequests/Details` | NO_EXISTING_DATA: No existing EmployeeChangeRequest |
| SuperAdmin | Department / Edit / default | `/Department/Edit` | NO_EXISTING_DATA: Edit requires an existing record id; no existing department/contract-type record is available. Create form captured separately. |
| IT | EmployeeContract / Details / default | `/EmployeeContract/Details` | NO_EXISTING_DATA: No existing EmployeeContract |
| IT | EmployeeContract / Edit / default | `/EmployeeContract/Edit` | NO_EXISTING_DATA: No existing EmployeeContract |
| IT | EmployeeContract / Renew / default | `/EmployeeContract/Renew` | NO_EXISTING_DATA: No existing EmployeeContract |
| SuperAdmin | EmployeeChangeRequests / Details / default | `/EmployeeChangeRequests/Details` | NO_EXISTING_DATA: No existing EmployeeChangeRequest |
| IT | EmployeeContract / MineDetails / default | `/EmployeeContract/MineDetails` | NO_EXISTING_DATA: No existing EmployeeContract |
| SuperAdmin | EmployeeContract / Details / default | `/EmployeeContract/Details` | NO_EXISTING_DATA: No existing EmployeeContract |
| SuperAdmin | EmployeeContract / Edit / default | `/EmployeeContract/Edit` | NO_EXISTING_DATA: No existing EmployeeContract |
| SuperAdmin | EmployeeContract / Renew / default | `/EmployeeContract/Renew` | NO_EXISTING_DATA: No existing EmployeeContract |
| SuperAdmin | EmployeeContract / Mine / default | `/EmployeeContract/Mine` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | EmployeeContract / MineDetails / default | `/EmployeeContract/MineDetails` | NO_EXISTING_DATA: No existing EmployeeContract |
| IT | Employee / Edit / default | `/Employee/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | Employee / Edit / default | `/Employee/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Employee / ConfirmOfficial / default | `/Employee/ConfirmOfficial?id={id}` | NO_ELIGIBLE_RECORD: No active probation employee in current data; existing employees cannot be confirmed again. No trial record was created. |
| SuperAdmin | Employee / ConfirmOfficial / default | `/Employee/ConfirmOfficial?id={id}` | NO_ELIGIBLE_RECORD: No active probation employee in current data; existing employees cannot be confirmed again. No trial record was created. |
| IT | ExecutiveDashboard / Index / default | `/ExecutiveDashboard/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | ExecutiveDashboard / Details / default | `/ExecutiveDashboard/Details` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | ExecutiveDashboard / Report / default | `/ExecutiveDashboard/Report` | NO_EXISTING_DATA: No existing id |
| SuperAdmin | ExecutiveDashboard / Details / default | `/ExecutiveDashboard/Details` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | ExecutiveDashboard / Report / default | `/ExecutiveDashboard/Report` | NO_EXISTING_DATA: No existing id |
| IT | ManagedAttendance / Index / default | `/ManagedAttendance/Index?year=2026&month=12&branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | ManagedAttendance / Details / default | `/ManagedAttendance/Details?employeeId={id}&year=2026&month=12` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | MyPayslips / Detail / default | `/MyPayslips/Detail` | NO_EXISTING_DATA: No existing id |
| SuperAdmin | MyPayslips / Index / default | `/MyPayslips/Index?year=2026` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyPayslips / Detail / default | `/MyPayslips/Detail` | NO_EXISTING_DATA: No existing id |
| SuperAdmin | MyProfile / Index / default | `/MyProfile/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyProfile / RequestChange / default | `/MyProfile/RequestChange` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyProfile / MyRequests / default | `/MyProfile/MyRequests` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyProfile / RequestDetails / default | `/MyProfile/RequestDetails` | NO_EXISTING_DATA: No existing id |
| SuperAdmin | MySchedule / Index / default | `/MySchedule/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Collaboration / default | `/MyWork?tools=collaboration` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Index / default | `/MyWork/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Create / default | `/MyWork/Create` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Details / default | `/MyWork/Details?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Edit / default | `/MyWork/Edit?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Library / default | `/MyWork/Library?kind=Task&id={id}&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | MyWork / Repeating / default | `/MyWork?tools=recurring` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / CopyTask / default | `/MyWork/CopyTask?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / TemplateVersion / default | `/MyWork/TemplateVersion` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Schedule / default | `/MyWork/Schedule` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | News / Details / default | `/News/Details` | NO_EXISTING_DATA: No existing NewsArticle |
| IT | MyProfile / RequestDetails / default | `/MyProfile/RequestDetails` | NO_EXISTING_DATA: No existing id |
| SuperAdmin | Notifications / Header / default | `/Notifications/Header` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | PayrollComponents / Details / default | `/PayrollComponents/Details` | NO_EXISTING_DATA: No existing PayrollComponent |
| SuperAdmin | Payroll / Detail / default | `/Payroll/Detail` | NO_EXISTING_DATA: No existing PayrollBatchVersion |
| IT | MyWork / Library / default | `/MyWork/Library?kind=Task&id={id}&version=1` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | MyWork / TemplateVersion / default | `/MyWork/TemplateVersion` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | MyWork / Schedule / default | `/MyWork/Schedule` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | News / Details / default | `/News/Details` | NO_EXISTING_DATA: No existing NewsArticle |
| IT | News / Edit / default | `/News/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Notifications / Header / default | `/Notifications/Header` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | PayrollComponents / Index / default | `/PayrollComponents/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollComponents / Edit / default | `/PayrollComponents/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollComponents / Details / default | `/PayrollComponents/Details` | NO_EXISTING_DATA: No existing PayrollComponent |
| IT | Payroll / Index / default | `/Payroll/Index?year=2026&month=12&branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | Payroll / Detail / default | `/Payroll/Detail` | NO_EXISTING_DATA: No existing PayrollBatchVersion |
| IT | Payroll / Inquiries / default | `/Payroll/Inquiries?branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollOverview / Index / default | `/PayrollOverview/Index?year=2026&month=12` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollPayments / Index / default | `/PayrollPayments/Index?year=2026&month=12&branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollReports / Index / default | `/PayrollReports/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollTemplates / Index / default | `/PayrollTemplates/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollTemplates / Edit / default | `/PayrollTemplates/Edit` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | PayrollTemplates / Details / default | `/PayrollTemplates/Details` | NO_EXISTING_DATA: No existing PayrollTemplate |
| SuperAdmin | PayrollTemplates / Details / default | `/PayrollTemplates/Details` | NO_EXISTING_DATA: No existing PayrollTemplate |
| SuperAdmin | PersonalAttendance / Index / default | `/PersonalAttendance/Index?year=2026&month=12` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | Position / Edit / default | `/Position/Edit` | PARAMETER_REQUIRED: Edit requires an existing id; the actual existing-record edit variant was captured separately. |
| IT | Position / Edit / default | `/Position/Edit` | PARAMETER_REQUIRED: Edit requires an existing id; the actual existing-record edit variant was captured separately. |
| IT | SalarySettings / Index / default | `/SalarySettings/Index?branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | SalarySettings / Detail / default | `/SalarySettings/Detail?employeeId={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | SalarySettings / Detail / default | `/SalarySettings/Detail?employeeId={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | WorkManagement / Details / default | `/WorkManagement/Details?id={id}` | HTTP_ERROR: HTTP 500 |
| SuperAdmin | WorkManagement / Details / default | `/WorkManagement/Details?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkReports / Index / default | `/WorkReports/Index` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkRequests / Index / default | `/WorkRequests/Index?kind=Leave&branchId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkRequests / Create / default | `/WorkRequests/Create?kind=Leave` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkRequests / Details / default | `/WorkRequests/Details` | NO_EXISTING_DATA: No existing WorkRequest |
| SuperAdmin | Workspaces / Create / default | `/Workspaces/Create` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | Workspaces / Settings / default | `/Workspaces/Settings?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | Workspaces / Metadata / default | `/Workspaces/Metadata?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | WorkRequests / Details / default | `/WorkRequests/Details` | NO_EXISTING_DATA: No existing WorkRequest |
| IT | Workspaces / Create / default | `/Workspaces/Create` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| IT | Workspaces / Settings / default | `/Workspaces/Settings?id={id}` | COMPONENT_IN_PARENT: Partial view must be opened inside its actual parent UI; no standalone synthetic wrapper used. |
| SuperAdmin | MyWork / Index / kanban | `/MyWork?view=kanban` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Index / calendar | `/MyWork?view=calendar` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Index / shared | `/MyWork?space=shared` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Library / templates | `/MyWork?tools=templates` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Library / workspace-template-library | `/MyWork?space=shared&tools=templates` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkRequests / Index / overtime-list | `/WorkRequests?kind=Overtime` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkRequests / Create / overtime-form | `/WorkRequests/Create?kind=Overtime` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkReports / Index / personal-report | `/WorkReports?mode=personal` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | WorkReports / Index / management-report | `/WorkReports?mode=management` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Sidebar / default | `/AuthorizationV2/Sidebar?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / CreateRole / default | `/AuthorizationV2/CreateRole` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / EditRole / default | `/AuthorizationV2/EditRole?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / RoleDetails / default | `/AuthorizationV2/RoleDetails?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | MyWork / Index / shared | `/MyWork?space=shared` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | MyWork / Library / workspace-template-library | `/MyWork?space=shared&tools=templates` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Index / default | `/AuthorizationV2` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Defaults / default | `/AuthorizationV2/Defaults` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Roles / default | `/AuthorizationV2/Roles` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Accounts / default | `/AuthorizationV2/Accounts` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Role / default | `/AuthorizationV2/Role?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Account / default | `/AuthorizationV2/Account?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AuthorizationV2 / Preview / default | `/AuthorizationV2/Preview?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | AccountManagement / Details / details | `/AccountManagement/Details?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | LeaveManagement / TypeDetails / details | `/LeaveManagement/TypeDetails` | NO_EXISTING_DATA: No existing LeaveType |
| SuperAdmin | LeaveManagement / TypeDetails / details | `/LeaveManagement/TypeDetails` | NO_EXISTING_DATA: No existing LeaveType |
| IT | CompanyHolidays / Details / details | `/CompanyHolidays/Details` | NO_EXISTING_DATA: No existing CompanyHoliday |
| IT | ContractType / Details / details | `/ContractType/Details` | NO_EXISTING_DATA: No existing ContractType |
| IT | Department / Details / details | `/Department/Details` | NO_EXISTING_DATA: No existing Department |
| SuperAdmin | CompanyHolidays / Details / details | `/CompanyHolidays/Details` | NO_EXISTING_DATA: No existing CompanyHoliday |
| SuperAdmin | ContractType / Details / details | `/ContractType/Details` | NO_EXISTING_DATA: No existing ContractType |
| SuperAdmin | Department / Details / details | `/Department/Details` | NO_EXISTING_DATA: No existing Department |
| IT | WorkShift / Details / details | `/WorkShift/Details` | NO_EXISTING_DATA: No existing WorkShift |
| IT | WorkSchedulePattern / Details / details | `/WorkSchedulePattern/Details` | NO_EXISTING_DATA: No existing WorkSchedulePattern |
| IT | WorkReports / Details / details | `/WorkReports/Details?id={id}` | HTTP_ERROR: Re-tested with a valid task id: account without employee link is redirected to access denied; IT account receives HTTP 500 (missing _TaskManagement partial). |
| SuperAdmin | WorkShift / Details / details | `/WorkShift/Details` | NO_EXISTING_DATA: No existing WorkShift |
| SuperAdmin | WorkSchedulePattern / Details / details | `/WorkSchedulePattern/Details` | NO_EXISTING_DATA: No existing WorkSchedulePattern |
| SuperAdmin | WorkReports / Details / details | `/WorkReports/Details?id={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Index / workspace | `/MyWork?space=shared&workspaceId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| SuperAdmin | MyWork / Index / workspace-recurring | `/MyWork?tools=recurring&workspaceId={id}` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | SalarySettings / Import / interactive-import | `/SalarySettings` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | MyWork / Create / interactive-create | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | MyWork / Details / interactive-details | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | MyWork / CreateChild / interactive-createchild | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | MyWork / Library / interactive-library | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | MyWork / Repeating / interactive-repeating | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | Workspaces / Create / interactive-create | `/MyWork?space=shared` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | Workspaces / Settings / workspace-settings | `/MyWork?space=shared&workspaceId={id}` | CONTROL_UNAVAILABLE: No authorized settings control for selected existing workspace. |
| IT | Workspaces / Create / interactive-create | `/MyWork?space=shared` | NOT_GRANTED: Parent page not available for this existing role. |
| SuperAdmin | Workspaces / Create / interactive-create | `/MyWork` | NOT_GRANTED: Parent page not available for this existing role. |
| IT | EmployeeBiometrics / BulkSync / device-chooser | `/EmployeeBiometrics/BulkSync` | NOT_GRANTED: Existing account lacks the required permission or employee scope. No grants changed. |
| IT | SalarySettings / Detail / interaction-detail | `/SalarySettings` | NOT_GRANTED: Actual parent page is unavailable to this role. |
| IT | AttendanceClosing / History / interaction-history | `/AttendanceClosing` | NOT_GRANTED: Actual parent page is unavailable to this role. |

## 5. Danh mục trang và ảnh

Mỗi hàng nêu vai trò, route trang gốc, trạng thái và ảnh tương ứng. Với modal, route trang gốc được giữ để mô tả đường vào; controller/action và trạng thái chỉ nội dung đang mở. `bottom`, `section`, `board`, `sidebar`, `tab` là vị trí/điều khiển thật, không phải giao diện dựng.

| Vai trò | Trang / trạng thái | Đường dẫn | Ảnh |
|---|---|---|---|
| SuperAdmin | Account/ChangePassword — default | `/Account/ChangePassword` | [desktop](desktop/actor-01-account-changepassword-default-default.png) · [laptop](laptop/actor-01-account-changepassword-default-default.png) · [mobile](mobile/actor-01-account-changepassword-default-default.png) |
| Ẩn danh | Account/ForgotPassword — default | `/Account/ForgotPassword` | [desktop](desktop/anonymous-account-forgotpassword-default-default.png) · [laptop](laptop/anonymous-account-forgotpassword-default-default.png) · [mobile](mobile/anonymous-account-forgotpassword-default-default.png) |
| Ẩn danh | Account/Login — default | `/Account/Login` | [desktop](desktop/anonymous-account-login-default-default.png) · [laptop](laptop/anonymous-account-login-default-default.png) · [mobile](mobile/anonymous-account-login-default-default.png) |
| Ẩn danh | Account/RecoverPassword — default | `/Account/RecoverPassword` | [desktop](desktop/anonymous-account-recoverpassword-default-default.png) · [laptop](laptop/anonymous-account-recoverpassword-default-default.png) · [mobile](mobile/anonymous-account-recoverpassword-default-default.png) |
| Ẩn danh | Account/VerifyPasswordOtp — default | `/Account/VerifyPasswordOtp` | [desktop](desktop/anonymous-account-verifypasswordotp-default-default.png) · [laptop](laptop/anonymous-account-verifypasswordotp-default-default.png) · [mobile](mobile/anonymous-account-verifypasswordotp-default-default.png) |
| SuperAdmin | AccountManagement/Create — default | `/AccountManagement/Create` | [desktop](desktop/actor-01-accountmanagement-create-default-default.png) · [laptop](laptop/actor-01-accountmanagement-create-default-default.png) · [mobile](mobile/actor-01-accountmanagement-create-default-default.png) |
| SuperAdmin | AccountManagement/Create — default-bottom | `/AccountManagement/Create` | [laptop](laptop/actor-01-accountmanagement-create-default-bottom.png) |
| SuperAdmin | AccountManagement/Create — interactive-create | `/AccountManagement` | [desktop](desktop/actor-01-accountmanagement-create-interactive-create-modal.png) · [laptop](laptop/actor-01-accountmanagement-create-interactive-create-modal.png) · [mobile](mobile/actor-01-accountmanagement-create-interactive-create-modal.png) |
| IT | AccountManagement/Create — default | `/AccountManagement/Create` | [desktop](desktop/actor-02-accountmanagement-create-default-default.png) · [laptop](laptop/actor-02-accountmanagement-create-default-default.png) · [mobile](mobile/actor-02-accountmanagement-create-default-default.png) |
| IT | AccountManagement/Create — interactive-create | `/AccountManagement` | [desktop](desktop/actor-02-accountmanagement-create-interactive-create-modal.png) · [laptop](laptop/actor-02-accountmanagement-create-interactive-create-modal.png) · [mobile](mobile/actor-02-accountmanagement-create-interactive-create-modal.png) |
| SuperAdmin | AccountManagement/Details — details | `/AccountManagement/Details?id={id}` | [desktop](desktop/actor-01-accountmanagement-details-details-default.png) · [laptop](laptop/actor-01-accountmanagement-details-details-default.png) · [mobile](mobile/actor-01-accountmanagement-details-details-default.png) |
| SuperAdmin | AccountManagement/Index — default | `/AccountManagement/Index` | [desktop](desktop/actor-01-accountmanagement-index-default-default.png) · [laptop](laptop/actor-01-accountmanagement-index-default-default.png) · [mobile](mobile/actor-01-accountmanagement-index-default-default.png) |
| SuperAdmin | AccountManagement/Index — empty-filter | `/AccountManagement/Index` | [desktop](desktop/actor-01-accountmanagement-index-default-empty-filter.png) · [laptop](laptop/actor-01-accountmanagement-index-default-empty-filter.png) · [mobile](mobile/actor-01-accountmanagement-index-default-empty-filter.png) |
| IT | AccountManagement/Index — default | `/AccountManagement/Index` | [desktop](desktop/actor-02-accountmanagement-index-default-default.png) · [laptop](laptop/actor-02-accountmanagement-index-default-default.png) · [mobile](mobile/actor-02-accountmanagement-index-default-default.png) |
| IT | AccountManagement/Index — empty-filter | `/AccountManagement/Index` | [desktop](desktop/actor-02-accountmanagement-index-default-empty-filter.png) · [laptop](laptop/actor-02-accountmanagement-index-default-empty-filter.png) · [mobile](mobile/actor-02-accountmanagement-index-default-empty-filter.png) |
| SuperAdmin | Admin/Index — default | `/Admin/Index` | [desktop](desktop/actor-01-admin-index-default-default.png) · [laptop](laptop/actor-01-admin-index-default-default.png) · [mobile](mobile/actor-01-admin-index-default-default.png) |
| SuperAdmin | ApprovalInbox/Index — default | `/ApprovalInbox/Index?branchId={id}` | [desktop](desktop/actor-01-approvalinbox-index-default-default.png) · [laptop](laptop/actor-01-approvalinbox-index-default-default.png) · [mobile](mobile/actor-01-approvalinbox-index-default-default.png) |
| SuperAdmin | ApprovalInbox/Index — empty-filter | `/ApprovalInbox/Index?branchId={id}` | [desktop](desktop/actor-01-approvalinbox-index-default-empty-filter.png) · [laptop](laptop/actor-01-approvalinbox-index-default-empty-filter.png) · [mobile](mobile/actor-01-approvalinbox-index-default-empty-filter.png) |
| IT | ApprovalInbox/Index — default | `/ApprovalInbox/Index?branchId={id}` | [desktop](desktop/actor-02-approvalinbox-index-default-default.png) · [laptop](laptop/actor-02-approvalinbox-index-default-default.png) · [mobile](mobile/actor-02-approvalinbox-index-default-default.png) |
| IT | ApprovalInbox/Index — empty-filter | `/ApprovalInbox/Index?branchId={id}` | [desktop](desktop/actor-02-approvalinbox-index-default-empty-filter.png) · [laptop](laptop/actor-02-approvalinbox-index-default-empty-filter.png) · [mobile](mobile/actor-02-approvalinbox-index-default-empty-filter.png) |
| SuperAdmin | Attendance/Device — default | `/Attendance/Device` | [desktop](desktop/actor-01-attendance-device-default-default.png) · [laptop](laptop/actor-01-attendance-device-default-default.png) · [mobile](mobile/actor-01-attendance-device-default-default.png) |
| SuperAdmin | Attendance/Device — existing | `/Attendance/Device?id={id}` | [desktop](desktop/actor-01-attendance-device-existing-default.png) · [laptop](laptop/actor-01-attendance-device-existing-default.png) · [mobile](mobile/actor-01-attendance-device-existing-default.png) |
| IT | Attendance/Device — default | `/Attendance/Device` | [desktop](desktop/actor-02-attendance-device-default-default.png) · [laptop](laptop/actor-02-attendance-device-default-default.png) · [mobile](mobile/actor-02-attendance-device-default-default.png) |
| IT | Attendance/Device — existing | `/Attendance/Device?id={id}` | [desktop](desktop/actor-02-attendance-device-existing-default.png) · [laptop](laptop/actor-02-attendance-device-existing-default.png) · [mobile](mobile/actor-02-attendance-device-existing-default.png) |
| SuperAdmin | Attendance/DeviceDetails — details | `/Attendance/DeviceDetails?id={id}` | [desktop](desktop/actor-01-attendance-devicedetails-details-default.png) · [laptop](laptop/actor-01-attendance-devicedetails-details-default.png) · [mobile](mobile/actor-01-attendance-devicedetails-details-default.png) |
| IT | Attendance/DeviceDetails — details | `/Attendance/DeviceDetails?id={id}` | [desktop](desktop/actor-02-attendance-devicedetails-details-default.png) · [laptop](laptop/actor-02-attendance-devicedetails-details-default.png) · [mobile](mobile/actor-02-attendance-devicedetails-details-default.png) |
| SuperAdmin | Attendance/EventDetails — details | `/Attendance/EventDetails?id={id}` | [desktop](desktop/actor-01-attendance-eventdetails-details-default.png) · [laptop](laptop/actor-01-attendance-eventdetails-details-default.png) · [mobile](mobile/actor-01-attendance-eventdetails-details-default.png) |
| IT | Attendance/EventDetails — details | `/Attendance/EventDetails?id={id}` | [desktop](desktop/actor-02-attendance-eventdetails-details-default.png) · [laptop](laptop/actor-02-attendance-eventdetails-details-default.png) · [mobile](mobile/actor-02-attendance-eventdetails-details-default.png) |
| SuperAdmin | Attendance/Events — default | `/Attendance/Events` | [desktop](desktop/actor-01-attendance-events-default-default.png) · [laptop](laptop/actor-01-attendance-events-default-default.png) · [mobile](mobile/actor-01-attendance-events-default-default.png) |
| IT | Attendance/Events — default | `/Attendance/Events` | [desktop](desktop/actor-02-attendance-events-default-default.png) · [laptop](laptop/actor-02-attendance-events-default-default.png) · [mobile](mobile/actor-02-attendance-events-default-default.png) |
| SuperAdmin | Attendance/Index — default | `/Attendance/Index` | [desktop](desktop/actor-01-attendance-index-default-default.png) · [laptop](laptop/actor-01-attendance-index-default-default.png) · [mobile](mobile/actor-01-attendance-index-default-default.png) |
| SuperAdmin | Attendance/Index — pending-devices | `/Attendance?tab=pending` | [desktop](desktop/actor-01-attendance-index-pending-devices-default.png) · [laptop](laptop/actor-01-attendance-index-pending-devices-default.png) · [mobile](mobile/actor-01-attendance-index-pending-devices-default.png) |
| SuperAdmin | Attendance/Index — unmapped-device | `/Attendance?tab=unmapped` | [desktop](desktop/actor-01-attendance-index-unmapped-device-default.png) · [laptop](laptop/actor-01-attendance-index-unmapped-device-default.png) · [mobile](mobile/actor-01-attendance-index-unmapped-device-default.png) |
| IT | Attendance/Index — default | `/Attendance/Index` | [desktop](desktop/actor-02-attendance-index-default-default.png) · [laptop](laptop/actor-02-attendance-index-default-default.png) · [mobile](mobile/actor-02-attendance-index-default-default.png) |
| IT | Attendance/Index — pending-devices | `/Attendance?tab=pending` | [desktop](desktop/actor-02-attendance-index-pending-devices-default.png) · [laptop](laptop/actor-02-attendance-index-pending-devices-default.png) · [mobile](mobile/actor-02-attendance-index-pending-devices-default.png) |
| IT | Attendance/Index — unmapped-device | `/Attendance?tab=unmapped` | [desktop](desktop/actor-02-attendance-index-unmapped-device-default.png) · [laptop](laptop/actor-02-attendance-index-unmapped-device-default.png) · [mobile](mobile/actor-02-attendance-index-unmapped-device-default.png) |
| SuperAdmin | Attendance/Mapping — default | `/Attendance/Mapping` | [desktop](desktop/actor-01-attendance-mapping-default-default.png) · [laptop](laptop/actor-01-attendance-mapping-default-default.png) · [mobile](mobile/actor-01-attendance-mapping-default-default.png) |
| SuperAdmin | Attendance/Mapping — existing | `/Attendance/Mapping?id={id}` | [desktop](desktop/actor-01-attendance-mapping-existing-default.png) · [laptop](laptop/actor-01-attendance-mapping-existing-default.png) · [mobile](mobile/actor-01-attendance-mapping-existing-default.png) |
| IT | Attendance/Mapping — default | `/Attendance/Mapping` | [desktop](desktop/actor-02-attendance-mapping-default-default.png) · [laptop](laptop/actor-02-attendance-mapping-default-default.png) · [mobile](mobile/actor-02-attendance-mapping-default-default.png) |
| IT | Attendance/Mapping — existing | `/Attendance/Mapping?id={id}` | [desktop](desktop/actor-02-attendance-mapping-existing-default.png) · [laptop](laptop/actor-02-attendance-mapping-existing-default.png) · [mobile](mobile/actor-02-attendance-mapping-existing-default.png) |
| SuperAdmin | Attendance/MappingDetails — details | `/Attendance/MappingDetails?id={id}` | [desktop](desktop/actor-01-attendance-mappingdetails-details-default.png) · [laptop](laptop/actor-01-attendance-mappingdetails-details-default.png) · [mobile](mobile/actor-01-attendance-mappingdetails-details-default.png) |
| IT | Attendance/MappingDetails — details | `/Attendance/MappingDetails?id={id}` | [desktop](desktop/actor-02-attendance-mappingdetails-details-default.png) · [laptop](laptop/actor-02-attendance-mappingdetails-details-default.png) · [mobile](mobile/actor-02-attendance-mappingdetails-details-default.png) |
| SuperAdmin | Attendance/Mappings — default | `/Attendance/Mappings?branchId={id}` | [desktop](desktop/actor-01-attendance-mappings-default-default.png) · [laptop](laptop/actor-01-attendance-mappings-default-default.png) · [mobile](mobile/actor-01-attendance-mappings-default-default.png) |
| SuperAdmin | Attendance/Mappings — empty-filter | `/Attendance/Mappings?branchId={id}` | [desktop](desktop/actor-01-attendance-mappings-default-empty-filter.png) · [laptop](laptop/actor-01-attendance-mappings-default-empty-filter.png) · [mobile](mobile/actor-01-attendance-mappings-default-empty-filter.png) |
| IT | Attendance/Mappings — default | `/Attendance/Mappings?branchId={id}` | [desktop](desktop/actor-02-attendance-mappings-default-default.png) · [laptop](laptop/actor-02-attendance-mappings-default-default.png) · [mobile](mobile/actor-02-attendance-mappings-default-default.png) |
| IT | Attendance/Mappings — empty-filter | `/Attendance/Mappings?branchId={id}` | [desktop](desktop/actor-02-attendance-mappings-default-empty-filter.png) · [laptop](laptop/actor-02-attendance-mappings-default-empty-filter.png) · [mobile](mobile/actor-02-attendance-mappings-default-empty-filter.png) |
| SuperAdmin | AttendanceClosing/History — interaction-history | `/AttendanceClosing` | [desktop](desktop/actor-01-attendanceclosing-history-interaction-history-modal.png) · [laptop](laptop/actor-01-attendanceclosing-history-interaction-history-modal.png) · [mobile](mobile/actor-01-attendanceclosing-history-interaction-history-modal.png) |
| SuperAdmin | AttendanceClosing/Index — closing-grid | `/AttendanceClosing` | [desktop](desktop/actor-01-attendanceclosing-index-closing-grid.png) |
| SuperAdmin | AttendanceClosing/Index — closing-grid | `/AttendanceClosing` | [laptop](laptop/actor-01-attendanceclosing-index-closing-grid.png) |
| SuperAdmin | AttendanceClosing/Index — closing-grid | `/AttendanceClosing` | [mobile](mobile/actor-01-attendanceclosing-index-closing-grid.png) |
| SuperAdmin | AttendanceClosing/Index — default | `/AttendanceClosing/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-attendanceclosing-index-default-default.png) · [laptop](laptop/actor-01-attendanceclosing-index-default-default.png) · [mobile](mobile/actor-01-attendanceclosing-index-default-default.png) |
| SuperAdmin | AttendanceClosing/Index — empty-filter | `/AttendanceClosing/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-attendanceclosing-index-default-empty-filter.png) · [laptop](laptop/actor-01-attendanceclosing-index-default-empty-filter.png) · [mobile](mobile/actor-01-attendanceclosing-index-default-empty-filter.png) |
| IT | AttendanceExplanation/Index — default | `/AttendanceExplanation/Index` | [desktop](desktop/actor-02-attendanceexplanation-index-default-default.png) · [laptop](laptop/actor-02-attendanceexplanation-index-default-default.png) · [mobile](mobile/actor-02-attendanceexplanation-index-default-default.png) |
| SuperAdmin | AttendanceExplanation/Review — default | `/AttendanceExplanation/Review?branchId={id}` | [desktop](desktop/actor-01-attendanceexplanation-review-default-default.png) · [laptop](laptop/actor-01-attendanceexplanation-review-default-default.png) · [mobile](mobile/actor-01-attendanceexplanation-review-default-default.png) |
| IT | AttendanceExplanation/Review — default | `/AttendanceExplanation/Review?branchId={id}` | [desktop](desktop/actor-02-attendanceexplanation-review-default-default.png) · [laptop](laptop/actor-02-attendanceexplanation-review-default-default.png) · [mobile](mobile/actor-02-attendanceexplanation-review-default-default.png) |
| SuperAdmin | AuthorizationV2/Account — default | `/AuthorizationV2/Account?id={id}` | [desktop](desktop/actor-01-authorizationv2-account-default-default.png) · [laptop](laptop/actor-01-authorizationv2-account-default-default.png) · [mobile](mobile/actor-01-authorizationv2-account-default-default.png) |
| SuperAdmin | AuthorizationV2/Account — default-bottom | `/AuthorizationV2/Account?id={id}` | [desktop](desktop/actor-01-authorizationv2-account-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Account — default-bottom | `/AuthorizationV2/Account?id={id}` | [laptop](laptop/actor-01-authorizationv2-account-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Account — default-bottom | `/AuthorizationV2/Account?id={id}` | [mobile](mobile/actor-01-authorizationv2-account-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Accounts — default | `/AuthorizationV2/Accounts` | [desktop](desktop/actor-01-authorizationv2-accounts-default-default.png) · [laptop](laptop/actor-01-authorizationv2-accounts-default-default.png) · [mobile](mobile/actor-01-authorizationv2-accounts-default-default.png) |
| SuperAdmin | AuthorizationV2/CreateRole — default | `/AuthorizationV2/CreateRole` | [desktop](desktop/actor-01-authorizationv2-createrole-default-default.png) · [laptop](laptop/actor-01-authorizationv2-createrole-default-default.png) · [mobile](mobile/actor-01-authorizationv2-createrole-default-default.png) |
| SuperAdmin | AuthorizationV2/Defaults — default | `/AuthorizationV2/Defaults` | [desktop](desktop/actor-01-authorizationv2-defaults-default-default.png) · [laptop](laptop/actor-01-authorizationv2-defaults-default-default.png) · [mobile](mobile/actor-01-authorizationv2-defaults-default-default.png) |
| SuperAdmin | AuthorizationV2/Defaults — default-bottom | `/AuthorizationV2/Defaults` | [desktop](desktop/actor-01-authorizationv2-defaults-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Defaults — default-bottom | `/AuthorizationV2/Defaults` | [laptop](laptop/actor-01-authorizationv2-defaults-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Defaults — default-bottom | `/AuthorizationV2/Defaults` | [mobile](mobile/actor-01-authorizationv2-defaults-default-bottom.png) |
| SuperAdmin | AuthorizationV2/EditRole — default | `/AuthorizationV2/EditRole?id={id}` | [desktop](desktop/actor-01-authorizationv2-editrole-default-default.png) · [laptop](laptop/actor-01-authorizationv2-editrole-default-default.png) · [mobile](mobile/actor-01-authorizationv2-editrole-default-default.png) |
| SuperAdmin | AuthorizationV2/Index — default | `/AuthorizationV2` | [desktop](desktop/actor-01-authorizationv2-index-default-default.png) · [laptop](laptop/actor-01-authorizationv2-index-default-default.png) · [mobile](mobile/actor-01-authorizationv2-index-default-default.png) |
| SuperAdmin | AuthorizationV2/Preview — default | `/AuthorizationV2/Preview?id={id}` | [desktop](desktop/actor-01-authorizationv2-preview-default-default.png) · [laptop](laptop/actor-01-authorizationv2-preview-default-default.png) · [mobile](mobile/actor-01-authorizationv2-preview-default-default.png) |
| SuperAdmin | AuthorizationV2/Role — default | `/AuthorizationV2/Role?id={id}` | [desktop](desktop/actor-01-authorizationv2-role-default-default.png) · [laptop](laptop/actor-01-authorizationv2-role-default-default.png) · [mobile](mobile/actor-01-authorizationv2-role-default-default.png) |
| SuperAdmin | AuthorizationV2/Role — default-bottom | `/AuthorizationV2/Role?id={id}` | [desktop](desktop/actor-01-authorizationv2-role-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Role — default-bottom | `/AuthorizationV2/Role?id={id}` | [laptop](laptop/actor-01-authorizationv2-role-default-bottom.png) |
| SuperAdmin | AuthorizationV2/Role — default-bottom | `/AuthorizationV2/Role?id={id}` | [mobile](mobile/actor-01-authorizationv2-role-default-bottom.png) |
| SuperAdmin | AuthorizationV2/RoleDetails — default | `/AuthorizationV2/RoleDetails?id={id}` | [desktop](desktop/actor-01-authorizationv2-roledetails-default-default.png) · [laptop](laptop/actor-01-authorizationv2-roledetails-default-default.png) · [mobile](mobile/actor-01-authorizationv2-roledetails-default-default.png) |
| SuperAdmin | AuthorizationV2/Roles — default | `/AuthorizationV2/Roles` | [desktop](desktop/actor-01-authorizationv2-roles-default-default.png) · [laptop](laptop/actor-01-authorizationv2-roles-default-default.png) · [mobile](mobile/actor-01-authorizationv2-roles-default-default.png) |
| SuperAdmin | AuthorizationV2/Sidebar — default | `/AuthorizationV2/Sidebar?id={id}` | [desktop](desktop/actor-01-authorizationv2-sidebar-default-default.png) · [laptop](laptop/actor-01-authorizationv2-sidebar-default-default.png) · [mobile](mobile/actor-01-authorizationv2-sidebar-default-default.png) |
| SuperAdmin | Branch/Create — default | `/Branch/Create` | [desktop](desktop/actor-01-branch-create-default-default.png) · [laptop](laptop/actor-01-branch-create-default-default.png) · [mobile](mobile/actor-01-branch-create-default-default.png) |
| SuperAdmin | Branch/Create — default-bottom | `/Branch/Create` | [mobile](mobile/actor-01-branch-create-default-bottom.png) |
| SuperAdmin | Branch/Create — interactive-create | `/Branch` | [desktop](desktop/actor-01-branch-create-interactive-create-modal.png) · [laptop](laptop/actor-01-branch-create-interactive-create-modal.png) · [mobile](mobile/actor-01-branch-create-interactive-create-modal.png) |
| IT | Branch/Create — default | `/Branch/Create` | [desktop](desktop/actor-02-branch-create-default-default.png) · [laptop](laptop/actor-02-branch-create-default-default.png) · [mobile](mobile/actor-02-branch-create-default-default.png) |
| IT | Branch/Create — default-bottom | `/Branch/Create` | [mobile](mobile/actor-02-branch-create-default-bottom.png) |
| IT | Branch/Create — interactive-create | `/Branch` | [desktop](desktop/actor-02-branch-create-interactive-create-modal.png) · [laptop](laptop/actor-02-branch-create-interactive-create-modal.png) · [mobile](mobile/actor-02-branch-create-interactive-create-modal.png) |
| SuperAdmin | Branch/Details — details | `/Branch/Details?id={id}` | [desktop](desktop/actor-01-branch-details-details-default.png) · [laptop](laptop/actor-01-branch-details-details-default.png) · [mobile](mobile/actor-01-branch-details-details-default.png) |
| IT | Branch/Details — details | `/Branch/Details?id={id}` | [desktop](desktop/actor-02-branch-details-details-default.png) · [laptop](laptop/actor-02-branch-details-details-default.png) · [mobile](mobile/actor-02-branch-details-details-default.png) |
| SuperAdmin | Branch/Edit — existing | `/Branch/Edit?id={id}` | [desktop](desktop/actor-01-branch-edit-existing-default.png) · [laptop](laptop/actor-01-branch-edit-existing-default.png) · [mobile](mobile/actor-01-branch-edit-existing-default.png) |
| SuperAdmin | Branch/Edit — existing-bottom | `/Branch/Edit?id={id}` | [mobile](mobile/actor-01-branch-edit-existing-bottom.png) |
| SuperAdmin | Branch/Edit — interactive-edit | `/Branch` | [desktop](desktop/actor-01-branch-edit-interactive-edit-modal.png) · [laptop](laptop/actor-01-branch-edit-interactive-edit-modal.png) · [mobile](mobile/actor-01-branch-edit-interactive-edit-modal.png) |
| IT | Branch/Edit — existing | `/Branch/Edit?id={id}` | [desktop](desktop/actor-02-branch-edit-existing-default.png) · [laptop](laptop/actor-02-branch-edit-existing-default.png) · [mobile](mobile/actor-02-branch-edit-existing-default.png) |
| IT | Branch/Edit — existing-bottom | `/Branch/Edit?id={id}` | [mobile](mobile/actor-02-branch-edit-existing-bottom.png) |
| IT | Branch/Edit — interactive-edit | `/Branch` | [desktop](desktop/actor-02-branch-edit-interactive-edit-modal.png) · [laptop](laptop/actor-02-branch-edit-interactive-edit-modal.png) · [mobile](mobile/actor-02-branch-edit-interactive-edit-modal.png) |
| SuperAdmin | Branch/Index — default | `/Branch/Index` | [desktop](desktop/actor-01-branch-index-default-default.png) · [laptop](laptop/actor-01-branch-index-default-default.png) · [mobile](mobile/actor-01-branch-index-default-default.png) |
| SuperAdmin | Branch/Index — empty-filter | `/Branch/Index` | [desktop](desktop/actor-01-branch-index-default-empty-filter.png) · [laptop](laptop/actor-01-branch-index-default-empty-filter.png) · [mobile](mobile/actor-01-branch-index-default-empty-filter.png) |
| IT | Branch/Index — default | `/Branch/Index` | [desktop](desktop/actor-02-branch-index-default-default.png) · [laptop](laptop/actor-02-branch-index-default-default.png) · [mobile](mobile/actor-02-branch-index-default-default.png) |
| IT | Branch/Index — empty-filter | `/Branch/Index` | [desktop](desktop/actor-02-branch-index-default-empty-filter.png) · [laptop](laptop/actor-02-branch-index-default-empty-filter.png) · [mobile](mobile/actor-02-branch-index-default-empty-filter.png) |
| Ẩn danh | CandidateApplicants/ApplicationSubmitted — default | `/tuyen-dung/da-gui` | [desktop](desktop/anonymous-candidateapplicants-applicationsubmitted-default-default.png) · [laptop](laptop/anonymous-candidateapplicants-applicationsubmitted-default-default.png) · [mobile](mobile/anonymous-candidateapplicants-applicationsubmitted-default-default.png) |
| Ẩn danh | CandidateApplicants/Apply — default | `/tuyen-dung` | [desktop](desktop/anonymous-candidateapplicants-apply-default-default.png) · [laptop](laptop/anonymous-candidateapplicants-apply-default-default.png) · [mobile](mobile/anonymous-candidateapplicants-apply-default-default.png) |
| SuperAdmin | CandidateApplicants/Create — default | `/CandidateApplicants/Create` | [desktop](desktop/actor-01-candidateapplicants-create-default-default.png) · [laptop](laptop/actor-01-candidateapplicants-create-default-default.png) · [mobile](mobile/actor-01-candidateapplicants-create-default-default.png) |
| SuperAdmin | CandidateApplicants/Create — default-bottom | `/CandidateApplicants/Create` | [laptop](laptop/actor-01-candidateapplicants-create-default-bottom.png) |
| SuperAdmin | CandidateApplicants/Create — default-bottom | `/CandidateApplicants/Create` | [mobile](mobile/actor-01-candidateapplicants-create-default-bottom.png) |
| SuperAdmin | CandidateApplicants/Create — interactive-create | `/CandidateApplicants` | [desktop](desktop/actor-01-candidateapplicants-create-interactive-create-modal.png) · [laptop](laptop/actor-01-candidateapplicants-create-interactive-create-modal.png) · [mobile](mobile/actor-01-candidateapplicants-create-interactive-create-modal.png) |
| SuperAdmin | CandidateApplicants/Create — interactive-create-tab-candidate-documents-tab | `/CandidateApplicants` | [desktop](desktop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) |
| SuperAdmin | CandidateApplicants/Create — interactive-create-tab-candidate-education-tab | `/CandidateApplicants` | [desktop](desktop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) |
| SuperAdmin | CandidateApplicants/Create — interactive-create-tab-candidate-general-tab | `/CandidateApplicants` | [desktop](desktop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) |
| SuperAdmin | CandidateApplicants/Create — interactive-create-tab-candidate-personal-tab | `/CandidateApplicants` | [desktop](desktop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) |
| SuperAdmin | CandidateApplicants/Create — tab-candidate-documents-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-01-candidateapplicants-create-default-tab-candidate-documents-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-default-tab-candidate-documents-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-default-tab-candidate-documents-tab.png) |
| SuperAdmin | CandidateApplicants/Create — tab-candidate-education-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-01-candidateapplicants-create-default-tab-candidate-education-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-default-tab-candidate-education-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-default-tab-candidate-education-tab.png) |
| SuperAdmin | CandidateApplicants/Create — tab-candidate-general-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-01-candidateapplicants-create-default-tab-candidate-general-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-default-tab-candidate-general-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-default-tab-candidate-general-tab.png) |
| SuperAdmin | CandidateApplicants/Create — tab-candidate-personal-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-01-candidateapplicants-create-default-tab-candidate-personal-tab.png) · [laptop](laptop/actor-01-candidateapplicants-create-default-tab-candidate-personal-tab.png) · [mobile](mobile/actor-01-candidateapplicants-create-default-tab-candidate-personal-tab.png) |
| IT | CandidateApplicants/Create — default | `/CandidateApplicants/Create` | [desktop](desktop/actor-02-candidateapplicants-create-default-default.png) · [laptop](laptop/actor-02-candidateapplicants-create-default-default.png) · [mobile](mobile/actor-02-candidateapplicants-create-default-default.png) |
| IT | CandidateApplicants/Create — default-bottom | `/CandidateApplicants/Create` | [laptop](laptop/actor-02-candidateapplicants-create-default-bottom.png) |
| IT | CandidateApplicants/Create — default-bottom | `/CandidateApplicants/Create` | [mobile](mobile/actor-02-candidateapplicants-create-default-bottom.png) |
| IT | CandidateApplicants/Create — interactive-create | `/CandidateApplicants` | [desktop](desktop/actor-02-candidateapplicants-create-interactive-create-modal.png) · [laptop](laptop/actor-02-candidateapplicants-create-interactive-create-modal.png) · [mobile](mobile/actor-02-candidateapplicants-create-interactive-create-modal.png) |
| IT | CandidateApplicants/Create — interactive-create-tab-candidate-documents-tab | `/CandidateApplicants` | [desktop](desktop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-documents-tab.png) |
| IT | CandidateApplicants/Create — interactive-create-tab-candidate-education-tab | `/CandidateApplicants` | [desktop](desktop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-education-tab.png) |
| IT | CandidateApplicants/Create — interactive-create-tab-candidate-general-tab | `/CandidateApplicants` | [desktop](desktop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-general-tab.png) |
| IT | CandidateApplicants/Create — interactive-create-tab-candidate-personal-tab | `/CandidateApplicants` | [desktop](desktop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-interactive-create-modal-tab-candidate-personal-tab.png) |
| IT | CandidateApplicants/Create — tab-candidate-documents-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-02-candidateapplicants-create-default-tab-candidate-documents-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-default-tab-candidate-documents-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-default-tab-candidate-documents-tab.png) |
| IT | CandidateApplicants/Create — tab-candidate-education-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-02-candidateapplicants-create-default-tab-candidate-education-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-default-tab-candidate-education-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-default-tab-candidate-education-tab.png) |
| IT | CandidateApplicants/Create — tab-candidate-general-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-02-candidateapplicants-create-default-tab-candidate-general-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-default-tab-candidate-general-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-default-tab-candidate-general-tab.png) |
| IT | CandidateApplicants/Create — tab-candidate-personal-tab | `/CandidateApplicants/Create` | [desktop](desktop/actor-02-candidateapplicants-create-default-tab-candidate-personal-tab.png) · [laptop](laptop/actor-02-candidateapplicants-create-default-tab-candidate-personal-tab.png) · [mobile](mobile/actor-02-candidateapplicants-create-default-tab-candidate-personal-tab.png) |
| SuperAdmin | CandidateApplicants/Index — default | `/CandidateApplicants/Index?branchId={id}` | [desktop](desktop/actor-01-candidateapplicants-index-default-default.png) · [laptop](laptop/actor-01-candidateapplicants-index-default-default.png) · [mobile](mobile/actor-01-candidateapplicants-index-default-default.png) |
| SuperAdmin | CandidateApplicants/Index — empty-filter | `/CandidateApplicants/Index?branchId={id}` | [desktop](desktop/actor-01-candidateapplicants-index-default-empty-filter.png) · [laptop](laptop/actor-01-candidateapplicants-index-default-empty-filter.png) · [mobile](mobile/actor-01-candidateapplicants-index-default-empty-filter.png) |
| IT | CandidateApplicants/Index — default | `/CandidateApplicants/Index?branchId={id}` | [desktop](desktop/actor-02-candidateapplicants-index-default-default.png) · [laptop](laptop/actor-02-candidateapplicants-index-default-default.png) · [mobile](mobile/actor-02-candidateapplicants-index-default-default.png) |
| IT | CandidateApplicants/Index — empty-filter | `/CandidateApplicants/Index?branchId={id}` | [desktop](desktop/actor-02-candidateapplicants-index-default-empty-filter.png) · [laptop](laptop/actor-02-candidateapplicants-index-default-empty-filter.png) · [mobile](mobile/actor-02-candidateapplicants-index-default-empty-filter.png) |
| SuperAdmin | CompanyHolidays/Edit — default | `/CompanyHolidays/Edit` | [desktop](desktop/actor-01-companyholidays-edit-default-default.png) · [laptop](laptop/actor-01-companyholidays-edit-default-default.png) · [mobile](mobile/actor-01-companyholidays-edit-default-default.png) |
| IT | CompanyHolidays/Edit — default | `/CompanyHolidays/Edit` | [desktop](desktop/actor-02-companyholidays-edit-default-default.png) · [laptop](laptop/actor-02-companyholidays-edit-default-default.png) · [mobile](mobile/actor-02-companyholidays-edit-default-default.png) |
| SuperAdmin | CompanyHolidays/Index — default | `/CompanyHolidays/Index?year=2026` | [desktop](desktop/actor-01-companyholidays-index-default-default.png) · [laptop](laptop/actor-01-companyholidays-index-default-default.png) · [mobile](mobile/actor-01-companyholidays-index-default-default.png) |
| IT | CompanyHolidays/Index — default | `/CompanyHolidays/Index?year=2026` | [desktop](desktop/actor-02-companyholidays-index-default-default.png) · [laptop](laptop/actor-02-companyholidays-index-default-default.png) · [mobile](mobile/actor-02-companyholidays-index-default-default.png) |
| SuperAdmin | ContractType/Create — default | `/ContractType/Create` | [desktop](desktop/actor-01-contracttype-create-default-default.png) · [laptop](laptop/actor-01-contracttype-create-default-default.png) · [mobile](mobile/actor-01-contracttype-create-default-default.png) |
| IT | ContractType/Create — default | `/ContractType/Create` | [desktop](desktop/actor-02-contracttype-create-default-default.png) · [laptop](laptop/actor-02-contracttype-create-default-default.png) · [mobile](mobile/actor-02-contracttype-create-default-default.png) |
| SuperAdmin | ContractType/Index — default | `/ContractType/Index` | [desktop](desktop/actor-01-contracttype-index-default-default.png) · [laptop](laptop/actor-01-contracttype-index-default-default.png) · [mobile](mobile/actor-01-contracttype-index-default-default.png) |
| SuperAdmin | ContractType/Index — empty-filter | `/ContractType/Index` | [desktop](desktop/actor-01-contracttype-index-default-empty-filter.png) · [laptop](laptop/actor-01-contracttype-index-default-empty-filter.png) · [mobile](mobile/actor-01-contracttype-index-default-empty-filter.png) |
| IT | ContractType/Index — default | `/ContractType/Index` | [desktop](desktop/actor-02-contracttype-index-default-default.png) · [laptop](laptop/actor-02-contracttype-index-default-default.png) · [mobile](mobile/actor-02-contracttype-index-default-default.png) |
| IT | ContractType/Index — empty-filter | `/ContractType/Index` | [desktop](desktop/actor-02-contracttype-index-default-empty-filter.png) · [laptop](laptop/actor-02-contracttype-index-default-empty-filter.png) · [mobile](mobile/actor-02-contracttype-index-default-empty-filter.png) |
| SuperAdmin | Department/Create — default | `/Department/Create` | [desktop](desktop/actor-01-department-create-default-default.png) · [laptop](laptop/actor-01-department-create-default-default.png) · [mobile](mobile/actor-01-department-create-default-default.png) |
| IT | Department/Create — default | `/Department/Create` | [desktop](desktop/actor-02-department-create-default-default.png) · [laptop](laptop/actor-02-department-create-default-default.png) · [mobile](mobile/actor-02-department-create-default-default.png) |
| SuperAdmin | Department/Index — default | `/Department/Index` | [desktop](desktop/actor-01-department-index-default-default.png) · [laptop](laptop/actor-01-department-index-default-default.png) · [mobile](mobile/actor-01-department-index-default-default.png) |
| SuperAdmin | Department/Index — empty-filter | `/Department/Index` | [desktop](desktop/actor-01-department-index-default-empty-filter.png) · [laptop](laptop/actor-01-department-index-default-empty-filter.png) · [mobile](mobile/actor-01-department-index-default-empty-filter.png) |
| IT | Department/Index — default | `/Department/Index` | [desktop](desktop/actor-02-department-index-default-default.png) · [laptop](laptop/actor-02-department-index-default-default.png) · [mobile](mobile/actor-02-department-index-default-default.png) |
| IT | Department/Index — empty-filter | `/Department/Index` | [desktop](desktop/actor-02-department-index-default-empty-filter.png) · [laptop](laptop/actor-02-department-index-default-empty-filter.png) · [mobile](mobile/actor-02-department-index-default-empty-filter.png) |
| SuperAdmin | Employee/Create — default | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-default.png) · [laptop](laptop/actor-01-employee-create-default-default.png) · [mobile](mobile/actor-01-employee-create-default-default.png) |
| SuperAdmin | Employee/Create — default-bottom | `/Employee/Create` | [laptop](laptop/actor-01-employee-create-default-bottom.png) |
| SuperAdmin | Employee/Create — default-bottom | `/Employee/Create` | [mobile](mobile/actor-01-employee-create-default-bottom.png) |
| SuperAdmin | Employee/Create — interactive-create | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-bank-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-bank-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-bank-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-bank-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-documents-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-documents-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-documents-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-documents-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-education-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-education-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-education-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-education-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-emergency-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-emergency-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-emergency-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-emergency-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-employee-files-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-employee-files-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-employee-files-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-employee-files-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-social-insurance-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-social-insurance-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-social-insurance-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-social-insurance-tab.png) |
| SuperAdmin | Employee/Create — interactive-create-tab-work-tab | `/Employee` | [desktop](desktop/actor-01-employee-create-interactive-create-modal-tab-work-tab.png) · [laptop](laptop/actor-01-employee-create-interactive-create-modal-tab-work-tab.png) · [mobile](mobile/actor-01-employee-create-interactive-create-modal-tab-work-tab.png) |
| SuperAdmin | Employee/Create — tab-bank-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-bank-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-bank-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-bank-tab.png) |
| SuperAdmin | Employee/Create — tab-documents-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-documents-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-documents-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-documents-tab.png) |
| SuperAdmin | Employee/Create — tab-education-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-education-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-education-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-education-tab.png) |
| SuperAdmin | Employee/Create — tab-emergency-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-emergency-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-emergency-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-emergency-tab.png) |
| SuperAdmin | Employee/Create — tab-employee-files-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-employee-files-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-employee-files-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-employee-files-tab.png) |
| SuperAdmin | Employee/Create — tab-social-insurance-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-social-insurance-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-social-insurance-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-social-insurance-tab.png) |
| SuperAdmin | Employee/Create — tab-work-tab | `/Employee/Create` | [desktop](desktop/actor-01-employee-create-default-tab-work-tab.png) · [laptop](laptop/actor-01-employee-create-default-tab-work-tab.png) · [mobile](mobile/actor-01-employee-create-default-tab-work-tab.png) |
| IT | Employee/Create — default | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-default.png) · [laptop](laptop/actor-02-employee-create-default-default.png) · [mobile](mobile/actor-02-employee-create-default-default.png) |
| IT | Employee/Create — default-bottom | `/Employee/Create` | [laptop](laptop/actor-02-employee-create-default-bottom.png) |
| IT | Employee/Create — default-bottom | `/Employee/Create` | [mobile](mobile/actor-02-employee-create-default-bottom.png) |
| IT | Employee/Create — interactive-create | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal.png) |
| IT | Employee/Create — interactive-create-tab-bank-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-bank-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-bank-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-bank-tab.png) |
| IT | Employee/Create — interactive-create-tab-documents-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-documents-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-documents-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-documents-tab.png) |
| IT | Employee/Create — interactive-create-tab-education-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-education-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-education-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-education-tab.png) |
| IT | Employee/Create — interactive-create-tab-emergency-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-emergency-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-emergency-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-emergency-tab.png) |
| IT | Employee/Create — interactive-create-tab-employee-files-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-employee-files-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-employee-files-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-employee-files-tab.png) |
| IT | Employee/Create — interactive-create-tab-social-insurance-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-social-insurance-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-social-insurance-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-social-insurance-tab.png) |
| IT | Employee/Create — interactive-create-tab-work-tab | `/Employee` | [desktop](desktop/actor-02-employee-create-interactive-create-modal-tab-work-tab.png) · [laptop](laptop/actor-02-employee-create-interactive-create-modal-tab-work-tab.png) · [mobile](mobile/actor-02-employee-create-interactive-create-modal-tab-work-tab.png) |
| IT | Employee/Create — tab-bank-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-bank-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-bank-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-bank-tab.png) |
| IT | Employee/Create — tab-documents-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-documents-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-documents-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-documents-tab.png) |
| IT | Employee/Create — tab-education-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-education-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-education-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-education-tab.png) |
| IT | Employee/Create — tab-emergency-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-emergency-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-emergency-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-emergency-tab.png) |
| IT | Employee/Create — tab-employee-files-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-employee-files-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-employee-files-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-employee-files-tab.png) |
| IT | Employee/Create — tab-social-insurance-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-social-insurance-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-social-insurance-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-social-insurance-tab.png) |
| IT | Employee/Create — tab-work-tab | `/Employee/Create` | [desktop](desktop/actor-02-employee-create-default-tab-work-tab.png) · [laptop](laptop/actor-02-employee-create-default-tab-work-tab.png) · [mobile](mobile/actor-02-employee-create-default-tab-work-tab.png) |
| SuperAdmin | Employee/Details — biometric-registration | `/Employee/Details/{id}?tab=biometrics` | [desktop](desktop/actor-01-employee-details-biometric-registration-default.png) · [laptop](laptop/actor-01-employee-details-biometric-registration-default.png) · [mobile](mobile/actor-01-employee-details-biometric-registration-default.png) |
| SuperAdmin | Employee/Details — default | `/Employee/Details?id={id}` | [desktop](desktop/actor-01-employee-details-default-default.png) · [laptop](laptop/actor-01-employee-details-default-default.png) · [mobile](mobile/actor-01-employee-details-default-default.png) |
| SuperAdmin | Employee/Details — interactive-details | `/Employee` | [desktop](desktop/actor-01-employee-details-interactive-details-modal.png) · [laptop](laptop/actor-01-employee-details-interactive-details-modal.png) · [mobile](mobile/actor-01-employee-details-interactive-details-modal.png) |
| IT | Employee/Details — biometric-registration | `/Employee/Details/{id}?tab=biometrics` | [desktop](desktop/actor-02-employee-details-biometric-registration-default.png) · [laptop](laptop/actor-02-employee-details-biometric-registration-default.png) · [mobile](mobile/actor-02-employee-details-biometric-registration-default.png) |
| IT | Employee/Details — default | `/Employee/Details?id={id}` | [desktop](desktop/actor-02-employee-details-default-default.png) · [laptop](laptop/actor-02-employee-details-default-default.png) · [mobile](mobile/actor-02-employee-details-default-default.png) |
| IT | Employee/Details — interactive-details | `/Employee` | [desktop](desktop/actor-02-employee-details-interactive-details-modal.png) · [laptop](laptop/actor-02-employee-details-interactive-details-modal.png) · [mobile](mobile/actor-02-employee-details-interactive-details-modal.png) |
| SuperAdmin | Employee/Edit — existing | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-default.png) · [laptop](laptop/actor-01-employee-edit-existing-default.png) · [mobile](mobile/actor-01-employee-edit-existing-default.png) |
| SuperAdmin | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-bottom.png) |
| SuperAdmin | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [laptop](laptop/actor-01-employee-edit-existing-bottom.png) |
| SuperAdmin | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [mobile](mobile/actor-01-employee-edit-existing-bottom.png) |
| SuperAdmin | Employee/Edit — interactive-edit | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-bank-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-bank-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-bank-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-bank-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-documents-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-documents-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-documents-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-documents-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-education-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-education-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-education-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-education-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-emergency-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-emergency-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-emergency-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-emergency-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-employee-documents-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-social-insurance-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) |
| SuperAdmin | Employee/Edit — interactive-edit-tab-work-tab | `/Employee` | [desktop](desktop/actor-01-employee-edit-interactive-edit-modal-tab-work-tab.png) · [laptop](laptop/actor-01-employee-edit-interactive-edit-modal-tab-work-tab.png) · [mobile](mobile/actor-01-employee-edit-interactive-edit-modal-tab-work-tab.png) |
| SuperAdmin | Employee/Edit — tab-bank-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-bank-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-bank-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-bank-tab.png) |
| SuperAdmin | Employee/Edit — tab-documents-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-documents-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-documents-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-documents-tab.png) |
| SuperAdmin | Employee/Edit — tab-education-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-education-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-education-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-education-tab.png) |
| SuperAdmin | Employee/Edit — tab-emergency-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-emergency-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-emergency-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-emergency-tab.png) |
| SuperAdmin | Employee/Edit — tab-employee-documents-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-employee-documents-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-employee-documents-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-employee-documents-tab.png) |
| SuperAdmin | Employee/Edit — tab-social-insurance-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-social-insurance-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-social-insurance-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-social-insurance-tab.png) |
| SuperAdmin | Employee/Edit — tab-work-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-01-employee-edit-existing-tab-work-tab.png) · [laptop](laptop/actor-01-employee-edit-existing-tab-work-tab.png) · [mobile](mobile/actor-01-employee-edit-existing-tab-work-tab.png) |
| IT | Employee/Edit — existing | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-default.png) · [laptop](laptop/actor-02-employee-edit-existing-default.png) · [mobile](mobile/actor-02-employee-edit-existing-default.png) |
| IT | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-bottom.png) |
| IT | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [laptop](laptop/actor-02-employee-edit-existing-bottom.png) |
| IT | Employee/Edit — existing-bottom | `/Employee/Edit?id={id}` | [mobile](mobile/actor-02-employee-edit-existing-bottom.png) |
| IT | Employee/Edit — interactive-edit | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal.png) |
| IT | Employee/Edit — interactive-edit-tab-bank-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-bank-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-bank-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-bank-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-documents-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-documents-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-documents-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-documents-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-education-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-education-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-education-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-education-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-emergency-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-emergency-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-emergency-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-emergency-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-employee-documents-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-employee-documents-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-social-insurance-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-social-insurance-tab.png) |
| IT | Employee/Edit — interactive-edit-tab-work-tab | `/Employee` | [desktop](desktop/actor-02-employee-edit-interactive-edit-modal-tab-work-tab.png) · [laptop](laptop/actor-02-employee-edit-interactive-edit-modal-tab-work-tab.png) · [mobile](mobile/actor-02-employee-edit-interactive-edit-modal-tab-work-tab.png) |
| IT | Employee/Edit — tab-bank-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-bank-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-bank-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-bank-tab.png) |
| IT | Employee/Edit — tab-documents-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-documents-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-documents-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-documents-tab.png) |
| IT | Employee/Edit — tab-education-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-education-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-education-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-education-tab.png) |
| IT | Employee/Edit — tab-emergency-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-emergency-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-emergency-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-emergency-tab.png) |
| IT | Employee/Edit — tab-employee-documents-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-employee-documents-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-employee-documents-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-employee-documents-tab.png) |
| IT | Employee/Edit — tab-social-insurance-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-social-insurance-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-social-insurance-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-social-insurance-tab.png) |
| IT | Employee/Edit — tab-work-tab | `/Employee/Edit?id={id}` | [desktop](desktop/actor-02-employee-edit-existing-tab-work-tab.png) · [laptop](laptop/actor-02-employee-edit-existing-tab-work-tab.png) · [mobile](mobile/actor-02-employee-edit-existing-tab-work-tab.png) |
| SuperAdmin | Employee/Index — default | `/Employee/Index?branchId={id}` | [desktop](desktop/actor-01-employee-index-default-default.png) · [laptop](laptop/actor-01-employee-index-default-default.png) · [mobile](mobile/actor-01-employee-index-default-default.png) |
| SuperAdmin | Employee/Index — empty-filter | `/Employee/Index?branchId={id}` | [desktop](desktop/actor-01-employee-index-default-empty-filter.png) · [laptop](laptop/actor-01-employee-index-default-empty-filter.png) · [mobile](mobile/actor-01-employee-index-default-empty-filter.png) |
| IT | Employee/Index — default | `/Employee/Index?branchId={id}` | [desktop](desktop/actor-02-employee-index-default-default.png) · [laptop](laptop/actor-02-employee-index-default-default.png) · [mobile](mobile/actor-02-employee-index-default-default.png) |
| IT | Employee/Index — empty-filter | `/Employee/Index?branchId={id}` | [desktop](desktop/actor-02-employee-index-default-empty-filter.png) · [laptop](laptop/actor-02-employee-index-default-empty-filter.png) · [mobile](mobile/actor-02-employee-index-default-empty-filter.png) |
| SuperAdmin | Employee/Probation — default | `/Employee/Probation?branchId={id}` | [desktop](desktop/actor-01-employee-probation-default-default.png) · [laptop](laptop/actor-01-employee-probation-default-default.png) · [mobile](mobile/actor-01-employee-probation-default-default.png) |
| SuperAdmin | Employee/Probation — empty-filter | `/Employee/Probation?branchId={id}` | [desktop](desktop/actor-01-employee-probation-default-empty-filter.png) · [laptop](laptop/actor-01-employee-probation-default-empty-filter.png) · [mobile](mobile/actor-01-employee-probation-default-empty-filter.png) |
| IT | Employee/Probation — default | `/Employee/Probation?branchId={id}` | [desktop](desktop/actor-02-employee-probation-default-default.png) · [laptop](laptop/actor-02-employee-probation-default-default.png) · [mobile](mobile/actor-02-employee-probation-default-default.png) |
| IT | Employee/Probation — empty-filter | `/Employee/Probation?branchId={id}` | [desktop](desktop/actor-02-employee-probation-default-empty-filter.png) · [laptop](laptop/actor-02-employee-probation-default-empty-filter.png) · [mobile](mobile/actor-02-employee-probation-default-empty-filter.png) |
| SuperAdmin | EmployeeAddress/Index — default | `/EmployeeAddress/Index?branchId={id}` | [desktop](desktop/actor-01-employeeaddress-index-default-default.png) · [laptop](laptop/actor-01-employeeaddress-index-default-default.png) · [mobile](mobile/actor-01-employeeaddress-index-default-default.png) |
| IT | EmployeeAddress/Index — default | `/EmployeeAddress/Index?branchId={id}` | [desktop](desktop/actor-02-employeeaddress-index-default-default.png) · [laptop](laptop/actor-02-employeeaddress-index-default-default.png) · [mobile](mobile/actor-02-employeeaddress-index-default-default.png) |
| SuperAdmin | EmployeeBiometrics/BulkSync — default | `/EmployeeBiometrics/BulkSync?deviceId={id}` | [desktop](desktop/actor-01-employeebiometrics-bulksync-default-default.png) · [laptop](laptop/actor-01-employeebiometrics-bulksync-default-default.png) · [mobile](mobile/actor-01-employeebiometrics-bulksync-default-default.png) |
| SuperAdmin | EmployeeBiometrics/BulkSync — device-chooser | `/EmployeeBiometrics/BulkSync` | [desktop](desktop/actor-01-employeebiometrics-bulksync-device-chooser-default.png) · [laptop](laptop/actor-01-employeebiometrics-bulksync-device-chooser-default.png) · [mobile](mobile/actor-01-employeebiometrics-bulksync-device-chooser-default.png) |
| SuperAdmin | EmployeeBiometrics/Import — default | `/EmployeeBiometrics/Import?employeeId={id}&deviceId={id}` | [desktop](desktop/actor-01-employeebiometrics-import-default-default.png) · [laptop](laptop/actor-01-employeebiometrics-import-default-default.png) · [mobile](mobile/actor-01-employeebiometrics-import-default-default.png) |
| SuperAdmin | EmployeeChangeRequests/Index — default | `/EmployeeChangeRequests/Index?branchId={id}` | [desktop](desktop/actor-01-employeechangerequests-index-default-default.png) · [laptop](laptop/actor-01-employeechangerequests-index-default-default.png) · [mobile](mobile/actor-01-employeechangerequests-index-default-default.png) |
| IT | EmployeeChangeRequests/Index — default | `/EmployeeChangeRequests/Index?branchId={id}` | [desktop](desktop/actor-02-employeechangerequests-index-default-default.png) · [laptop](laptop/actor-02-employeechangerequests-index-default-default.png) · [mobile](mobile/actor-02-employeechangerequests-index-default-default.png) |
| SuperAdmin | EmployeeContract/Create — default | `/EmployeeContract/Create` | [desktop](desktop/actor-01-employeecontract-create-default-default.png) · [laptop](laptop/actor-01-employeecontract-create-default-default.png) · [mobile](mobile/actor-01-employeecontract-create-default-default.png) |
| SuperAdmin | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [desktop](desktop/actor-01-employeecontract-create-default-bottom.png) |
| SuperAdmin | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [laptop](laptop/actor-01-employeecontract-create-default-bottom.png) |
| SuperAdmin | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [mobile](mobile/actor-01-employeecontract-create-default-bottom.png) |
| SuperAdmin | EmployeeContract/Create — interactive-create | `/EmployeeContract` | [desktop](desktop/actor-01-employeecontract-create-interactive-create-modal.png) · [laptop](laptop/actor-01-employeecontract-create-interactive-create-modal.png) · [mobile](mobile/actor-01-employeecontract-create-interactive-create-modal.png) |
| IT | EmployeeContract/Create — default | `/EmployeeContract/Create` | [desktop](desktop/actor-02-employeecontract-create-default-default.png) · [laptop](laptop/actor-02-employeecontract-create-default-default.png) · [mobile](mobile/actor-02-employeecontract-create-default-default.png) |
| IT | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [desktop](desktop/actor-02-employeecontract-create-default-bottom.png) |
| IT | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [laptop](laptop/actor-02-employeecontract-create-default-bottom.png) |
| IT | EmployeeContract/Create — default-bottom | `/EmployeeContract/Create` | [mobile](mobile/actor-02-employeecontract-create-default-bottom.png) |
| IT | EmployeeContract/Create — interactive-create | `/EmployeeContract` | [desktop](desktop/actor-02-employeecontract-create-interactive-create-modal.png) · [laptop](laptop/actor-02-employeecontract-create-interactive-create-modal.png) · [mobile](mobile/actor-02-employeecontract-create-interactive-create-modal.png) |
| SuperAdmin | EmployeeContract/Index — default | `/EmployeeContract/Index?branchId={id}` | [desktop](desktop/actor-01-employeecontract-index-default-default.png) · [laptop](laptop/actor-01-employeecontract-index-default-default.png) · [mobile](mobile/actor-01-employeecontract-index-default-default.png) |
| SuperAdmin | EmployeeContract/Index — empty-filter | `/EmployeeContract/Index?branchId={id}` | [desktop](desktop/actor-01-employeecontract-index-default-empty-filter.png) · [laptop](laptop/actor-01-employeecontract-index-default-empty-filter.png) · [mobile](mobile/actor-01-employeecontract-index-default-empty-filter.png) |
| IT | EmployeeContract/Index — default | `/EmployeeContract/Index?branchId={id}` | [desktop](desktop/actor-02-employeecontract-index-default-default.png) · [laptop](laptop/actor-02-employeecontract-index-default-default.png) · [mobile](mobile/actor-02-employeecontract-index-default-default.png) |
| IT | EmployeeContract/Index — empty-filter | `/EmployeeContract/Index?branchId={id}` | [desktop](desktop/actor-02-employeecontract-index-default-empty-filter.png) · [laptop](laptop/actor-02-employeecontract-index-default-empty-filter.png) · [mobile](mobile/actor-02-employeecontract-index-default-empty-filter.png) |
| IT | EmployeeContract/Mine — default | `/EmployeeContract/Mine` | [desktop](desktop/actor-02-employeecontract-mine-default-default.png) · [laptop](laptop/actor-02-employeecontract-mine-default-default.png) · [mobile](mobile/actor-02-employeecontract-mine-default-default.png) |
| SuperAdmin | EmployeeEducation/Create — default | `/EmployeeEducation/Create?employeeId={id}` | [desktop](desktop/actor-01-employeeeducation-create-default-default.png) · [laptop](laptop/actor-01-employeeeducation-create-default-default.png) · [mobile](mobile/actor-01-employeeeducation-create-default-default.png) |
| SuperAdmin | EmployeeEducation/Create — default-bottom | `/EmployeeEducation/Create?employeeId={id}` | [mobile](mobile/actor-01-employeeeducation-create-default-bottom.png) |
| IT | EmployeeEducation/Create — default | `/EmployeeEducation/Create?employeeId={id}` | [desktop](desktop/actor-02-employeeeducation-create-default-default.png) · [laptop](laptop/actor-02-employeeeducation-create-default-default.png) · [mobile](mobile/actor-02-employeeeducation-create-default-default.png) |
| IT | EmployeeEducation/Create — default-bottom | `/EmployeeEducation/Create?employeeId={id}` | [mobile](mobile/actor-02-employeeeducation-create-default-bottom.png) |
| SuperAdmin | EmployeeEducation/Edit — default | `/EmployeeEducation/Edit?id={id}` | [desktop](desktop/actor-01-employeeeducation-edit-default-default.png) · [laptop](laptop/actor-01-employeeeducation-edit-default-default.png) · [mobile](mobile/actor-01-employeeeducation-edit-default-default.png) |
| SuperAdmin | EmployeeEducation/Edit — default-bottom | `/EmployeeEducation/Edit?id={id}` | [mobile](mobile/actor-01-employeeeducation-edit-default-bottom.png) |
| IT | EmployeeEducation/Edit — default | `/EmployeeEducation/Edit?id={id}` | [desktop](desktop/actor-02-employeeeducation-edit-default-default.png) · [laptop](laptop/actor-02-employeeeducation-edit-default-default.png) · [mobile](mobile/actor-02-employeeeducation-edit-default-default.png) |
| IT | EmployeeEducation/Edit — default-bottom | `/EmployeeEducation/Edit?id={id}` | [mobile](mobile/actor-02-employeeeducation-edit-default-bottom.png) |
| SuperAdmin | EmployeeEducation/Index — default | `/EmployeeEducation/Index?employeeId={id}` | [desktop](desktop/actor-01-employeeeducation-index-default-default.png) · [laptop](laptop/actor-01-employeeeducation-index-default-default.png) · [mobile](mobile/actor-01-employeeeducation-index-default-default.png) |
| IT | EmployeeEducation/Index — default | `/EmployeeEducation/Index?employeeId={id}` | [desktop](desktop/actor-02-employeeeducation-index-default-default.png) · [laptop](laptop/actor-02-employeeeducation-index-default-default.png) · [mobile](mobile/actor-02-employeeeducation-index-default-default.png) |
| SuperAdmin | ExecutiveDashboard/Details — personnel-drilldown | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-details-personnel-drilldown-modal.png) · [laptop](laptop/actor-01-executivedashboard-details-personnel-drilldown-modal.png) · [mobile](mobile/actor-01-executivedashboard-details-personnel-drilldown-modal.png) |
| SuperAdmin | ExecutiveDashboard/Index — default | `/ExecutiveDashboard/Index` | [desktop](desktop/actor-01-executivedashboard-index-default-default.png) · [laptop](laptop/actor-01-executivedashboard-index-default-default.png) · [mobile](mobile/actor-01-executivedashboard-index-default-default.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-alerts | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-alerts.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-alerts | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-alerts.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-alerts | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-alerts.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-attendance | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-attendance.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-attendance | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-attendance.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-attendance | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-attendance.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-comparison | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-comparison.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-comparison | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-comparison.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-comparison | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-comparison.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-payroll | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-payroll.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-payroll | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-payroll.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-payroll | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-payroll.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-personnel | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-personnel.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-personnel | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-personnel.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-personnel | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-personnel.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-reports | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-reports.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-reports | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-reports.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-reports | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-reports.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-requests | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-requests.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-requests | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-requests.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-requests | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-requests.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-work | `/ExecutiveDashboard` | [desktop](desktop/actor-01-executivedashboard-index-section-work.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-work | `/ExecutiveDashboard` | [laptop](laptop/actor-01-executivedashboard-index-section-work.png) |
| SuperAdmin | ExecutiveDashboard/Index — section-work | `/ExecutiveDashboard` | [mobile](mobile/actor-01-executivedashboard-index-section-work.png) |
| SuperAdmin | Home/Error — default | `/Home/Error` | [desktop](desktop/actor-01-home-error-default-default.png) · [laptop](laptop/actor-01-home-error-default-default.png) · [mobile](mobile/actor-01-home-error-default-default.png) |
| IT | Home/Error — default | `/Home/Error` | [desktop](desktop/actor-02-home-error-default-default.png) · [laptop](laptop/actor-02-home-error-default-default.png) · [mobile](mobile/actor-02-home-error-default-default.png) |
| SuperAdmin | Home/Index — default | `/Home/Index?branchId={id}` | [desktop](desktop/actor-01-home-index-default-default.png) · [laptop](laptop/actor-01-home-index-default-default.png) · [mobile](mobile/actor-01-home-index-default-default.png) |
| SuperAdmin | Home/Index — section-1 | `/` | [desktop](desktop/actor-01-home-index-section-1.png) |
| SuperAdmin | Home/Index — section-1 | `/` | [laptop](laptop/actor-01-home-index-section-1.png) |
| SuperAdmin | Home/Index — section-2 | `/` | [desktop](desktop/actor-01-home-index-section-2.png) |
| SuperAdmin | Home/Index — section-2 | `/` | [laptop](laptop/actor-01-home-index-section-2.png) |
| SuperAdmin | Home/Index — section-3 | `/` | [mobile](mobile/actor-01-home-index-section-3.png) |
| SuperAdmin | Home/Index — section-4 | `/` | [mobile](mobile/actor-01-home-index-section-4.png) |
| IT | Home/Index — default | `/Home/Index?branchId={id}` | [desktop](desktop/actor-02-home-index-default-default.png) · [laptop](laptop/actor-02-home-index-default-default.png) · [mobile](mobile/actor-02-home-index-default-default.png) |
| IT | Home/Index — section-1 | `/` | [desktop](desktop/actor-02-home-index-section-1.png) |
| IT | Home/Index — section-1 | `/` | [laptop](laptop/actor-02-home-index-section-1.png) |
| IT | Home/Index — section-2 | `/` | [desktop](desktop/actor-02-home-index-section-2.png) |
| IT | Home/Index — section-2 | `/` | [laptop](laptop/actor-02-home-index-section-2.png) |
| IT | Home/Index — section-3 | `/` | [desktop](desktop/actor-02-home-index-section-3.png) |
| IT | Home/Index — section-3 | `/` | [laptop](laptop/actor-02-home-index-section-3.png) |
| IT | Home/Index — section-4 | `/` | [desktop](desktop/actor-02-home-index-section-4.png) |
| IT | Home/Index — section-4 | `/` | [laptop](laptop/actor-02-home-index-section-4.png) |
| IT | Home/Index — section-5 | `/` | [mobile](mobile/actor-02-home-index-section-5.png) |
| IT | Home/Index — section-6 | `/` | [mobile](mobile/actor-02-home-index-section-6.png) |
| IT | Home/Index — section-7 | `/` | [mobile](mobile/actor-02-home-index-section-7.png) |
| IT | Home/Index — section-8 | `/` | [mobile](mobile/actor-02-home-index-section-8.png) |
| IT | Home/Index — section-9 | `/` | [mobile](mobile/actor-02-home-index-section-9.png) |
| SuperAdmin | Home/Management — default | `/Home/Management` | [desktop](desktop/actor-01-home-management-default-default.png) · [laptop](laptop/actor-01-home-management-default-default.png) · [mobile](mobile/actor-01-home-management-default-default.png) |
| IT | Home/Management — default | `/Home/Management` | [desktop](desktop/actor-02-home-management-default-default.png) · [laptop](laptop/actor-02-home-management-default-default.png) · [mobile](mobile/actor-02-home-management-default-default.png) |
| SuperAdmin | Home/Privacy — default | `/Home/Privacy` | [desktop](desktop/actor-01-home-privacy-default-default.png) · [laptop](laptop/actor-01-home-privacy-default-default.png) · [mobile](mobile/actor-01-home-privacy-default-default.png) |
| IT | Home/Privacy — default | `/Home/Privacy` | [desktop](desktop/actor-02-home-privacy-default-default.png) · [laptop](laptop/actor-02-home-privacy-default-default.png) · [mobile](mobile/actor-02-home-privacy-default-default.png) |
| SuperAdmin | LeaveManagement/Balances — default | `/LeaveManagement/Balances?employeeId={id}` | [desktop](desktop/actor-01-leavemanagement-balances-default-default.png) · [laptop](laptop/actor-01-leavemanagement-balances-default-default.png) · [mobile](mobile/actor-01-leavemanagement-balances-default-default.png) |
| IT | LeaveManagement/Balances — default | `/LeaveManagement/Balances?employeeId={id}` | [desktop](desktop/actor-02-leavemanagement-balances-default-default.png) · [laptop](laptop/actor-02-leavemanagement-balances-default-default.png) · [mobile](mobile/actor-02-leavemanagement-balances-default-default.png) |
| SuperAdmin | LeaveManagement/Index — default | `/LeaveManagement/Index` | [desktop](desktop/actor-01-leavemanagement-index-default-default.png) · [laptop](laptop/actor-01-leavemanagement-index-default-default.png) · [mobile](mobile/actor-01-leavemanagement-index-default-default.png) |
| IT | LeaveManagement/Index — default | `/LeaveManagement/Index` | [desktop](desktop/actor-02-leavemanagement-index-default-default.png) · [laptop](laptop/actor-02-leavemanagement-index-default-default.png) · [mobile](mobile/actor-02-leavemanagement-index-default-default.png) |
| SuperAdmin | LeaveManagement/OvertimeTypes — default | `/LeaveManagement/OvertimeTypes` | [desktop](desktop/actor-01-leavemanagement-overtimetypes-default-default.png) · [laptop](laptop/actor-01-leavemanagement-overtimetypes-default-default.png) · [mobile](mobile/actor-01-leavemanagement-overtimetypes-default-default.png) |
| SuperAdmin | LeaveManagement/Type — default | `/LeaveManagement/Type` | [desktop](desktop/actor-01-leavemanagement-type-default-default.png) · [laptop](laptop/actor-01-leavemanagement-type-default-default.png) · [mobile](mobile/actor-01-leavemanagement-type-default-default.png) |
| IT | LeaveManagement/Type — default | `/LeaveManagement/Type` | [desktop](desktop/actor-02-leavemanagement-type-default-default.png) · [laptop](laptop/actor-02-leavemanagement-type-default-default.png) · [mobile](mobile/actor-02-leavemanagement-type-default-default.png) |
| SuperAdmin | ManagedAttendance/Day — interaction-day | `/ManagedAttendance/Details?employeeId={id}` | [desktop](desktop/actor-01-managedattendance-day-interaction-day-modal.png) · [laptop](laptop/actor-01-managedattendance-day-interaction-day-modal.png) · [mobile](mobile/actor-01-managedattendance-day-interaction-day-modal.png) |
| SuperAdmin | ManagedAttendance/Details — default | `/ManagedAttendance/Details?employeeId={id}&year=2026&month=12` | [desktop](desktop/actor-01-managedattendance-details-default-default.png) · [laptop](laptop/actor-01-managedattendance-details-default-default.png) · [mobile](mobile/actor-01-managedattendance-details-default-default.png) |
| SuperAdmin | ManagedAttendance/Index — default | `/ManagedAttendance/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-managedattendance-index-default-default.png) · [laptop](laptop/actor-01-managedattendance-index-default-default.png) · [mobile](mobile/actor-01-managedattendance-index-default-default.png) |
| SuperAdmin | ManagedAttendance/Index — empty-filter | `/ManagedAttendance/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-managedattendance-index-default-empty-filter.png) · [laptop](laptop/actor-01-managedattendance-index-default-empty-filter.png) · [mobile](mobile/actor-01-managedattendance-index-default-empty-filter.png) |
| IT | MyPayslips/Index — default | `/MyPayslips/Index?year=2026` | [desktop](desktop/actor-02-mypayslips-index-default-default.png) · [laptop](laptop/actor-02-mypayslips-index-default-default.png) · [mobile](mobile/actor-02-mypayslips-index-default-default.png) |
| IT | MyProfile/Index — default | `/MyProfile/Index` | [desktop](desktop/actor-02-myprofile-index-default-default.png) · [laptop](laptop/actor-02-myprofile-index-default-default.png) · [mobile](mobile/actor-02-myprofile-index-default-default.png) |
| IT | MyProfile/MyRequests — default | `/MyProfile/MyRequests` | [desktop](desktop/actor-02-myprofile-myrequests-default-default.png) · [laptop](laptop/actor-02-myprofile-myrequests-default-default.png) · [mobile](mobile/actor-02-myprofile-myrequests-default-default.png) |
| IT | MyProfile/RequestChange — default | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-default.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-default.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-default.png) |
| IT | MyProfile/RequestChange — default-bottom | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-bottom.png) |
| IT | MyProfile/RequestChange — default-bottom | `/MyProfile/RequestChange` | [laptop](laptop/actor-02-myprofile-requestchange-default-bottom.png) |
| IT | MyProfile/RequestChange — default-bottom | `/MyProfile/RequestChange` | [mobile](mobile/actor-02-myprofile-requestchange-default-bottom.png) |
| IT | MyProfile/RequestChange — tab-bank-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-bank-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-bank-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-bank-tab.png) |
| IT | MyProfile/RequestChange — tab-documents-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-documents-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-documents-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-documents-tab.png) |
| IT | MyProfile/RequestChange — tab-education-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-education-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-education-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-education-tab.png) |
| IT | MyProfile/RequestChange — tab-emergency-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-emergency-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-emergency-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-emergency-tab.png) |
| IT | MyProfile/RequestChange — tab-employee-documents-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-employee-documents-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-employee-documents-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-employee-documents-tab.png) |
| IT | MyProfile/RequestChange — tab-personal-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-personal-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-personal-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-personal-tab.png) |
| IT | MyProfile/RequestChange — tab-work-tab | `/MyProfile/RequestChange` | [desktop](desktop/actor-02-myprofile-requestchange-default-tab-work-tab.png) · [laptop](laptop/actor-02-myprofile-requestchange-default-tab-work-tab.png) · [mobile](mobile/actor-02-myprofile-requestchange-default-tab-work-tab.png) |
| IT | MySchedule/Index — default | `/MySchedule/Index` | [desktop](desktop/actor-02-myschedule-index-default-default.png) · [laptop](laptop/actor-02-myschedule-index-default-default.png) · [mobile](mobile/actor-02-myschedule-index-default-default.png) |
| IT | MySchedule/Index — schedule-board | `/MySchedule` | [desktop](desktop/actor-02-myschedule-index-schedule-board.png) |
| IT | MySchedule/Index — schedule-board | `/MySchedule` | [laptop](laptop/actor-02-myschedule-index-schedule-board.png) |
| IT | MySchedule/Index — schedule-board | `/MySchedule` | [mobile](mobile/actor-02-myschedule-index-schedule-board.png) |
| IT | MyWork/Collaboration — default | `/MyWork?tools=collaboration` | [desktop](desktop/actor-02-mywork-collaboration-default-default.png) · [laptop](laptop/actor-02-mywork-collaboration-default-default.png) · [mobile](mobile/actor-02-mywork-collaboration-default-default.png) |
| IT | MyWork/CopyTask — default | `/MyWork/CopyTask?id={id}` | [desktop](desktop/actor-02-mywork-copytask-default-default.png) · [laptop](laptop/actor-02-mywork-copytask-default-default.png) · [mobile](mobile/actor-02-mywork-copytask-default-default.png) |
| IT | MyWork/Create — default | `/MyWork/Create` | [desktop](desktop/actor-02-mywork-create-default-default.png) · [laptop](laptop/actor-02-mywork-create-default-default.png) · [mobile](mobile/actor-02-mywork-create-default-default.png) |
| IT | MyWork/Create — default-bottom | `/MyWork/Create` | [mobile](mobile/actor-02-mywork-create-default-bottom.png) |
| IT | MyWork/Create — interactive-create | `/MyWork` | [desktop](desktop/actor-02-mywork-create-interactive-create-modal.png) · [laptop](laptop/actor-02-mywork-create-interactive-create-modal.png) · [mobile](mobile/actor-02-mywork-create-interactive-create-modal.png) |
| IT | MyWork/Create — interactive-create-tab-0 | `/MyWork` | [desktop](desktop/actor-02-mywork-create-interactive-create-modal-tab-0.png) · [laptop](laptop/actor-02-mywork-create-interactive-create-modal-tab-0.png) · [mobile](mobile/actor-02-mywork-create-interactive-create-modal-tab-0.png) |
| IT | MyWork/Create — interactive-create-tab-1 | `/MyWork` | [desktop](desktop/actor-02-mywork-create-interactive-create-modal-tab-1.png) · [laptop](laptop/actor-02-mywork-create-interactive-create-modal-tab-1.png) · [mobile](mobile/actor-02-mywork-create-interactive-create-modal-tab-1.png) |
| IT | MyWork/Create — interactive-create-tab-2 | `/MyWork` | [desktop](desktop/actor-02-mywork-create-interactive-create-modal-tab-2.png) · [laptop](laptop/actor-02-mywork-create-interactive-create-modal-tab-2.png) · [mobile](mobile/actor-02-mywork-create-interactive-create-modal-tab-2.png) |
| IT | MyWork/Create — interactive-create-tab-3 | `/MyWork` | [desktop](desktop/actor-02-mywork-create-interactive-create-modal-tab-3.png) · [laptop](laptop/actor-02-mywork-create-interactive-create-modal-tab-3.png) · [mobile](mobile/actor-02-mywork-create-interactive-create-modal-tab-3.png) |
| IT | MyWork/CreateChild — interactive-createchild | `/MyWork` | [desktop](desktop/actor-02-mywork-createchild-interactive-createchild-modal.png) · [laptop](laptop/actor-02-mywork-createchild-interactive-createchild-modal.png) · [mobile](mobile/actor-02-mywork-createchild-interactive-createchild-modal.png) |
| IT | MyWork/CreateChild — interactive-createchild-tab-0 | `/MyWork` | [desktop](desktop/actor-02-mywork-createchild-interactive-createchild-modal-tab-0.png) · [laptop](laptop/actor-02-mywork-createchild-interactive-createchild-modal-tab-0.png) · [mobile](mobile/actor-02-mywork-createchild-interactive-createchild-modal-tab-0.png) |
| IT | MyWork/CreateChild — interactive-createchild-tab-1 | `/MyWork` | [desktop](desktop/actor-02-mywork-createchild-interactive-createchild-modal-tab-1.png) · [laptop](laptop/actor-02-mywork-createchild-interactive-createchild-modal-tab-1.png) · [mobile](mobile/actor-02-mywork-createchild-interactive-createchild-modal-tab-1.png) |
| IT | MyWork/CreateChild — interactive-createchild-tab-2 | `/MyWork` | [desktop](desktop/actor-02-mywork-createchild-interactive-createchild-modal-tab-2.png) · [laptop](laptop/actor-02-mywork-createchild-interactive-createchild-modal-tab-2.png) · [mobile](mobile/actor-02-mywork-createchild-interactive-createchild-modal-tab-2.png) |
| IT | MyWork/CreateChild — interactive-createchild-tab-3 | `/MyWork` | [desktop](desktop/actor-02-mywork-createchild-interactive-createchild-modal-tab-3.png) · [laptop](laptop/actor-02-mywork-createchild-interactive-createchild-modal-tab-3.png) · [mobile](mobile/actor-02-mywork-createchild-interactive-createchild-modal-tab-3.png) |
| IT | MyWork/Details — default | `/MyWork/Details?id={id}` | [desktop](desktop/actor-02-mywork-details-default-default.png) · [laptop](laptop/actor-02-mywork-details-default-default.png) · [mobile](mobile/actor-02-mywork-details-default-default.png) |
| IT | MyWork/Details — interactive-details | `/MyWork` | [desktop](desktop/actor-02-mywork-details-interactive-details-modal.png) · [laptop](laptop/actor-02-mywork-details-interactive-details-modal.png) · [mobile](mobile/actor-02-mywork-details-interactive-details-modal.png) |
| IT | MyWork/Edit — default | `/MyWork/Edit?id={id}` | [desktop](desktop/actor-02-mywork-edit-default-default.png) · [laptop](laptop/actor-02-mywork-edit-default-default.png) · [mobile](mobile/actor-02-mywork-edit-default-default.png) |
| IT | MyWork/Index — calendar | `/MyWork?view=calendar` | [desktop](desktop/actor-02-mywork-index-calendar-default.png) · [laptop](laptop/actor-02-mywork-index-calendar-default.png) · [mobile](mobile/actor-02-mywork-index-calendar-default.png) |
| IT | MyWork/Index — calendar-board | `/MyWork?view=calendar` | [desktop](desktop/actor-02-mywork-index-calendar-board.png) |
| IT | MyWork/Index — calendar-board | `/MyWork?view=calendar` | [laptop](laptop/actor-02-mywork-index-calendar-board.png) |
| IT | MyWork/Index — calendar-board | `/MyWork?view=calendar` | [mobile](mobile/actor-02-mywork-index-calendar-board.png) |
| IT | MyWork/Index — default | `/MyWork/Index` | [desktop](desktop/actor-02-mywork-index-default-default.png) · [laptop](laptop/actor-02-mywork-index-default-default.png) · [mobile](mobile/actor-02-mywork-index-default-default.png) |
| IT | MyWork/Index — kanban | `/MyWork?view=kanban` | [desktop](desktop/actor-02-mywork-index-kanban-default.png) · [laptop](laptop/actor-02-mywork-index-kanban-default.png) · [mobile](mobile/actor-02-mywork-index-kanban-default.png) |
| IT | MyWork/Index — kanban-board | `/MyWork?view=kanban` | [desktop](desktop/actor-02-mywork-index-kanban-board.png) |
| IT | MyWork/Index — kanban-board | `/MyWork?view=kanban` | [laptop](laptop/actor-02-mywork-index-kanban-board.png) |
| IT | MyWork/Index — kanban-board | `/MyWork?view=kanban` | [mobile](mobile/actor-02-mywork-index-kanban-board.png) |
| IT | MyWork/Index — kanban-existing-card | `/MyWork?view=kanban` | [desktop](desktop/actor-02-mywork-index-kanban-existing-card.png) |
| IT | MyWork/Index — kanban-existing-card | `/MyWork?view=kanban` | [laptop](laptop/actor-02-mywork-index-kanban-existing-card.png) |
| IT | MyWork/Index — kanban-existing-card | `/MyWork?view=kanban` | [mobile](mobile/actor-02-mywork-index-kanban-existing-card.png) |
| IT | MyWork/Index — workspace | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-mywork-index-workspace-default.png) · [laptop](laptop/actor-02-mywork-index-workspace-default.png) · [mobile](mobile/actor-02-mywork-index-workspace-default.png) |
| IT | MyWork/Index — workspace-recurring | `/MyWork?tools=recurring&workspaceId={id}` | [desktop](desktop/actor-02-mywork-index-workspace-recurring-default.png) · [laptop](laptop/actor-02-mywork-index-workspace-recurring-default.png) · [mobile](mobile/actor-02-mywork-index-workspace-recurring-default.png) |
| IT | MyWork/Library — interactive-library | `/MyWork` | [desktop](desktop/actor-02-mywork-library-interactive-library-modal.png) · [laptop](laptop/actor-02-mywork-library-interactive-library-modal.png) · [mobile](mobile/actor-02-mywork-library-interactive-library-modal.png) |
| IT | MyWork/Library — report-template-manager | `/MyWork` | [desktop](desktop/actor-02-mywork-library-report-template-manager-modal.png) · [laptop](laptop/actor-02-mywork-library-report-template-manager-modal.png) · [mobile](mobile/actor-02-mywork-library-report-template-manager-modal.png) |
| IT | MyWork/Library — report-template-new-editor | `/MyWork` | [desktop](desktop/actor-02-mywork-library-report-template-new-editor-modal.png) · [laptop](laptop/actor-02-mywork-library-report-template-new-editor-modal.png) · [mobile](mobile/actor-02-mywork-library-report-template-new-editor-modal.png) |
| IT | MyWork/Library — report-template-new-editor-tab-0 | `/MyWork` | [desktop](desktop/actor-02-mywork-library-report-template-new-editor-modal-tab-0.png) · [laptop](laptop/actor-02-mywork-library-report-template-new-editor-modal-tab-0.png) · [mobile](mobile/actor-02-mywork-library-report-template-new-editor-modal-tab-0.png) |
| IT | MyWork/Library — report-template-new-editor-tab-1 | `/MyWork` | [desktop](desktop/actor-02-mywork-library-report-template-new-editor-modal-tab-1.png) · [laptop](laptop/actor-02-mywork-library-report-template-new-editor-modal-tab-1.png) · [mobile](mobile/actor-02-mywork-library-report-template-new-editor-modal-tab-1.png) |
| IT | MyWork/Library — report-template-new-editor-tab-2 | `/MyWork` | [desktop](desktop/actor-02-mywork-library-report-template-new-editor-modal-tab-2.png) · [laptop](laptop/actor-02-mywork-library-report-template-new-editor-modal-tab-2.png) · [mobile](mobile/actor-02-mywork-library-report-template-new-editor-modal-tab-2.png) |
| IT | MyWork/Library — templates | `/MyWork?tools=templates` | [desktop](desktop/actor-02-mywork-library-templates-default.png) · [laptop](laptop/actor-02-mywork-library-templates-default.png) · [mobile](mobile/actor-02-mywork-library-templates-default.png) |
| IT | MyWork/Repeating — default | `/MyWork?tools=recurring` | [desktop](desktop/actor-02-mywork-repeating-default-default.png) · [laptop](laptop/actor-02-mywork-repeating-default-default.png) · [mobile](mobile/actor-02-mywork-repeating-default-default.png) |
| IT | MyWork/Repeating — interactive-repeating | `/MyWork` | [desktop](desktop/actor-02-mywork-repeating-interactive-repeating-modal.png) · [laptop](laptop/actor-02-mywork-repeating-interactive-repeating-modal.png) · [mobile](mobile/actor-02-mywork-repeating-interactive-repeating-modal.png) |
| IT | MyWork/Repeating — recurring-new-editor | `/MyWork` | [desktop](desktop/actor-02-mywork-repeating-recurring-new-editor-modal.png) · [laptop](laptop/actor-02-mywork-repeating-recurring-new-editor-modal.png) · [mobile](mobile/actor-02-mywork-repeating-recurring-new-editor-modal.png) |
| IT | MyWork/Repeating — recurring-new-editor-tab-0 | `/MyWork` | [desktop](desktop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-0.png) · [laptop](laptop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-0.png) · [mobile](mobile/actor-02-mywork-repeating-recurring-new-editor-modal-tab-0.png) |
| IT | MyWork/Repeating — recurring-new-editor-tab-1 | `/MyWork` | [desktop](desktop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-1.png) · [laptop](laptop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-1.png) · [mobile](mobile/actor-02-mywork-repeating-recurring-new-editor-modal-tab-1.png) |
| IT | MyWork/Repeating — recurring-new-editor-tab-2 | `/MyWork` | [desktop](desktop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png) · [laptop](laptop/actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png) · [mobile](mobile/actor-02-mywork-repeating-recurring-new-editor-modal-tab-2.png) |
| SuperAdmin | News/Edit — default | `/News/Edit` | [desktop](desktop/actor-01-news-edit-default-default.png) · [laptop](laptop/actor-01-news-edit-default-default.png) · [mobile](mobile/actor-01-news-edit-default-default.png) |
| SuperAdmin | News/Edit — default-bottom | `/News/Edit` | [desktop](desktop/actor-01-news-edit-default-bottom.png) |
| SuperAdmin | News/Edit — default-bottom | `/News/Edit` | [laptop](laptop/actor-01-news-edit-default-bottom.png) |
| SuperAdmin | News/Edit — default-bottom | `/News/Edit` | [mobile](mobile/actor-01-news-edit-default-bottom.png) |
| SuperAdmin | News/Index — default | `/News/Index` | [desktop](desktop/actor-01-news-index-default-default.png) · [laptop](laptop/actor-01-news-index-default-default.png) · [mobile](mobile/actor-01-news-index-default-default.png) |
| IT | News/Index — default | `/News/Index` | [desktop](desktop/actor-02-news-index-default-default.png) · [laptop](laptop/actor-02-news-index-default-default.png) · [mobile](mobile/actor-02-news-index-default-default.png) |
| SuperAdmin | Notifications/Index — default | `/Notifications/Index` | [desktop](desktop/actor-01-notifications-index-default-default.png) · [laptop](laptop/actor-01-notifications-index-default-default.png) · [mobile](mobile/actor-01-notifications-index-default-default.png) |
| SuperAdmin | Notifications/Index — empty-filter | `/Notifications/Index` | [desktop](desktop/actor-01-notifications-index-default-empty-filter.png) · [laptop](laptop/actor-01-notifications-index-default-empty-filter.png) · [mobile](mobile/actor-01-notifications-index-default-empty-filter.png) |
| IT | Notifications/Index — default | `/Notifications/Index` | [desktop](desktop/actor-02-notifications-index-default-default.png) · [laptop](laptop/actor-02-notifications-index-default-default.png) · [mobile](mobile/actor-02-notifications-index-default-default.png) |
| IT | Notifications/Index — empty-filter | `/Notifications/Index` | [desktop](desktop/actor-02-notifications-index-default-empty-filter.png) · [laptop](laptop/actor-02-notifications-index-default-empty-filter.png) · [mobile](mobile/actor-02-notifications-index-default-empty-filter.png) |
| SuperAdmin | OvertimeSettings/Index — default | `/OvertimeSettings/Index` | [desktop](desktop/actor-01-overtimesettings-index-default-default.png) · [laptop](laptop/actor-01-overtimesettings-index-default-default.png) · [mobile](mobile/actor-01-overtimesettings-index-default-default.png) |
| SuperAdmin | OvertimeSettings/Index — default-bottom | `/OvertimeSettings/Index` | [laptop](laptop/actor-01-overtimesettings-index-default-bottom.png) |
| SuperAdmin | OvertimeSettings/Index — default-bottom | `/OvertimeSettings/Index` | [mobile](mobile/actor-01-overtimesettings-index-default-bottom.png) |
| IT | OvertimeSettings/Index — default | `/OvertimeSettings/Index` | [desktop](desktop/actor-02-overtimesettings-index-default-default.png) · [laptop](laptop/actor-02-overtimesettings-index-default-default.png) · [mobile](mobile/actor-02-overtimesettings-index-default-default.png) |
| IT | OvertimeSettings/Index — default-bottom | `/OvertimeSettings/Index` | [laptop](laptop/actor-02-overtimesettings-index-default-bottom.png) |
| IT | OvertimeSettings/Index — default-bottom | `/OvertimeSettings/Index` | [mobile](mobile/actor-02-overtimesettings-index-default-bottom.png) |
| SuperAdmin | Payroll/Index — default | `/Payroll/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-payroll-index-default-default.png) · [laptop](laptop/actor-01-payroll-index-default-default.png) · [mobile](mobile/actor-01-payroll-index-default-default.png) |
| SuperAdmin | Payroll/Inquiries — default | `/Payroll/Inquiries?branchId={id}` | [desktop](desktop/actor-01-payroll-inquiries-default-default.png) · [laptop](laptop/actor-01-payroll-inquiries-default-default.png) · [mobile](mobile/actor-01-payroll-inquiries-default-default.png) |
| SuperAdmin | PayrollComponents/Edit — default | `/PayrollComponents/Edit` | [desktop](desktop/actor-01-payrollcomponents-edit-default-default.png) · [laptop](laptop/actor-01-payrollcomponents-edit-default-default.png) · [mobile](mobile/actor-01-payrollcomponents-edit-default-default.png) |
| SuperAdmin | PayrollComponents/Edit — default-bottom | `/PayrollComponents/Edit` | [mobile](mobile/actor-01-payrollcomponents-edit-default-bottom.png) |
| SuperAdmin | PayrollComponents/Index — default | `/PayrollComponents/Index` | [desktop](desktop/actor-01-payrollcomponents-index-default-default.png) · [laptop](laptop/actor-01-payrollcomponents-index-default-default.png) · [mobile](mobile/actor-01-payrollcomponents-index-default-default.png) |
| SuperAdmin | PayrollOverview/Index — default | `/PayrollOverview/Index?year=2026&month=12` | [desktop](desktop/actor-01-payrolloverview-index-default-default.png) · [laptop](laptop/actor-01-payrolloverview-index-default-default.png) · [mobile](mobile/actor-01-payrolloverview-index-default-default.png) |
| SuperAdmin | PayrollPayments/Index — default | `/PayrollPayments/Index?year=2026&month=12&branchId={id}` | [desktop](desktop/actor-01-payrollpayments-index-default-default.png) · [laptop](laptop/actor-01-payrollpayments-index-default-default.png) · [mobile](mobile/actor-01-payrollpayments-index-default-default.png) |
| SuperAdmin | PayrollReports/Index — default | `/PayrollReports/Index` | [desktop](desktop/actor-01-payrollreports-index-default-default.png) · [laptop](laptop/actor-01-payrollreports-index-default-default.png) · [mobile](mobile/actor-01-payrollreports-index-default-default.png) |
| SuperAdmin | PayrollReports/Index — empty-filter | `/PayrollReports/Index` | [desktop](desktop/actor-01-payrollreports-index-default-empty-filter.png) · [laptop](laptop/actor-01-payrollreports-index-default-empty-filter.png) · [mobile](mobile/actor-01-payrollreports-index-default-empty-filter.png) |
| SuperAdmin | PayrollTemplates/Edit — default | `/PayrollTemplates/Edit` | [desktop](desktop/actor-01-payrolltemplates-edit-default-default.png) · [laptop](laptop/actor-01-payrolltemplates-edit-default-default.png) · [mobile](mobile/actor-01-payrolltemplates-edit-default-default.png) |
| SuperAdmin | PayrollTemplates/Edit — default-bottom | `/PayrollTemplates/Edit` | [desktop](desktop/actor-01-payrolltemplates-edit-default-bottom.png) |
| SuperAdmin | PayrollTemplates/Edit — default-bottom | `/PayrollTemplates/Edit` | [laptop](laptop/actor-01-payrolltemplates-edit-default-bottom.png) |
| SuperAdmin | PayrollTemplates/Edit — default-bottom | `/PayrollTemplates/Edit` | [mobile](mobile/actor-01-payrolltemplates-edit-default-bottom.png) |
| SuperAdmin | PayrollTemplates/Index — default | `/PayrollTemplates/Index` | [desktop](desktop/actor-01-payrolltemplates-index-default-default.png) · [laptop](laptop/actor-01-payrolltemplates-index-default-default.png) · [mobile](mobile/actor-01-payrolltemplates-index-default-default.png) |
| IT | PersonalAttendance/Day — interaction-day | `/PersonalAttendance` | [desktop](desktop/actor-02-personalattendance-day-interaction-day-modal.png) · [laptop](laptop/actor-02-personalattendance-day-interaction-day-modal.png) · [mobile](mobile/actor-02-personalattendance-day-interaction-day-modal.png) |
| IT | PersonalAttendance/Index — attendance-calendar | `/PersonalAttendance` | [desktop](desktop/actor-02-personalattendance-index-attendance-calendar.png) |
| IT | PersonalAttendance/Index — attendance-calendar | `/PersonalAttendance` | [laptop](laptop/actor-02-personalattendance-index-attendance-calendar.png) |
| IT | PersonalAttendance/Index — attendance-calendar | `/PersonalAttendance` | [mobile](mobile/actor-02-personalattendance-index-attendance-calendar.png) |
| IT | PersonalAttendance/Index — default | `/PersonalAttendance/Index?year=2026&month=12` | [desktop](desktop/actor-02-personalattendance-index-default-default.png) · [laptop](laptop/actor-02-personalattendance-index-default-default.png) · [mobile](mobile/actor-02-personalattendance-index-default-default.png) |
| SuperAdmin | Position/Create — default | `/Position/Create` | [desktop](desktop/actor-01-position-create-default-default.png) · [laptop](laptop/actor-01-position-create-default-default.png) · [mobile](mobile/actor-01-position-create-default-default.png) |
| IT | Position/Create — default | `/Position/Create` | [desktop](desktop/actor-02-position-create-default-default.png) · [laptop](laptop/actor-02-position-create-default-default.png) · [mobile](mobile/actor-02-position-create-default-default.png) |
| SuperAdmin | Position/Details — details | `/Position/Details?id={id}` | [desktop](desktop/actor-01-position-details-details-default.png) · [laptop](laptop/actor-01-position-details-details-default.png) · [mobile](mobile/actor-01-position-details-details-default.png) |
| IT | Position/Details — details | `/Position/Details?id={id}` | [desktop](desktop/actor-02-position-details-details-default.png) · [laptop](laptop/actor-02-position-details-details-default.png) · [mobile](mobile/actor-02-position-details-details-default.png) |
| SuperAdmin | Position/Edit — existing | `/Position/Edit?id={id}` | [desktop](desktop/actor-01-position-edit-existing-default.png) · [laptop](laptop/actor-01-position-edit-existing-default.png) · [mobile](mobile/actor-01-position-edit-existing-default.png) |
| IT | Position/Edit — existing | `/Position/Edit?id={id}` | [desktop](desktop/actor-02-position-edit-existing-default.png) · [laptop](laptop/actor-02-position-edit-existing-default.png) · [mobile](mobile/actor-02-position-edit-existing-default.png) |
| SuperAdmin | Position/Index — default | `/Position/Index` | [desktop](desktop/actor-01-position-index-default-default.png) · [laptop](laptop/actor-01-position-index-default-default.png) · [mobile](mobile/actor-01-position-index-default-default.png) |
| IT | Position/Index — default | `/Position/Index` | [desktop](desktop/actor-02-position-index-default-default.png) · [laptop](laptop/actor-02-position-index-default-default.png) · [mobile](mobile/actor-02-position-index-default-default.png) |
| SuperAdmin | SalarySettings/Detail — interaction-detail | `/SalarySettings` | [desktop](desktop/actor-01-salarysettings-detail-interaction-detail-modal.png) · [laptop](laptop/actor-01-salarysettings-detail-interaction-detail-modal.png) · [mobile](mobile/actor-01-salarysettings-detail-interaction-detail-modal.png) |
| SuperAdmin | SalarySettings/Import — interactive-import | `/SalarySettings` | [desktop](desktop/actor-01-salarysettings-import-interactive-import-modal.png) · [laptop](laptop/actor-01-salarysettings-import-interactive-import-modal.png) · [mobile](mobile/actor-01-salarysettings-import-interactive-import-modal.png) |
| SuperAdmin | SalarySettings/Index — default | `/SalarySettings/Index?branchId={id}` | [desktop](desktop/actor-01-salarysettings-index-default-default.png) · [laptop](laptop/actor-01-salarysettings-index-default-default.png) · [mobile](mobile/actor-01-salarysettings-index-default-default.png) |
| SuperAdmin | SalarySettings/Index — default-bottom | `/SalarySettings/Index?branchId={id}` | [desktop](desktop/actor-01-salarysettings-index-default-bottom.png) |
| SuperAdmin | SalarySettings/Index — default-bottom | `/SalarySettings/Index?branchId={id}` | [laptop](laptop/actor-01-salarysettings-index-default-bottom.png) |
| SuperAdmin | SalarySettings/Index — default-bottom | `/SalarySettings/Index?branchId={id}` | [mobile](mobile/actor-01-salarysettings-index-default-bottom.png) |
| SuperAdmin | SalarySettings/Index — empty-filter | `/SalarySettings/Index?branchId={id}` | [desktop](desktop/actor-01-salarysettings-index-default-empty-filter.png) · [laptop](laptop/actor-01-salarysettings-index-default-empty-filter.png) · [mobile](mobile/actor-01-salarysettings-index-default-empty-filter.png) |
| SuperAdmin | Sidebar/Collapse — collapsed | `/` | [desktop](desktop/actor-01-sidebar-collapse-collapsed.png) |
| SuperAdmin | Sidebar/Collapse — collapsed | `/` | [laptop](laptop/actor-01-sidebar-collapse-collapsed.png) |
| IT | Sidebar/Collapse — collapsed | `/` | [desktop](desktop/actor-02-sidebar-collapse-collapsed.png) |
| IT | Sidebar/Collapse — collapsed | `/` | [laptop](laptop/actor-02-sidebar-collapse-collapsed.png) |
| SuperAdmin | Sidebar/Group — group-1 | `/` | [desktop](desktop/actor-01-sidebar-group-group-1.png) |
| SuperAdmin | Sidebar/Group — group-1 | `/` | [laptop](laptop/actor-01-sidebar-group-group-1.png) |
| SuperAdmin | Sidebar/Group — group-1 | `/` | [mobile](mobile/actor-01-sidebar-group-group-1.png) |
| SuperAdmin | Sidebar/Group — group-10 | `/` | [desktop](desktop/actor-01-sidebar-group-group-10.png) |
| SuperAdmin | Sidebar/Group — group-10 | `/` | [laptop](laptop/actor-01-sidebar-group-group-10.png) |
| SuperAdmin | Sidebar/Group — group-10 | `/` | [mobile](mobile/actor-01-sidebar-group-group-10.png) |
| SuperAdmin | Sidebar/Group — group-11 | `/` | [desktop](desktop/actor-01-sidebar-group-group-11.png) |
| SuperAdmin | Sidebar/Group — group-11 | `/` | [laptop](laptop/actor-01-sidebar-group-group-11.png) |
| SuperAdmin | Sidebar/Group — group-11 | `/` | [mobile](mobile/actor-01-sidebar-group-group-11.png) |
| SuperAdmin | Sidebar/Group — group-12 | `/` | [desktop](desktop/actor-01-sidebar-group-group-12.png) |
| SuperAdmin | Sidebar/Group — group-12 | `/` | [laptop](laptop/actor-01-sidebar-group-group-12.png) |
| SuperAdmin | Sidebar/Group — group-12 | `/` | [mobile](mobile/actor-01-sidebar-group-group-12.png) |
| SuperAdmin | Sidebar/Group — group-13 | `/` | [desktop](desktop/actor-01-sidebar-group-group-13.png) |
| SuperAdmin | Sidebar/Group — group-13 | `/` | [laptop](laptop/actor-01-sidebar-group-group-13.png) |
| SuperAdmin | Sidebar/Group — group-13 | `/` | [mobile](mobile/actor-01-sidebar-group-group-13.png) |
| SuperAdmin | Sidebar/Group — group-2 | `/` | [desktop](desktop/actor-01-sidebar-group-group-2.png) |
| SuperAdmin | Sidebar/Group — group-2 | `/` | [laptop](laptop/actor-01-sidebar-group-group-2.png) |
| SuperAdmin | Sidebar/Group — group-2 | `/` | [mobile](mobile/actor-01-sidebar-group-group-2.png) |
| SuperAdmin | Sidebar/Group — group-3 | `/` | [desktop](desktop/actor-01-sidebar-group-group-3.png) |
| SuperAdmin | Sidebar/Group — group-3 | `/` | [laptop](laptop/actor-01-sidebar-group-group-3.png) |
| SuperAdmin | Sidebar/Group — group-3 | `/` | [mobile](mobile/actor-01-sidebar-group-group-3.png) |
| SuperAdmin | Sidebar/Group — group-4 | `/` | [desktop](desktop/actor-01-sidebar-group-group-4.png) |
| SuperAdmin | Sidebar/Group — group-4 | `/` | [laptop](laptop/actor-01-sidebar-group-group-4.png) |
| SuperAdmin | Sidebar/Group — group-4 | `/` | [mobile](mobile/actor-01-sidebar-group-group-4.png) |
| SuperAdmin | Sidebar/Group — group-5 | `/` | [desktop](desktop/actor-01-sidebar-group-group-5.png) |
| SuperAdmin | Sidebar/Group — group-5 | `/` | [laptop](laptop/actor-01-sidebar-group-group-5.png) |
| SuperAdmin | Sidebar/Group — group-5 | `/` | [mobile](mobile/actor-01-sidebar-group-group-5.png) |
| SuperAdmin | Sidebar/Group — group-6 | `/` | [desktop](desktop/actor-01-sidebar-group-group-6.png) |
| SuperAdmin | Sidebar/Group — group-6 | `/` | [laptop](laptop/actor-01-sidebar-group-group-6.png) |
| SuperAdmin | Sidebar/Group — group-6 | `/` | [mobile](mobile/actor-01-sidebar-group-group-6.png) |
| SuperAdmin | Sidebar/Group — group-7 | `/` | [desktop](desktop/actor-01-sidebar-group-group-7.png) |
| SuperAdmin | Sidebar/Group — group-7 | `/` | [laptop](laptop/actor-01-sidebar-group-group-7.png) |
| SuperAdmin | Sidebar/Group — group-7 | `/` | [mobile](mobile/actor-01-sidebar-group-group-7.png) |
| SuperAdmin | Sidebar/Group — group-8 | `/` | [desktop](desktop/actor-01-sidebar-group-group-8.png) |
| SuperAdmin | Sidebar/Group — group-8 | `/` | [laptop](laptop/actor-01-sidebar-group-group-8.png) |
| SuperAdmin | Sidebar/Group — group-8 | `/` | [mobile](mobile/actor-01-sidebar-group-group-8.png) |
| SuperAdmin | Sidebar/Group — group-9 | `/` | [desktop](desktop/actor-01-sidebar-group-group-9.png) |
| SuperAdmin | Sidebar/Group — group-9 | `/` | [laptop](laptop/actor-01-sidebar-group-group-9.png) |
| SuperAdmin | Sidebar/Group — group-9 | `/` | [mobile](mobile/actor-01-sidebar-group-group-9.png) |
| IT | Sidebar/Group — group-1 | `/` | [desktop](desktop/actor-02-sidebar-group-group-1.png) |
| IT | Sidebar/Group — group-1 | `/` | [laptop](laptop/actor-02-sidebar-group-group-1.png) |
| IT | Sidebar/Group — group-1 | `/` | [mobile](mobile/actor-02-sidebar-group-group-1.png) |
| IT | Sidebar/Group — group-10 | `/` | [desktop](desktop/actor-02-sidebar-group-group-10.png) |
| IT | Sidebar/Group — group-10 | `/` | [laptop](laptop/actor-02-sidebar-group-group-10.png) |
| IT | Sidebar/Group — group-10 | `/` | [mobile](mobile/actor-02-sidebar-group-group-10.png) |
| IT | Sidebar/Group — group-11 | `/` | [desktop](desktop/actor-02-sidebar-group-group-11.png) |
| IT | Sidebar/Group — group-11 | `/` | [laptop](laptop/actor-02-sidebar-group-group-11.png) |
| IT | Sidebar/Group — group-11 | `/` | [mobile](mobile/actor-02-sidebar-group-group-11.png) |
| IT | Sidebar/Group — group-12 | `/` | [desktop](desktop/actor-02-sidebar-group-group-12.png) |
| IT | Sidebar/Group — group-12 | `/` | [laptop](laptop/actor-02-sidebar-group-group-12.png) |
| IT | Sidebar/Group — group-12 | `/` | [mobile](mobile/actor-02-sidebar-group-group-12.png) |
| IT | Sidebar/Group — group-13 | `/` | [desktop](desktop/actor-02-sidebar-group-group-13.png) |
| IT | Sidebar/Group — group-13 | `/` | [laptop](laptop/actor-02-sidebar-group-group-13.png) |
| IT | Sidebar/Group — group-13 | `/` | [mobile](mobile/actor-02-sidebar-group-group-13.png) |
| IT | Sidebar/Group — group-14 | `/` | [desktop](desktop/actor-02-sidebar-group-group-14.png) |
| IT | Sidebar/Group — group-14 | `/` | [laptop](laptop/actor-02-sidebar-group-group-14.png) |
| IT | Sidebar/Group — group-14 | `/` | [mobile](mobile/actor-02-sidebar-group-group-14.png) |
| IT | Sidebar/Group — group-2 | `/` | [desktop](desktop/actor-02-sidebar-group-group-2.png) |
| IT | Sidebar/Group — group-2 | `/` | [laptop](laptop/actor-02-sidebar-group-group-2.png) |
| IT | Sidebar/Group — group-2 | `/` | [mobile](mobile/actor-02-sidebar-group-group-2.png) |
| IT | Sidebar/Group — group-3 | `/` | [desktop](desktop/actor-02-sidebar-group-group-3.png) |
| IT | Sidebar/Group — group-3 | `/` | [laptop](laptop/actor-02-sidebar-group-group-3.png) |
| IT | Sidebar/Group — group-3 | `/` | [mobile](mobile/actor-02-sidebar-group-group-3.png) |
| IT | Sidebar/Group — group-4 | `/` | [desktop](desktop/actor-02-sidebar-group-group-4.png) |
| IT | Sidebar/Group — group-4 | `/` | [laptop](laptop/actor-02-sidebar-group-group-4.png) |
| IT | Sidebar/Group — group-4 | `/` | [mobile](mobile/actor-02-sidebar-group-group-4.png) |
| IT | Sidebar/Group — group-5 | `/` | [desktop](desktop/actor-02-sidebar-group-group-5.png) |
| IT | Sidebar/Group — group-5 | `/` | [laptop](laptop/actor-02-sidebar-group-group-5.png) |
| IT | Sidebar/Group — group-5 | `/` | [mobile](mobile/actor-02-sidebar-group-group-5.png) |
| IT | Sidebar/Group — group-6 | `/` | [desktop](desktop/actor-02-sidebar-group-group-6.png) |
| IT | Sidebar/Group — group-6 | `/` | [laptop](laptop/actor-02-sidebar-group-group-6.png) |
| IT | Sidebar/Group — group-6 | `/` | [mobile](mobile/actor-02-sidebar-group-group-6.png) |
| IT | Sidebar/Group — group-7 | `/` | [desktop](desktop/actor-02-sidebar-group-group-7.png) |
| IT | Sidebar/Group — group-7 | `/` | [laptop](laptop/actor-02-sidebar-group-group-7.png) |
| IT | Sidebar/Group — group-7 | `/` | [mobile](mobile/actor-02-sidebar-group-group-7.png) |
| IT | Sidebar/Group — group-8 | `/` | [desktop](desktop/actor-02-sidebar-group-group-8.png) |
| IT | Sidebar/Group — group-8 | `/` | [laptop](laptop/actor-02-sidebar-group-group-8.png) |
| IT | Sidebar/Group — group-8 | `/` | [mobile](mobile/actor-02-sidebar-group-group-8.png) |
| IT | Sidebar/Group — group-9 | `/` | [desktop](desktop/actor-02-sidebar-group-group-9.png) |
| IT | Sidebar/Group — group-9 | `/` | [laptop](laptop/actor-02-sidebar-group-group-9.png) |
| IT | Sidebar/Group — group-9 | `/` | [mobile](mobile/actor-02-sidebar-group-group-9.png) |
| SuperAdmin | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [desktop](desktop/actor-01-sidebar-expanded.png) |
| SuperAdmin | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [laptop](laptop/actor-01-sidebar-expanded.png) |
| SuperAdmin | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [mobile](mobile/actor-01-sidebar-expanded.png) |
| IT | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [desktop](desktop/actor-02-sidebar-expanded.png) |
| IT | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [laptop](laptop/actor-02-sidebar-expanded.png) |
| IT | Sidebar/Navigation — expanded | `/Home/Index?branchId={id}` | [mobile](mobile/actor-02-sidebar-expanded.png) |
| IT | WorkManagement/Details — render-failure | `/WorkManagement/Details/{id}` | [desktop](desktop/actor-02-workmanagement-details-render-failure-actual-error-panel.png) · [laptop](laptop/actor-02-workmanagement-details-render-failure-actual-error-panel.png) · [mobile](mobile/actor-02-workmanagement-details-render-failure-actual-error-panel.png) |
| SuperAdmin | WorkManagement/Index — default | `/WorkManagement/Index` | [desktop](desktop/actor-01-workmanagement-index-default-default.png) · [laptop](laptop/actor-01-workmanagement-index-default-default.png) · [mobile](mobile/actor-01-workmanagement-index-default-default.png) |
| SuperAdmin | WorkManagement/Index — empty-filter | `/WorkManagement/Index` | [desktop](desktop/actor-01-workmanagement-index-default-empty-filter.png) · [laptop](laptop/actor-01-workmanagement-index-default-empty-filter.png) · [mobile](mobile/actor-01-workmanagement-index-default-empty-filter.png) |
| SuperAdmin | WorkManagement/Index — tab-all | `/WorkManagement?tab=all` | [desktop](desktop/actor-01-workmanagement-index-tab-all-default.png) · [laptop](laptop/actor-01-workmanagement-index-tab-all-default.png) · [mobile](mobile/actor-01-workmanagement-index-tab-all-default.png) |
| SuperAdmin | WorkManagement/Index — tab-employees | `/WorkManagement?tab=employees` | [desktop](desktop/actor-01-workmanagement-index-tab-employees-default.png) · [laptop](laptop/actor-01-workmanagement-index-tab-employees-default.png) · [mobile](mobile/actor-01-workmanagement-index-tab-employees-default.png) |
| SuperAdmin | WorkManagement/Index — tab-groups | `/WorkManagement?tab=groups` | [desktop](desktop/actor-01-workmanagement-index-tab-groups-default.png) · [laptop](laptop/actor-01-workmanagement-index-tab-groups-default.png) · [mobile](mobile/actor-01-workmanagement-index-tab-groups-default.png) |
| SuperAdmin | WorkManagement/Index — tab-overview | `/WorkManagement?tab=overview` | [desktop](desktop/actor-01-workmanagement-index-tab-overview-default.png) · [laptop](laptop/actor-01-workmanagement-index-tab-overview-default.png) · [mobile](mobile/actor-01-workmanagement-index-tab-overview-default.png) |
| IT | WorkManagement/Index — default | `/WorkManagement/Index` | [desktop](desktop/actor-02-workmanagement-index-default-default.png) · [laptop](laptop/actor-02-workmanagement-index-default-default.png) · [mobile](mobile/actor-02-workmanagement-index-default-default.png) |
| IT | WorkManagement/Index — empty-filter | `/WorkManagement/Index` | [desktop](desktop/actor-02-workmanagement-index-default-empty-filter.png) · [laptop](laptop/actor-02-workmanagement-index-default-empty-filter.png) · [mobile](mobile/actor-02-workmanagement-index-default-empty-filter.png) |
| IT | WorkManagement/Index — tab-all | `/WorkManagement?tab=all` | [desktop](desktop/actor-02-workmanagement-index-tab-all-default.png) · [laptop](laptop/actor-02-workmanagement-index-tab-all-default.png) · [mobile](mobile/actor-02-workmanagement-index-tab-all-default.png) |
| IT | WorkManagement/Index — tab-employees | `/WorkManagement?tab=employees` | [desktop](desktop/actor-02-workmanagement-index-tab-employees-default.png) · [laptop](laptop/actor-02-workmanagement-index-tab-employees-default.png) · [mobile](mobile/actor-02-workmanagement-index-tab-employees-default.png) |
| IT | WorkManagement/Index — tab-groups | `/WorkManagement?tab=groups` | [desktop](desktop/actor-02-workmanagement-index-tab-groups-default.png) · [laptop](laptop/actor-02-workmanagement-index-tab-groups-default.png) · [mobile](mobile/actor-02-workmanagement-index-tab-groups-default.png) |
| IT | WorkManagement/Index — tab-overview | `/WorkManagement?tab=overview` | [desktop](desktop/actor-02-workmanagement-index-tab-overview-default.png) · [laptop](laptop/actor-02-workmanagement-index-tab-overview-default.png) · [mobile](mobile/actor-02-workmanagement-index-tab-overview-default.png) |
| IT | WorkReports/Index — default | `/WorkReports/Index` | [desktop](desktop/actor-02-workreports-index-default-default.png) · [laptop](laptop/actor-02-workreports-index-default-default.png) · [mobile](mobile/actor-02-workreports-index-default-default.png) |
| IT | WorkReports/Index — management-report | `/WorkReports?mode=management` | [desktop](desktop/actor-02-workreports-index-management-report-default.png) · [laptop](laptop/actor-02-workreports-index-management-report-default.png) · [mobile](mobile/actor-02-workreports-index-management-report-default.png) |
| IT | WorkReports/Index — personal-report | `/WorkReports?mode=personal` | [desktop](desktop/actor-02-workreports-index-personal-report-default.png) · [laptop](laptop/actor-02-workreports-index-personal-report-default.png) · [mobile](mobile/actor-02-workreports-index-personal-report-default.png) |
| IT | WorkRequests/Create — default | `/WorkRequests/Create?kind=Leave` | [desktop](desktop/actor-02-workrequests-create-default-default.png) · [laptop](laptop/actor-02-workrequests-create-default-default.png) · [mobile](mobile/actor-02-workrequests-create-default-default.png) |
| IT | WorkRequests/Create — default-bottom | `/WorkRequests/Create?kind=Leave` | [mobile](mobile/actor-02-workrequests-create-default-bottom.png) |
| IT | WorkRequests/Create — overtime-form | `/WorkRequests/Create?kind=Overtime` | [desktop](desktop/actor-02-workrequests-create-overtime-form-default.png) · [laptop](laptop/actor-02-workrequests-create-overtime-form-default.png) · [mobile](mobile/actor-02-workrequests-create-overtime-form-default.png) |
| IT | WorkRequests/Create — overtime-form-bottom | `/WorkRequests/Create?kind=Overtime` | [laptop](laptop/actor-02-workrequests-create-overtime-form-bottom.png) |
| IT | WorkRequests/Create — overtime-form-bottom | `/WorkRequests/Create?kind=Overtime` | [mobile](mobile/actor-02-workrequests-create-overtime-form-bottom.png) |
| IT | WorkRequests/Index — default | `/WorkRequests/Index?kind=Leave&branchId={id}` | [desktop](desktop/actor-02-workrequests-index-default-default.png) · [laptop](laptop/actor-02-workrequests-index-default-default.png) · [mobile](mobile/actor-02-workrequests-index-default-default.png) |
| IT | WorkRequests/Index — overtime-list | `/WorkRequests?kind=Overtime` | [desktop](desktop/actor-02-workrequests-index-overtime-list-default.png) · [laptop](laptop/actor-02-workrequests-index-overtime-list-default.png) · [mobile](mobile/actor-02-workrequests-index-overtime-list-default.png) |
| SuperAdmin | WorkRequests/OvertimeReport — default | `/WorkRequests/OvertimeReport` | [desktop](desktop/actor-01-workrequests-overtimereport-default-default.png) · [laptop](laptop/actor-01-workrequests-overtimereport-default-default.png) · [mobile](mobile/actor-01-workrequests-overtimereport-default-default.png) |
| IT | WorkRequests/OvertimeReport — default | `/WorkRequests/OvertimeReport` | [desktop](desktop/actor-02-workrequests-overtimereport-default-default.png) · [laptop](laptop/actor-02-workrequests-overtimereport-default-default.png) · [mobile](mobile/actor-02-workrequests-overtimereport-default-default.png) |
| SuperAdmin | WorkSchedule/Assign — interaction-assign | `/WorkSchedule` | [desktop](desktop/actor-01-workschedule-assign-interaction-assign-modal.png) · [laptop](laptop/actor-01-workschedule-assign-interaction-assign-modal.png) · [mobile](mobile/actor-01-workschedule-assign-interaction-assign-modal.png) |
| IT | WorkSchedule/Assign — interaction-assign | `/WorkSchedule` | [desktop](desktop/actor-02-workschedule-assign-interaction-assign-modal.png) · [laptop](laptop/actor-02-workschedule-assign-interaction-assign-modal.png) · [mobile](mobile/actor-02-workschedule-assign-interaction-assign-modal.png) |
| SuperAdmin | WorkSchedule/History — default | `/WorkSchedule/History` | [desktop](desktop/actor-01-workschedule-history-default-default.png) · [laptop](laptop/actor-01-workschedule-history-default-default.png) · [mobile](mobile/actor-01-workschedule-history-default-default.png) |
| SuperAdmin | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [desktop](desktop/actor-01-workschedule-history-default-bottom.png) |
| SuperAdmin | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [laptop](laptop/actor-01-workschedule-history-default-bottom.png) |
| SuperAdmin | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [mobile](mobile/actor-01-workschedule-history-default-bottom.png) |
| IT | WorkSchedule/History — default | `/WorkSchedule/History` | [desktop](desktop/actor-02-workschedule-history-default-default.png) · [laptop](laptop/actor-02-workschedule-history-default-default.png) · [mobile](mobile/actor-02-workschedule-history-default-default.png) |
| IT | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [desktop](desktop/actor-02-workschedule-history-default-bottom.png) |
| IT | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [laptop](laptop/actor-02-workschedule-history-default-bottom.png) |
| IT | WorkSchedule/History — default-bottom | `/WorkSchedule/History` | [mobile](mobile/actor-02-workschedule-history-default-bottom.png) |
| SuperAdmin | WorkSchedule/Index — default | `/WorkSchedule/Index?branchId={id}` | [desktop](desktop/actor-01-workschedule-index-default-default.png) · [laptop](laptop/actor-01-workschedule-index-default-default.png) · [mobile](mobile/actor-01-workschedule-index-default-default.png) |
| SuperAdmin | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [desktop](desktop/actor-01-workschedule-index-default-bottom.png) |
| SuperAdmin | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [laptop](laptop/actor-01-workschedule-index-default-bottom.png) |
| SuperAdmin | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [mobile](mobile/actor-01-workschedule-index-default-bottom.png) |
| SuperAdmin | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [desktop](desktop/actor-01-workschedule-index-schedule-grid.png) |
| SuperAdmin | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [laptop](laptop/actor-01-workschedule-index-schedule-grid.png) |
| SuperAdmin | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [mobile](mobile/actor-01-workschedule-index-schedule-grid.png) |
| IT | WorkSchedule/Index — default | `/WorkSchedule/Index?branchId={id}` | [desktop](desktop/actor-02-workschedule-index-default-default.png) · [laptop](laptop/actor-02-workschedule-index-default-default.png) · [mobile](mobile/actor-02-workschedule-index-default-default.png) |
| IT | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [desktop](desktop/actor-02-workschedule-index-default-bottom.png) |
| IT | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [laptop](laptop/actor-02-workschedule-index-default-bottom.png) |
| IT | WorkSchedule/Index — default-bottom | `/WorkSchedule/Index?branchId={id}` | [mobile](mobile/actor-02-workschedule-index-default-bottom.png) |
| IT | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [desktop](desktop/actor-02-workschedule-index-schedule-grid.png) |
| IT | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [laptop](laptop/actor-02-workschedule-index-schedule-grid.png) |
| IT | WorkSchedule/Index — schedule-grid | `/WorkSchedule` | [mobile](mobile/actor-02-workschedule-index-schedule-grid.png) |
| SuperAdmin | WorkSchedulePattern/Edit — default | `/WorkSchedulePattern/Edit` | [desktop](desktop/actor-01-workschedulepattern-edit-default-default.png) · [laptop](laptop/actor-01-workschedulepattern-edit-default-default.png) · [mobile](mobile/actor-01-workschedulepattern-edit-default-default.png) |
| SuperAdmin | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [desktop](desktop/actor-01-workschedulepattern-edit-default-bottom.png) |
| SuperAdmin | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [laptop](laptop/actor-01-workschedulepattern-edit-default-bottom.png) |
| SuperAdmin | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [mobile](mobile/actor-01-workschedulepattern-edit-default-bottom.png) |
| SuperAdmin | WorkSchedulePattern/Edit — interactive-edit | `/WorkSchedulePattern` | [desktop](desktop/actor-01-workschedulepattern-edit-interactive-edit-modal.png) · [laptop](laptop/actor-01-workschedulepattern-edit-interactive-edit-modal.png) · [mobile](mobile/actor-01-workschedulepattern-edit-interactive-edit-modal.png) |
| IT | WorkSchedulePattern/Edit — default | `/WorkSchedulePattern/Edit` | [desktop](desktop/actor-02-workschedulepattern-edit-default-default.png) · [laptop](laptop/actor-02-workschedulepattern-edit-default-default.png) · [mobile](mobile/actor-02-workschedulepattern-edit-default-default.png) |
| IT | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [desktop](desktop/actor-02-workschedulepattern-edit-default-bottom.png) |
| IT | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [laptop](laptop/actor-02-workschedulepattern-edit-default-bottom.png) |
| IT | WorkSchedulePattern/Edit — default-bottom | `/WorkSchedulePattern/Edit` | [mobile](mobile/actor-02-workschedulepattern-edit-default-bottom.png) |
| IT | WorkSchedulePattern/Edit — interactive-edit | `/WorkSchedulePattern` | [desktop](desktop/actor-02-workschedulepattern-edit-interactive-edit-modal.png) · [laptop](laptop/actor-02-workschedulepattern-edit-interactive-edit-modal.png) · [mobile](mobile/actor-02-workschedulepattern-edit-interactive-edit-modal.png) |
| SuperAdmin | WorkSchedulePattern/Index — default | `/WorkSchedulePattern/Index` | [desktop](desktop/actor-01-workschedulepattern-index-default-default.png) · [laptop](laptop/actor-01-workschedulepattern-index-default-default.png) · [mobile](mobile/actor-01-workschedulepattern-index-default-default.png) |
| IT | WorkSchedulePattern/Index — default | `/WorkSchedulePattern/Index` | [desktop](desktop/actor-02-workschedulepattern-index-default-default.png) · [laptop](laptop/actor-02-workschedulepattern-index-default-default.png) · [mobile](mobile/actor-02-workschedulepattern-index-default-default.png) |
| SuperAdmin | WorkShift/Edit — default | `/WorkShift/Edit` | [desktop](desktop/actor-01-workshift-edit-default-default.png) · [laptop](laptop/actor-01-workshift-edit-default-default.png) · [mobile](mobile/actor-01-workshift-edit-default-default.png) |
| SuperAdmin | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [desktop](desktop/actor-01-workshift-edit-default-bottom.png) |
| SuperAdmin | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [laptop](laptop/actor-01-workshift-edit-default-bottom.png) |
| SuperAdmin | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [mobile](mobile/actor-01-workshift-edit-default-bottom.png) |
| SuperAdmin | WorkShift/Edit — interactive-edit | `/WorkShift` | [desktop](desktop/actor-01-workshift-edit-interactive-edit-modal.png) · [laptop](laptop/actor-01-workshift-edit-interactive-edit-modal.png) · [mobile](mobile/actor-01-workshift-edit-interactive-edit-modal.png) |
| IT | WorkShift/Edit — default | `/WorkShift/Edit` | [desktop](desktop/actor-02-workshift-edit-default-default.png) · [laptop](laptop/actor-02-workshift-edit-default-default.png) · [mobile](mobile/actor-02-workshift-edit-default-default.png) |
| IT | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [desktop](desktop/actor-02-workshift-edit-default-bottom.png) |
| IT | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [laptop](laptop/actor-02-workshift-edit-default-bottom.png) |
| IT | WorkShift/Edit — default-bottom | `/WorkShift/Edit` | [mobile](mobile/actor-02-workshift-edit-default-bottom.png) |
| IT | WorkShift/Edit — interactive-edit | `/WorkShift` | [desktop](desktop/actor-02-workshift-edit-interactive-edit-modal.png) · [laptop](laptop/actor-02-workshift-edit-interactive-edit-modal.png) · [mobile](mobile/actor-02-workshift-edit-interactive-edit-modal.png) |
| SuperAdmin | WorkShift/Index — default | `/WorkShift/Index?branchId={id}` | [desktop](desktop/actor-01-workshift-index-default-default.png) · [laptop](laptop/actor-01-workshift-index-default-default.png) · [mobile](mobile/actor-01-workshift-index-default-default.png) |
| SuperAdmin | WorkShift/Index — empty-filter | `/WorkShift/Index?branchId={id}` | [desktop](desktop/actor-01-workshift-index-default-empty-filter.png) · [laptop](laptop/actor-01-workshift-index-default-empty-filter.png) · [mobile](mobile/actor-01-workshift-index-default-empty-filter.png) |
| IT | WorkShift/Index — default | `/WorkShift/Index?branchId={id}` | [desktop](desktop/actor-02-workshift-index-default-default.png) · [laptop](laptop/actor-02-workshift-index-default-default.png) · [mobile](mobile/actor-02-workshift-index-default-default.png) |
| IT | WorkShift/Index — empty-filter | `/WorkShift/Index?branchId={id}` | [desktop](desktop/actor-02-workshift-index-default-empty-filter.png) · [laptop](laptop/actor-02-workshift-index-default-empty-filter.png) · [mobile](mobile/actor-02-workshift-index-default-empty-filter.png) |
| IT | Workspaces/Create — interactive-create | `/MyWork` | [desktop](desktop/actor-02-workspaces-create-interactive-create-modal.png) · [laptop](laptop/actor-02-workspaces-create-interactive-create-modal.png) · [mobile](mobile/actor-02-workspaces-create-interactive-create-modal.png) |
| IT | Workspaces/Metadata — default | `/Workspaces/Metadata?id={id}` | [desktop](desktop/actor-02-workspaces-metadata-default-default.png) · [laptop](laptop/actor-02-workspaces-metadata-default-default.png) · [mobile](mobile/actor-02-workspaces-metadata-default-default.png) |
| IT | Workspaces/Settings — workspace-settings | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-workspaces-settings-workspace-settings-modal.png) · [laptop](laptop/actor-02-workspaces-settings-workspace-settings-modal.png) · [mobile](mobile/actor-02-workspaces-settings-workspace-settings-modal.png) |
| IT | Workspaces/Settings — workspace-settings-tab-ws-tab-general | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-general.png) · [laptop](laptop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-general.png) · [mobile](mobile/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-general.png) |
| IT | Workspaces/Settings — workspace-settings-tab-ws-tab-members | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-members.png) · [laptop](laptop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-members.png) · [mobile](mobile/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-members.png) |
| IT | Workspaces/Settings — workspace-settings-tab-ws-tab-permissions | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-permissions.png) · [laptop](laptop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-permissions.png) · [mobile](mobile/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-permissions.png) |
| IT | Workspaces/Settings — workspace-settings-tab-ws-tab-workflow | `/MyWork?space=shared&workspaceId={id}` | [desktop](desktop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-workflow.png) · [laptop](laptop/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-workflow.png) · [mobile](mobile/actor-02-workspaces-settings-workspace-settings-modal-tab-ws-tab-workflow.png) |

## 6. Tệp bàn giao

- `desktop/`, `laptop/`, `mobile/`: chỉ ảnh cuối đã che; không chứa ảnh gốc.
- `capture_index.csv` / `.json`: danh mục đầy đủ cả ảnh thành công, modal/tab và trường hợp không mở được; JSON có metadata đo responsive.
- `route_inventory.json` và `route_coverage.csv`: toàn bộ 443 MVC action, HTTP method, route, tham số và kết quả đối chiếu.
- `view_inventory.json` và `view_coverage.csv`: toàn bộ 260 view, phân biệt view trang, partial/layout, nguồn liên quan và trường hợp chưa render độc lập.
- `source_inventory.json`: số nguồn MVC/model/service/view/JS/CSS đã quét.
- `findings.json` và các JSON probe: lỗi ưu tiên và chứng cứ đã rút gọn, không có id người thật/token.
- `UI_REVIEW.zip`: đóng gói các tệp trên, không bao gồm chính ZIP để tránh lồng đệ quy.

**Không commit/push. Không sửa lỗi UI-01 hoặc các đề xuất UI/UX trong gói này.**
