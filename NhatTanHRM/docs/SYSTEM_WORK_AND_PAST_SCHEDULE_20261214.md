# Phân công công việc và sửa lịch quá khứ — 14/12/2026

**Đã triển khai VPS ngày 14/12/2026:** https://nhattangroup.com. Web Linux Release từ staging `/opt/nhattangroup/staging/web-update-0fDxwe/web`; migration `20261214024556_AddSystemWorkAssignments` đã áp vào HRM_DB, tổng 93 migration. Web active PID 38839. Worker giữ PID 1275 và SQL giữ thời điểm khởi động `2026-12-13T09:37:31.410777441Z`; không cập nhật/restart hai dịch vụ này.

Mã nguồn đã bổ sung trang **Phân công công việc** (`/SystemWork`), chỉ dành cho singleton SuperAdmin được Authorization V2 xác minh. Dùng các thành phần MyWork: bảng, cây công việc, Kanban, lịch, modal chi tiết, biểu mẫu và bộ chọn nhân sự. Không có tab Cá nhân hoặc các vai trò cá nhân. Danh sách không gian chung lấy toàn hệ thống, kể cả không gian SuperAdmin không phải thành viên; tùy chọn hiện không gian lưu trữ. Không tạo việc trong không gian đã lưu trữ.

Người giao có thể chọn **Hệ thống** hoặc một nhân viên trong không gian. Hệ thống lưu `CreatedByEmployeeId = null`, không tạo nhân viên giả. `CreatedByUserId`, `WorkTaskHistory.ActorUserId` và AuditLogs lưu tài khoản thực hiện. Người nhận, người phối hợp, theo dõi, nghiệm thu và người giao thay mặt vẫn phải có tài khoản hoạt động, thuộc không gian và có quyền module tương ứng. Nếu cần nghiệm thu mà người giao là Hệ thống, phải chỉ định người nghiệm thu. POST có CSRF, khóa transaction hiện hành, kiểm RowVersion không gian và RequestId chống tạo trùng.

Trang toàn hệ thống chỉ đọc công việc chung theo chính sách observer hiện hành và công việc do chính tài khoản SuperAdmin đó phân công. Không mở công việc cá nhân hoặc việc riêng tư của người khác. Danh sách, chi tiết, báo cáo hiển thị người giao Hệ thống nhất quán. Yêu cầu gia hạn/hủy của việc do Hệ thống giao có thể được quản lý không gian xử lý nếu có quyền hiện hành; không được tự duyệt yêu cầu của mình.

Migration mới: `20261214024556_AddSystemWorkAssignments`. Chỉ cho phép null ở hai FK nhân viên của WorkTasks/WorkTaskHistories và thêm hai cột tài khoản. Không cập nhật/xóa dữ liệu cũ, không thay FK/grants hoặc tạo nhân viên. Migration được sinh offline và áp khi website tạm dừng, sau đó thay mã và mở website mới. Down có chặn nếu đã tồn tại dữ liệu hệ thống, tránh điền FK giả.

Người được cấu hình ở **cấp 2 của Xác nhận lịch làm việc mặc định tại chi nhánh** được thêm đường sửa lịch quá khứ bằng quyền View/Approve có phạm vi chi nhánh, không cần cấp rộng Plan/Save. Cả bản trước và bản sau của mọi thay đổi phải đã kết thúc trước hôm nay (UTC+7); hỗn hợp quá khứ/tương lai hoặc ca qua đêm còn kéo dài đến hôm nay không đi qua đường quyền này. Giao diện nhận khả năng sửa theo từng chi nhánh từ máy chủ. Quyền xếp/lưu lịch thông thường tiếp tục hoạt động như trước. Không tự grant, không đổi cấu hình người duyệt. Giữ trạng thái khóa, đối chiếu phiên bản, nháp, xác nhận và công khai.

Kiểm tra dùng RAM, Razor fixture localhost:5076 và SQL sinh offline; không khởi động ứng dụng nghiệp vụ/Worker hoặc ghi dữ liệu thử vào HRM_DB. Lệnh:

```powershell
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/workspace-ajax/build -- --suite workspace
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/workspace-ajax/build -- --suite authorization --system-assignment-checks
python tools/work-ui/browser_system_work.py
```

Nhóm kiểm tra bổ sung gồm quyền singleton không cần nhân viên, từ chối người thường, phạm vi riêng tư, dữ liệu người giao null, xử lý hủy có duyệt, phạm vi thời gian trước/sau, vai trò cấp 1/cấp 2, thu hồi khi tắt quy trình/khóa tài khoản và Authorization V2 của SaveBatch. Fixture chỉ chứa dữ liệu mẫu RAM; không thay nghiệm thu transaction SQL và tài khoản thật sau triển khai.

Kết quả: Release build 0 lỗi/0 cảnh báo; 1.926 Workspace checks; 803 Authorization V2 checks hiện có và 15 kiểm tra quyền mới; 36 kiểm tra giao diện phân công ở 1366/390px. Chạy lại 41 kiểm tra bộ chọn người/lịch định kỳ và 24 kiểm tra AJAX không gian đều đạt. EF xác nhận model khớp migration mới (offline, không kiểm/áp migration trên SQL thật).

Sau deploy đã kiểm bằng trình duyệt trên tên miền thật với tài khoản SuperAdmin hiện có: login 200, danh sách/Kanban/lịch toàn hệ thống, mở chi tiết công việc, form tạo trong không gian thật có người giao Hệ thống và RowVersion; không gửi form tạo việc. POST thiếu CSRF trả 400 trước thao tác nghiệp vụ. Trang lịch làm việc và hướng dẫn quyền sửa quá khứ tải bình thường. WorkTasks giữ 8 bản ghi, WorkTaskHistories giữ 24 tại thời điểm đối chiếu schema; không tạo công việc/lịch mẫu trên Production. Log smoke ở `artifacts/vps-deployment/browser-smoke-checks.txt`.

Lần áp đầu bị sqlcmd mặc định thiếu QUOTED_IDENTIFIER, transaction rollback và Web cũ được mở lại. Đã chạy lại với `-I`, ANSI_NULLS/ANSI_PADDING/ANSI_WARNINGS/ARITHABORT/CONCAT_NULL_YIELDS_NULL bật, NUMERIC_ROUNDABORT tắt và XACT_ABORT bật; migration hoàn tất trong transaction. Không backup, seed, grant hoặc chạy công cụ cũ. Kiểm HTTP bằng urllib bị Cloudflare trả 403 trước login; đã thay bằng kiểm trên Edge thật, không đổi cấu hình Cloudflare/Nginx.
