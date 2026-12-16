# Kích hoạt giao diện cấu hình Quy trình duyệt — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Đã bật SchemaReady trên production theo phê duyệt. Package vẫn `2026.12.04.1`, không build/phát hành lại, không Apply/migration/cleanup, không sửa journal hoặc cấp quyền. Dừng tại bước để người dùng tự thiết lập người duyệt; chưa bật loại đơn nào.

## Trạng thái host và thời gian restart

Đọc môi trường thật của PID website trước và sau: SchemaReady false → true; LEAVE, OVERTIME, ATTENDANCE_EXPLANATION, PROFILE_CHANGE đều giữ Enabled=false. Environment Production. Cấu hình nằm ngoài package tại `C:\Users\hoang\AppData\Local\NhatTanHRM\ProductionOps\2026.12.04.1\host-environment.json`, kế thừa ACL hạn chế của thư mục ops; không in secret vào báo cáo. Có `Start-Website.ps1` cùng thư mục để operator nạp lại cấu hình host ở lần khởi động sau, chạy cùng Windows identity HOANG\hoang. Không thêm service/task/hosting mới.

Website PID 10044 được dừng riêng bằng Stop-Process và khởi động cùng Kestrel/identity/đường dẫn/URL/cấu hình cũ, chỉ đổi SchemaReady. PID mới 27248, nghe 7189/5057. Đây là stop process, không coi là chứng minh graceful drain các request đang chạy. Cửa sổ đo từ trước lệnh dừng đến GET login HTTP 200 có antiforgery: **6,003 giây**, polling 250 ms, kiểm tra loopback; chưa đo gián đoạn qua mạng bên ngoài. Không cần restart lần nữa.

Worker giữ nguyên PID 34848 và cổng 7660/7661. Không sửa/dừng/restart Worker hoặc SQL Server. Việc process/cổng còn hoạt động không thay thế bằng chứng end-to-end từng sự kiện thiết bị trong khoảng restart; lượt này không phát sinh sự kiện chấm công giả.

Sau restart: verify-package PASS, PackageHash vẫn `E0CB38C81E1FF39398C95E2D1A44F1303475CD6DB22C9C793F2B3385785A95A4`; verify-startup STARTUP_PASS. Đăng nhập SuperAdmin thật và trang cấu hình/inbox thành công. Không ghi health mới thay cho kiểm tra nghiệp vụ.

## Quyền hiện có

SuperAdmin singleton là tài khoản admin đang hoạt động, không liên kết EmployeeID. Đã đăng nhập kiểm tra bằng tài khoản này. Không đổi mật khẩu, liên kết nhân viên hoặc quyền của tài khoản.

| Nhóm quyền | Hiện trạng đọc từ database |
|---|---|
| ApprovalWorkflows.View/Edit/Reassign | Cả ba active; chưa có default grant, role grant hoặc user override. SuperAdmin có quyền theo cơ chế hiện có. |
| Leave.View/Approve/Reject/Download | Active, đã cấp cho vai trò Hành chính nhân sự và IT. |
| Overtime.View/Approve/Reject/Download | Active, đã cấp cho vai trò Hành chính nhân sự và IT. |
| AttendanceExplanation.View/Approve/Reject/Download | Active, chưa có default/role/user grant. Cần người dùng cấp cho reviewer dự định sử dụng. |
| ProfileChanges.View/Approve/Reject | Active, role grants cho Hành chính nhân sự và Trưởng bộ phận; có hai user allow cho mỗi quyền. |
| ProfileChanges.Download | Không có permission riêng trong catalog hiện tại; không tự thêm quyền mới. |

Đây là inventory grant và kiểm tra SuperAdmin thực tế, không khẳng định mọi thành viên vai trò đều có quyền hiệu lực cho mọi nhân viên: còn phải kiểm trạng thái tài khoản/nhân viên, scope, dependency và quyền theo bản ghi. Inventory chi tiết nội bộ tại `artifacts/software-release/schema-activation/permissions-inventory.json`. Chưa kiểm bằng tài khoản reviewer thực tế vì người dùng chưa chỉ định.

Theo implementation, người hợp lệ trong bộ chọn cần View, ít nhất Approve hoặc Reject, và Download nếu catalog loại đơn có quyền này. Để thực hiện đầy đủ cả đồng ý/từ chối theo nhu cầu, người dùng nên cấp cả Approve và Reject với scope phù hợp. Việc chọn reviewer không tự cấp quyền. Không tự động cấp quyền theo chức danh.

## Kiểm tra giao diện production

65 kiểm tra PASS trong lần browser cuối bằng SuperAdmin, gồm 60 GET WorkflowPanel cho 15 chi nhánh × 4 loại đơn, trang cấu hình, multiple-select hai cấp, modal cá nhân và nút khôi phục, endpoint tìm reviewer, Hộp thư duyệt. Đã xem ảnh render thực tế. Không submit POST SaveWorkflow/SaveWorkflowBulk/Reassign; không tạo đơn giả. Các thao tác lưu/khôi phục thực sự trên production chờ người dùng thiết lập; không ghi nhận là đã test ghi production.

- Chi nhánh → Sửa → Quy trình duyệt: hiển thị chọn loại đơn, mặc định cơ sở, phòng ban, nhân viên, hàng loạt, nguồn hiệu lực và cảnh báo.
- Cấp 2 không bắt buộc; hai cấp có bộ chọn nhiều người. Mở/đóng modal cá nhân thành công; có nút Khôi phục mặc định.
- Cả bốn loại đều tải panel thành công; 5 nhân viên đang xuất hiện trên các panel chi nhánh, cả 5 đều Cần cấu hình ở từng loại.
- Database có 0 ApprovalWorkflows, 0 ApprovalWorkflowApprover, 0 ApprovalInstances tại lần inventory. Không có cấu hình người duyệt để ghi đè và chưa có snapshot cần chuyển người.
- `/ApprovalInbox` hiển thị thành công. Menu hộp thư chưa xuất hiện cho admin: chưa có employee liên kết/đơn chờ được phân công. Sidebar hiện chỉ hiện inbox khi có assignment đang chờ; không tự thay điều kiện này.
- Chưa thực hiện chuyển người duyệt, xử lý đơn, tải file minh chứng hoặc gửi thông báo workflow trên production do chưa có đơn thật/snapshot. Endpoint POST giữ antiforgery và kiểm quyền hiện có; không gửi POST giả để thử.

Ảnh và kết quả: `artifacts/software-release/schema-activation/workflow-desktop.png`, `inbox-desktop.png`, `browser-state.json`, `restart.json`. Bằng chứng có thể chứa thông tin nhân sự, chỉ dùng nội bộ.

## Hướng dẫn người dùng thao tác ngay

1. Mở Chi nhánh → chọn Sửa đúng chi nhánh → tab **Quy trình duyệt**. Ví dụ Văn phòng: `https://localhost:7189/Branch/Edit/5?tab=workflow`. Chọn loại đơn ở đầu trang; không mặc nhiên áp dụng cùng quy trình cho cả bốn loại.
2. Nếu giao cho người khác quản lý cấu hình, SuperAdmin mở **Phân quyền**, chọn vai trò/tài khoản do người dùng quyết định, cấp **ApprovalWorkflows.View + Edit** và scope phù hợp. Chỉ cấp **Reassign** cho người được phép chuyển reviewer. Chưa cần cấp nếu chính SuperAdmin cấu hình.
3. Trong **Cấu hình theo phòng ban tại cơ sở**, mở đúng phòng ban, tìm và chọn trưởng bộ phận vào cấp 1; chọn HCNS vào cấp 2. Bộ chọn nhiều người hỗ trợ Ctrl/Cmd hoặc Shift trên desktop. Tick đúng các loại yêu cầu muốn áp dụng rồi lưu. Nếu tìm không thấy người dự định chọn, kiểm tài khoản, nhân viên active và quyền/scope trước, không chọn người khác để thay thế tùy tiện.
4. Nếu nhiều phòng ban dùng cùng người/cấp duyệt, có thể thiết lập **mặc định toàn cơ sở**; phòng ban chưa cấu hình sẽ kế thừa. Phòng ban có cấu hình riêng sẽ ưu tiên hơn mặc định cơ sở.
5. Trường hợp một cấp: chọn cấp 1 và để cấp 2 trống. Trường hợp hai cấp: chọn cấp 1 là trưởng bộ phận, cấp 2 là HCNS; tránh người gửi là reviewer của chính mình và không dùng cùng người ở cả hai cấp.
6. Trường hợp đặc biệt: tại bảng nhân viên bấm **Chỉnh sửa**, chọn cấp 1/cấp 2 rồi **Lưu cấu hình riêng**. Muốn nhiều nhân viên giống nhau, lọc danh sách, tick các nhân viên, chọn ở phần **Thiết lập hàng loạt**, rồi **Lưu cho nhân viên đã chọn**. Chỉ chọn cá nhân khi thật sự cần override.
7. Để bỏ override cá nhân, mở Chỉnh sửa → **Khôi phục mặc định**. Nhân viên trở lại kế thừa phòng ban trước, sau đó chi nhánh. Kiểm cột **Nguồn**, **Cấp 1/Cấp 2**, **Trạng thái** sau khi lưu. Thứ tự cố định **Nhân viên → Phòng ban → Chi nhánh**, mỗi cấp giữ **ANY**: một người đồng ý đủ chuyển cấp; cấp cuối mới áp dụng nghiệp vụ.
8. Quyền cho reviewer: View, Approve, Reject; thêm Download cho nghỉ/tăng ca/giải trình có minh chứng, scope bao phủ người gửi. Với hồ sơ dùng nhóm ProfileChanges. Không cần ApprovalWorkflows.Edit cho người chỉ duyệt. Kiểm thêm quyền nhận thông báo cá nhân theo tài khoản nếu dùng push; không tự đăng ký hoặc cấp quyền thay người dùng.
9. Khi đã cấu hình xong, báo lại các chi nhánh và loại đơn cần bật. Sẽ kiểm độ bao phủ từng nhân viên/cấp, người inactive, self-review, tài khoản/quyền/scope và cảnh báo hiệu lực; chỉ bật Enabled của loại được phê duyệt. Hiện giữ cả bốn false.
10. Khi có đơn thật được gửi sau kích hoạt, người được phân công mở **Hộp thư duyệt**, xem chi tiết/minh chứng; người có Reassign dùng **Chuyển người duyệt** và nhập lý do khi cần. Kiểm timeline, thông báo trong app và push trên thiết bị thật. Không tạo đơn giả để thử. Quy trình đã chụp trên đơn cũ không tự đổi khi sửa cấu hình nguồn.

Website đang sẵn sàng để người dùng thiết lập reviewer. Các bước bật Enabled, cấp quyền và chọn người duyệt chưa được thực hiện.
