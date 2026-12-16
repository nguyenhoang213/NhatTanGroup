# Modal Cài đặt không gian — 05/12/2026

Đã triển khai theo hai ảnh tham chiếu: modal tối đa 1000px, tab gạch chân đỏ, tên bo tròn, màu tròn, chế độ xem radio; danh sách thành viên có avatar, vai trò và menu thao tác. Mobile thích ứng 390px; header/tab/footer cố định, thân modal cuộn riêng.

Bốn tab: Thông tin chung; Thành viên; Phân quyền (14 quyền hiện hữu trong 4 nhóm); Quy trình công việc (4 giai đoạn). Các điều khiển chuyển chủ sở hữu, lưu trữ/khôi phục, nhóm và lịch sử hiện có được giữ trong Thông tin chung. Không còn điều khiển Quyền riêng tư mặc định; giá trị đã lưu vẫn được bảo toàn.

Lưu AJAX độc lập qua action hiện có. Configure nhận `section=permissions|workflow`, chỉ ghép các trường thuộc phần đó vào cấu hình đang lưu. Hai quy tắc hoàn thành công việc con và lý do hủy được khóa trên UI và chuẩn hóa thành true khi lưu quy trình, kể cả request giả mạo. Không sửa snapshot quy trình của công việc đã tồn tại. Giữ kiểm tra quyền, CSRF, RowVersion, transaction và audit.

Sau mỗi lần lưu, modal đọc lại dữ liệu và phiên bản mới; các form đang sửa ở tab khác được giữ nếu người dùng vẫn có quyền tương ứng. Lỗi lưu giữ nguyên nội dung, không đóng modal hoặc tải lại trang. Đã sửa lỗi DOM `form.id` bị trường `Id` che khuất bằng cách đọc thuộc tính ID trực tiếp.

Kiểm chứng: 35 kiểm tra Edge/Playwright trên host MVC/Identity/SQL Server test hiện có đã đạt, cùng 3 đối chiếu SQL trực tiếp về riêng tư, quy tắc bắt buộc và không ghi đè chéo. Gồm lưu từng tab/bản nháp, thành viên/vai trò, 403 với tài khoản hạn chế, 409 với RowVersion cũ, giữ dữ liệu khi lỗi, lưu trữ/khôi phục và scroll/mobile. Không chạy lại toàn bộ suite hệ thống. Build Release: 0 warning, 0 error; JavaScript syntax check đạt, không có exception JavaScript trong luồng kiểm thử.

Bằng chứng tại `artifacts/work-acceptance/settings-browser.json`, `settings-http.txt`, `settings-build.txt`; ảnh `settings-general-desktop.png`, `settings-members-desktop.png`, `settings-permissions-desktop.png`, `settings-members-mobile.png`, `settings-permissions-mobile.png`. Chỉ dùng dữ liệu tổng hợp trong database test đã có; không cập nhật schema/database Production, không tạo migration, không commit/push.

File ứng dụng sửa: `Views/Workspaces/Settings.cshtml`, `wwwroot/js/workspaces.js`, `wwwroot/css/workspace-customization.css`, `Controllers/WorkspacesController.cs`, `Controllers/WorkspacesController.Customization.cs`. Không sửa trang Công việc cá nhân, thư mục, thanh tab không gian, bộ lọc hoặc cây công việc trong lượt này.

Chưa phát hiện lỗi còn tồn tại qua các kiểm tra trên. Phiên F5 đang chạy cần khởi động lại và trình duyệt Ctrl+F5 để nhận Razor/CSS/JS mới.
