# Đồng bộ quyền duyệt, nghỉ việc và email — 12/12/2026

## Quy trình duyệt và Authorization V2

- Lưu/khôi phục cấu hình đồng bộ quyền cho những người duyệt được thêm hoặc bỏ trong lần thay đổi đó. Đếm cấu hình **đang hoạt động, theo từng loại đơn, trên mọi chi nhánh**; còn một cấu hình thì vẫn giữ quyền.
- Khi được phân công, tài khoản được bổ sung quyền xem, duyệt, từ chối và tải minh chứng nếu loại đơn có quyền tải. Tài khoản cần đúng một vai trò hoạt động và phạm vi dữ liệu hợp lệ; không tự mở rộng phạm vi chung của tài khoản.
- Khi không còn cấu hình của loại đơn đó, ghi `UserOverrideV2.Deny` cho quyền duyệt/từ chối, chặn cả quyền kế thừa từ vai trò hoặc mặc định. Không sửa vai trò dùng chung. Quyền hỗ trợ do quy trình tự cấp được dọn; quyền xem/tải cấp thủ công được giữ.
- Chỉ SuperAdmin duy nhất có thể thực hiện các thay đổi Authorization V2. Người có `ApprovalWorkflows.Edit` vẫn có thể sửa cấu hình khi không cần thay đổi quyền V2; nếu cần cấp/thu hồi, trả lỗi rõ và hủy giao dịch. Giữ bảo vệ SuperAdmin đích.
- Quy trình và quyền nằm trong cùng transaction. Khóa `AuthorizationV2.Configuration` được lấy trước khóa/cập nhật quy trình, audit V2 và policy version được cập nhật, cache trong request bị xóa cho tài khoản thay đổi. Luồng cấu hình V2 thủ công vẫn yêu cầu unit of work độc lập.
- Không chạy đồng bộ lịch sử ở startup hoặc backfill. Các snapshot đơn đã gửi giữ nguyên; việc thực hiện duyệt vẫn kiểm tra quyền hiện hành như trước.
- Thứ tự hiển thị: xác nhận lịch làm việc → xin nghỉ → tăng ca → giải trình chấm công → thay đổi thông tin → chốt công → duyệt bảng lương. Không đổi mã loại đơn hoặc ID quyền.

## Nghỉ việc

- Menu nhân viên và danh sách thử việc có thao tác **Nghỉ việc**, mở form xác nhận có CSRF và ghi chú tùy chọn.
- Kiểm tra `Employees.View`, `Employees.Edit` theo nhân viên; khi có tài khoản liên kết cần thêm `Accounts.Edit` cùng phạm vi. Chặn tự vô hiệu hóa tài khoản và tài khoản SuperAdmin cố định; giữ bảo vệ nhân viên có chức vụ đặc biệt.
- Kiểm tra RowVersion nhân viên và phiên bản/tài khoản liên kết. Cập nhật `Employee.isActive=false` và `ApplicationUser.isActive=false` trong một transaction; thay SecurityStamp/ConcurrencyStamp của tài khoản. Giữ hồ sơ, lịch sử, audit, liên kết tài khoản và giai đoạn tuyển dụng.
- Không thêm entity, thay schema hoặc tạo migration.

## SMTP Linux

- SMTP Windows đã có trong user-secrets; bản Linux thử trước đó chưa nhận các thiết lập này.
- `tools/linux-system/store_smtp_secret.py` chuyển riêng SMTP qua stdin tới `/opt/quanlynhansu-test/system/smtp-settings.json`, quyền 0600. Launcher đọc thành biến môi trường của tiến trình; không lưu mật khẩu trong repo, log hoặc tham số lệnh.
- Đã gửi một email kiểm tra từ Linux tới địa chỉ người dùng chỉ định và máy chủ SMTP đã chấp nhận. Điều này không chứng minh thư đã vào Inbox; có thể cần kiểm tra Spam.
- Probe sử dụng cùng SMTP sender, nội dung email thử riêng; không tạo OTP, đổi tài khoản hoặc ghi HRM_DB. Các kiểm tra HTTP/RAM dùng `NoMail`, không gửi thư thật.

## Kiểm tra

- AuthorizationV2Tests kiểm tra cấp/thu hồi theo nhiều chi nhánh, Deny phủ quyền vai trò, không tác động người khác, reset cấu hình, cấp lại, audit/policy/cache và chặn người không phải SuperAdmin.
- Kiểm tra nghỉ việc dùng EF InMemory: quyền/phạm vi, tự khóa/SuperAdmin, phiên bản cũ, không có tài khoản, audit và thay security stamp. Provider RAM không xác minh rollback/khóa vật lý của SQL Server.
- Browser dùng Razor thật và HTTP giả lập/RAM, kiểm tra thứ tự loại đơn, thông tin tự cấp quyền, form nghỉ việc, modal và CSRF. Không chạy fixture ghi HRM_DB hoặc Worker Production.
