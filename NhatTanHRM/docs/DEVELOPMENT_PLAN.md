# Kế hoạch phát triển Nhật Tân HRMS

## Nền tảng quyền động (giai đoạn hiện tại)

1. Kiểm kê endpoint và vai trò cũ; giữ `Authorize` cũ trong giai đoạn song song.
2. Thêm bảng danh mục quyền, liên kết quyền vai trò, quyền trực tiếp/từ chối và phạm vi toàn hệ thống/chi nhánh/phòng ban/bản thân bằng migration chỉ bổ sung.
3. Cung cấp PermissionService dùng truy vấn theo yêu cầu, mặc định từ chối; chưa gắn vào hàng loạt endpoint hoặc tạo giao diện quản trị.
4. Xác minh số SuperAdmin bằng truy vấn chỉ đọc trên SQL Server khả dụng; không tự sửa dữ liệu bất thường.
5. Bước kế tiếp: ánh xạ entity/snapshot EF, kiểm thử migration trên bản sao, kiểm toán quyền nhạy cảm và hoàn thiện kiểm thử PermissionService trước khi chuyển endpoint.

## Rà soát hiện trạng

| Khu vực | Hiện trạng và hướng tái sử dụng |
| --- | --- |
| Nhân viên và danh mục | Dùng Employee, Branch, Department, Position và các khóa hiện có. Dữ liệu điều động lấy từ WorkSchedule, không nhân bản hồ sơ. |
| Identity | Tái sử dụng Identity, liên kết ApplicationUser–Employee và kiểm tra quyền sở hữu. Các vai trò hiện tại là SuperAdmin, Admin, Employee. Cần xác nhận phạm vi quản trị theo chi nhánh và quyền lương trước khi cấp thêm quyền. |
| Hợp đồng | Tái sử dụng EmployeeContract, loại hợp đồng và luồng tải tài liệu riêng. Hồ sơ lương theo hiệu lực sẽ tham chiếu hợp đồng khi áp dụng. |
| Lịch làm việc | WorkShift là mẫu. WorkSchedule giữ cấu hình từng ca, hỗ trợ khung giờ, nghỉ giữa ca, điều động, công bố và khóa. WorkSchedulePlanner kiểm tra xung đột, WorkScheduleRules cung cấp khoảng thời gian. Kỳ công lấy lịch đã công bố hoặc đã khóa. |
| Phê duyệt | Luồng thay đổi hồ sơ có phân quyền, lịch sử và giao dịch, nhưng dữ liệu chi tiết gắn với hồ sơ nhân viên. Tái sử dụng cách kiểm tra quyền và chuyển trạng thái khi xây dựng luồng mới. |
| Thông báo | Dùng NotificationInbox, NotificationPublisher và BrowserPushWorker. Chỉ gửi nội dung chung cho thông tin lương. |
| Kiểm toán | ApplicationDbContext ghi audit cho nhóm hồ sơ nhân viên. WorkSchedule có lịch sử riêng. Các giao dịch mới cần lịch sử chuyên biệt hoặc mở rộng AuditLog có phân quyền. |
| Giao diện | Giữ Layout, Sidebar, Header, MobileBottomNavigation và Bootstrap. Home hiện có dashboard theo vai trò và lịch cá nhân. Chỉ thêm widget khi có dữ liệu thật. |
| Dữ liệu | SQL Server, EF Core, lịch sử đến AddWorkScheduleSeries tại thời điểm rà soát. Chưa đối chiếu database đang chạy. ClosedXML dùng lại cho xuất Excel. |
| Sáu phân hệ | Chưa tìm thấy nghiệp vụ hoặc bảng tương đương cho chấm công, nghỉ phép, tăng ca, bảng công, bảng lương và công việc. Các mục giữ chỗ không đại diện cho chức năng đã triển khai. |

## Thứ tự và điểm kiểm tra

Chấm công và đối soát thiết bị đang tạm hoãn theo yêu cầu.

1. Thiết bị, ánh xạ theo thời điểm và nhật ký tiếp nhận. Đối chiếu mẫu Push đã ẩn danh, firmware, xác thực và hành vi gửi lại trên thiết bị thật trước khi bật luồng sản xuất.
2. Gán sự kiện cho từng khung ca đã công bố, chấm công cá nhân và điều chỉnh có lịch sử. Xác nhận quy tắc chọn lượt, dung sai và cách xử lý thời gian nghỉ.
3. Danh mục loại nghỉ kiêm cấu hình, số dư theo nhân viên/năm/đơn vị và một luồng đơn dùng chung. Duyệt một cấp theo chi nhánh. Tăng ca chia theo lịch, ngày lễ dùng chung và giờ ngày/đêm, dùng một bộ hệ số toàn công ty có phiên bản. Kiểm chứng luồng với SQL Server và dữ liệu chấm công đã ánh xạ trước khi vận hành thật.
4. Kỳ công, tổng hợp và snapshot chốt công. Dùng truy vấn đơn nghỉ đã duyệt trong khoảng kỳ công, số phút tính lương đã xác nhận và lịch công bố. Trước khi chốt, tích hợp quy tắc ngăn hủy đơn ảnh hưởng kỳ đã khóa và xác nhận quy trình điều chỉnh.
5. Chính sách lương theo hiệu lực, khoản thu nhập/khấu trừ, snapshot, phiếu lương cá nhân. Đưa lương giờ từ chính sách quy đổi lương vào công thức tăng ca và giữ hệ số, ID phiên bản, lương giờ và thành tiền trong snapshot chốt lương. Dùng nguồn cấu hình hệ số tăng ca chung hiện có và xác nhận phạm vi quyền lương trước khi tính chính thức.
6. Giao việc, tiến độ, nghiệm thu và lịch lặp chống trùng theo khóa duy nhất của lần phát sinh.
7. Dashboard, kiểm thử liên kết, responsive, tải, bảo mật và chuẩn bị Ubuntu.

Mỗi giai đoạn kiểm tra build, kiểm thử nghiệp vụ, quyền phía máy chủ, hồi quy và SQL migration. Tạo migration bổ sung, kiểm tra script và sao lưu trước khi áp dụng trên môi trường đã được cho phép. Kestrel trên Ubuntu chạy sau Nginx, cấu hình bí mật ngoài repo. Xác minh cấu hình TLS, forwarded headers và quyền file trên môi trường thử nghiệm trước khi triển khai.

## Chuyển đổi quyền Identity
Kiểm kê endpoint, triển khai quyền và phạm vi song song, so sánh trên bản sao database rồi mới chuyển controller. Sao lưu SQL Server và kiểm tra phục hồi trước khi chuyển đổi.

## Phân quyền động — kế hoạch cập nhật 30/11/2026

### Đã triển khai ở mã nguồn

1. Hoàn tất EF entities, DbSets, Fluent API, FK, unique indexes, check constraints và snapshot.
2. Tạo hai migration additive, seed danh mục quyền và grant tương thích cho các role Identity hiện tại. Migration abort nếu phát hiện nhiều SuperAdmin và không xóa bảng/dữ liệu cũ.
3. PermissionService, policy provider/handler và filter theo module/action; quyền được truy vấn lại từ DB để thay đổi có hiệu lực ở request kế tiếp.
4. Giao diện vai trò, ma trận quyền, quyền riêng tài khoản, xem trước quyền và audit; khóa các thao tác SuperAdmin trong backend.
5. Điều hướng responsive và dashboard thay đổi theo quyền/phạm vi. Công cụ đổi mật khẩu và phục hồi SuperAdmin ngoài giao diện.
6. Thay role gate trong các controller nghiệp vụ được đánh dấu bằng permission filter; giữ SuperAdmin gate ở quản trị hệ thống.

### Chưa đủ điều kiện nghiệm thu toàn hệ thống

- Bổ sung query scoping Branch/Department cho mọi danh sách, chi tiết, bộ lọc, export, upload/download, API, duyệt và dashboard còn lại; hiện nhiều danh sách scoped bị từ chối an toàn.
- Thay các nhánh nghiệp vụ Admin/Employee còn lại, đặc biệt reviewer, tài khoản, thông báo và các quyền đặc thù chức vụ, bằng PermissionService/phạm vi.
- Bổ sung kiểm thử tích hợp backend cho role matrix, quyền trực tiếp/deny, IDOR, thay đổi quyền trong phiên, SuperAdmin trigger và thao tác đồng thời.
- Kiểm thử script migration trên bản sao SQL Server tương thích, bao gồm nhiều SuperAdmin (phải abort, không sửa dữ liệu), 0/1 SuperAdmin và dữ liệu quyền đã có.
- Build công cụ phục hồi ngoài giao diện sau khi có NuGet feed; chạy test trên staging và rà soát quyền tải file.

### Thứ tự công việc còn lại

1. Chạy SQL read-only để kiểm kê SuperAdmin; nếu số lượng khác 1, dừng trước migration và xác nhận UserId.
2. Sao lưu/restore thử bản sao DB; sinh script idempotent bằng EF CLI và review toàn bộ SQL.
3. Mở rộng service/query filters theo quyền cho từng module; không nới filter list nếu controller chưa lọc data.
4. Chuyển nghiệp vụ reviewer, notification, upload/download và dashboard; cập nhật menu.
5. Chạy tests, build, kiểm thử trực tiếp trên staging, ghi lại kết quả rồi mới lập kế hoạch production.

Migration không được áp dụng tự động. Dùng bản backup đã restore thử và kế hoạch rollback bằng khôi phục backup; không chạy `database update` trực tiếp trên Production từ ứng dụng.