# Sửa hạn xử lý từ danh sách công việc — 14/12/2026

Bản sửa tiếp theo: form modal dùng URL action trực tiếp, giống các form AJAX động hiện có. Form không có ID công việc lúc render nên `AuthorizationV2TagHelper` đã loại nó khỏi HTML khi dùng `asp-action`; JavaScript vì thế không khởi tạo. Nút từng dòng vẫn kiểm quyền hiển thị, POST vẫn giữ nguyên toàn bộ kiểm quyền, CSRF và RowVersion. Bổ sung `browser_work_deadline_real_mvc.py` chạy MVC thật cùng TagHelpers Production trên dữ liệu RAM: cả 1366px và 390px đã mở modal bằng nút của người giao, nạp đúng ID/version/ngày, gửi CSRF và giữ dữ liệu khi lỗi. 19 kiểm tra nghiệp vụ/quyền vẫn đạt. Log: `artifacts/work-deadline-real-mvc-checks.txt`.

Đã publish bản sửa modal từ staging `/opt/nhattangroup/staging/web-update-UKTbN2`: Web active PID 42410, Login HTTP 200, journal err không có bản ghi. Worker vẫn PID 1275; SQL không khởi động lại; không migration.

Đã triển khai VPS từ staging `/opt/nhattangroup/staging/web-update-pqLmvg`. Web active PID 41878; không có migration. Worker giữ PID 1275, SQL giữ thời điểm khởi động `2026-12-13T09:37:31.410777441Z`. Bao gồm nhãn thao tác lịch `revise` đổi thành “Sửa”.

Người giao có quyền PersonalWorkTasks.Edit bấm trực tiếp vào ô Hạn xử lý để mở hộp sửa ngày giờ UTC+7. Chỉ gửi ID, RowVersion, DueAt và CSRF; giữ các trường khác. Có bỏ hạn nếu quy trình cho phép, Hủy, giữ dữ liệu khi lỗi/409, lưu bằng AJAX và cập nhật danh sách theo bộ lọc hiện tại. Không chuyển giờ theo múi giờ máy người dùng. Lưu không thay đổi giá trị không tạo lịch sử thừa.

Endpoint mới MyWork/SetDeadline POST được khai báo rõ trong registry Authorization V2, dùng quyền Edit và ACL nguồn hiện có. Chỉ creator employee được sửa; không mở quyền cho người được giao hoặc quản lý khác. Giữ kiểm RowVersion, không gian/thành viên/quyền sửa, trạng thái kết thúc/chờ nghiệm thu, yêu cầu vận hành đang chờ, ngày bắt đầu và deadline bắt buộc. Ghi WorkTaskHistory DeadlineChanged với người thực hiện và giá trị trước/sau. SystemWork observer vẫn chỉ đọc.

Build Release/Publish thành công. 19 kiểm tra nghiệp vụ/quyền bằng EF InMemory; 30 kiểm tra giao diện desktop/mobile bằng Razor fixture; 1.926 Workspace checks đều đạt. Kiểm trên tên miền thật: đăng nhập, các chức năng giao diện đã có, tải script sửa hạn, endpoint từ chối thiếu CSRF và script nhãn “Sửa”. Không gửi cập nhật deadline/công việc hoặc lưu/duyệt lịch thử vào HRM_DB. Journal mức err không có bản ghi. Log tại `artifacts/work-deadline-checks.txt`, `artifacts/work-deadline-browser-checks.txt`, `artifacts/vps-deployment/work-deadline-smoke-checks.txt`.
