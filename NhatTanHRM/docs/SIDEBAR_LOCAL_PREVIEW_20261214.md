# Sidebar xem thử local ngày 14/12/2026

## Trạng thái cuối đã triển khai

Theo xác nhận cập nhật VPS ngày 14/12/2026, đã khôi phục bố cục/sidebar và cách nhóm cũ; chỉ giữ chữ nhỏ hơn và thanh cuộn chung mảnh 6px trên Chromium/Safari. Màu thường `#D3332E`, hover `#991B1B`, kéo `#7F1D1D`; xử lý xung đột scrollbar-width từng chức năng để không hiện thanh cuộn xám. Các trang chính, đăng nhập, 403, khôi phục tài khoản và tuyển dụng đều nạp CSS dùng chung. Không thay quyền, schema hoặc dữ liệu nghiệp vụ.

Publish Web Linux Release thành công; triển khai bằng publish.sh Web-only tại staging `/opt/nhattangroup/staging/web-update-zvfRPf`. Web active PID 35214; Worker giữ PID 1275; SQL giữ thời điểm chạy 2026-12-13T09:37:31.410777441Z. Không restart SQL/Worker hoặc chạy migration. Trang đăng nhập có một phản hồi 502 trong lúc Web khởi động lại, sau đó localhost và tên miền đều HTTP 200; journal mức err trong hai phút kiểm tra không có bản ghi.

Đã đọc asset từ `https://nhattangroup.com`: Login, sidebar.css, design-system.css, sidebar.js đều HTTP 200; xác nhận font nhỏ, sidebar cũ và đúng màu/thao tác hover thanh cuộn. Bản xem thử local đã kiểm trực tiếp ảnh thanh cuộn trên Edge: thường `#D3332E`, hover `#991B1B`. Chưa đăng nhập Production để thao tác nghiệp vụ trong đợt triển khai giao diện.

## Lịch sử bản thử

Theo yêu cầu cuối, giữ kiểu sidebar cũ, không dùng tab khu vực. Giảm nhẹ chữ và khoảng cách, gộp các chức năng liên quan, sắp thứ tự tổng quan → nhân sự → lịch/công → đơn từ → lương → công việc → tài liệu → tổ chức/tài khoản. Giữ phân quyền, đường dẫn, tìm không dấu, nút thu nhỏ và thao tác mobile.

Đã build thành công, 0 lỗi/0 cảnh báo. 19 kiểm tra giao diện cuối đạt. Có ảnh xem thử và hướng dẫn mở lại sau khi khởi động máy tại [tools/sidebar-preview/README.md](../tools/sidebar-preview/README.md).

Đã đọc quyền hiện tại của Hoang2103 từ VPS bằng SidebarServiceV2 và engine Authorization V2 trong transaction chỉ đọc, rollback sau khi đọc. Tài khoản thuộc Hành chính nhân sự, phạm vi All, đang hoạt động, không phải SuperAdmin; có 166 quyền chức năng được phép và 40 mục menu. Preview lọc theo đúng kết quả này và giữ lựa chọn tài khoản khi chuyển liên kết.

Không đưa sidebar mới lên VPS, không sửa quyền hoặc dữ liệu HRM_DB, không restart Web/SQL/Worker. Snapshot local không chứa mật khẩu, hash mật khẩu hoặc phiên đăng nhập. Các tệp source chưa commit, giữ nguyên các thay đổi đang có trong workspace.

Người dùng đã yêu cầu hoàn tất rồi tắt máy Windows. Đã lưu mã, build và ảnh vào workspace trước khi thực hiện tắt máy. Host preview chỉ chạy tạm; sau khi mở máy lại, chạy lệnh trong README để xem tiếp.
