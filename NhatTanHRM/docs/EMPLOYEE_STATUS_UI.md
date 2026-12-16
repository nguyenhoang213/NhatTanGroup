# Trạng thái nhân viên và giao diện — 14/12/2026

Danh sách nhân viên mặc định lọc Đang làm việc. Các lựa chọn Đã nghỉ việc và Tất cả được xử lý tại máy chủ, dùng cùng bộ lọc từ khóa/chi nhánh khi xuất Excel và giữ lựa chọn qua phân trang.

Nhân viên đã nghỉ có thao tác Quay lại làm việc với bước xác nhận. Luồng lưu kiểm tra quyền xem/sửa, phạm vi nhân viên, CSRF và phiên bản hồ sơ; ghi audit nghiệp vụ. Trạng thái tài khoản liên kết giữ nguyên, việc kích hoạt tài khoản thực hiện riêng trong Quản lý tài khoản.

Menu thao tác có đủ khoảng trống trong bảng; modal xác nhận nằm trên thanh đầu trang và lớp nền, vừa chiều rộng điện thoại. Kiểm tra hồi quy nằm trong `tests/NhatTanHRM.Tests/Workspace/browser-record-modal.py`, dùng Bootstrap/CSS/JavaScript thật cùng HTML và fetch giả, không truy cập SQL.

Kết quả đã có trước khi tiếp tục phiên: build Debug đạt 0 lỗi/0 cảnh báo; Authorization V2 đạt 834 kiểm tra; HTTP RAM đạt 835 kiểm tra, 0 lỗi và 2 giới hạn provider. Log nằm trong `artifacts/employee-status-filter/return-*.log`.

Kết quả khi tiếp tục phiên: 13 kiểm tra browser-record-modal đạt, gồm menu không bị cắt, thứ tự lớp modal, giữ Id/RowVersion/CSRF và chiều rộng mobile 390px.

Theo yêu cầu triển khai tiếp theo, đã publish Web Release linux-x64 lên VPS lúc 14:33 ngày 14/12/2026, khởi động lại riêng `nhattangroup-hrm-web.service`. Trang đăng nhập công khai trả HTTP 200. ISUP Worker giữ PID 1275; thời điểm khởi động container SQL Server không đổi. Không áp migration hoặc dùng fixture ghi dữ liệu.

Kiểm tra Production sau triển khai đạt 17/17: đăng nhập; bộ lọc trạng thái và tổng số; giữ lựa chọn khi tải lại/phân trang; URL xuất Excel giữ bộ lọc nhưng chặn tải dữ liệu; menu không bị cắt; mở xác nhận Quay lại làm việc với RowVersion/CSRF; modal nằm trên header/backdrop và vừa mobile 390px. Chỉ mở xác nhận, không gửi thao tác thay đổi nhân viên thật. Kết quả cục bộ: `artifacts/employee-status-filter/vps-smoke-results.json`.

Đã kiểm cấu hình tự khởi động: Web, ISUP Worker và Docker đều `enabled`; Web `Restart=on-failure`, Worker `Restart=always`, container `sqlserver` đang chạy và dùng `restart=unless-stopped`. Database tự lên cùng Docker khi reboot nếu không bị dừng thủ công trước đó. Không reboot VPS để kiểm thử.

Log có lỗi nền chốt công đã tồn tại trước triển khai (xác nhận lúc 14:31:23, PID Web cũ 47314): không chèn được Id NULL vào `AttendanceClosingSourceCursors`. Hàng đợi giữ công việc để thử lại; lỗi tiếp tục xuất hiện sau triển khai. Chưa sửa trong phạm vi cập nhật nhân viên/giao diện này.
