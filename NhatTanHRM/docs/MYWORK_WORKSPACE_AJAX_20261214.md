# MyWork cập nhật không gian bằng AJAX

Luồng POST tạo và lưu trữ không gian đã dùng fetch, nhưng tạo mới chỉ làm mới danh sách công việc nên tab không hiện ngay; lưu trữ chỉ tải lại modal cài đặt nên tab và các nút bên ngoài vẫn giữ trạng thái cũ.

Đã sửa work-management.js để mỗi lần cập nhật danh sách đọc lại thanh tab, tiêu đề không gian, thanh thao tác và các cờ dữ liệu từ phản hồi máy chủ, giữ nguyên nút gốc trang và các modal. workspaces.js làm mới danh sách sau khi lưu cài đặt, lưu trữ hoặc khôi phục. Tạo mới làm mới tab trước khi mở cài đặt của không gian vừa tạo. Giữ ngữ cảnh hiện tại; không tự đổi sang không gian khác.

Sự kiện kéo/ghim tab dùng delegation và đọc lại DOM sau mỗi cập nhật để không mất xử lý khi thay thanh tab. Chặn đóng modal trong lúc gửi, giữ RequestId khi tạo lỗi, xử lý thông báo lỗi JSON dạng chuỗi, không nhận phản hồi chuyển hướng đăng nhập như lưu thành công. Các controller, CSRF, quyền, membership, RowVersion, transaction và audit được giữ nguyên; không thay schema hoặc migration.

Build thành công, 0 lỗi/0 cảnh báo. `tools/work-ui/browser_workspace_ajax.py` đạt 24 kiểm tra trên chiều rộng 1366/390px bằng Razor/JavaScript thật với workspace chỉ nằm trong RAM: tạo và lỗi tạo, gửi trùng, token, tab mới, kéo tab sau thay DOM, xung đột phiên bản, lưu trữ/khôi phục, tiêu đề, nút tạo, phiên bản mới, không đổi document và không lỗi JavaScript. Không chạy thao tác thử trên HRM_DB.

Đã triển khai VPS cùng bộ sửa giao diện ngày 14/12/2026 từ staging `web-update-o0tvEv`, Web active PID 36738. Bao gồm thanh cuộn 3px; SQL và ISUP Worker giữ nguyên. Chi tiết xác minh tại [MYWORK_PEOPLE_RECURRING_UI_20261214.md](MYWORK_PEOPLE_RECURRING_UI_20261214.md).
