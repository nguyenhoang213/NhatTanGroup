# Tài khoản khách sạn và nhà hàng ngày 13/12/2026

Đã tạo thêm 89 tài khoản trên HRM_DB của VPS theo bảng ảnh người dùng cung cấp. Mỗi tài khoản liên kết một nhân viên đang hoạt động, mã NV000031–NV000119. Tên đăng nhập và mật khẩu theo ảnh; không lưu mật khẩu vào tài liệu hoặc mã nguồn.

| Nhóm | Số tài khoản | Phạm vi |
| --- | ---: | --- |
| Nhân viên | 85 | Self |
| Trưởng bộ phận | 2 | OwnBranch |
| Quản lý cơ sở | 2 | OwnBranch |

Theo xác nhận của người dùng, hai trưởng bộ phận là Trần Thị Thúy Ngọc (`ngocttt`) và Nguyễn Thị Ngọc Huyền (`huyenntn`); dùng chi nhánh hiện tại vì chưa có phòng ban. Nguyễn Ngọc Nam (`namnn`) và Nguyễn Mạnh Hùng (`hungnm`) dùng Quản lý cơ sở. Nguyễn Quang Hiệp (`hiepnq`) dùng Nhân viên/Self. Không thay chi nhánh, phòng ban hoặc chức danh hồ sơ để khớp tên cơ sở cũ trên ảnh.

Danh sách không chứa mật khẩu: [CSV 89 tài khoản](../tools/production-accounts/accounts-hotels-20261213.csv). Các trường hợp trùng tên được liên kết theo mã nhân viên: Lê Minh Hoàng NV000060/NV000070 và Phạm Thị Thu Trang nhà hàng NV000098.

Công cụ standalone đã kiểm trước ghi: 89 tên đăng nhập chưa tồn tại, hồ sơ và scope hợp lệ, không pending migrations. Tạo bằng UserManager và hash Identity có salt riêng, trong transaction Serializable với khóa cấu hình Authorization V2 và audit tạo tài khoản. Kết quả commit: Created=89, Skipped=0, Verified=89; tài khoản cũ và vai trò/grants cũ được bảo toàn. Không tạo SuperAdmin, không đổi schema hoặc chạy migration, không sao lưu database, không gửi email.

Đợt này cũng triển khai riêng Web từ `/opt/nhattangroup/staging/web-update-3BLNLh` để đổi tên chức năng thành “Quản lý chấm công”. Đã kiểm nhãn mới trong assembly triển khai và trang đăng nhập `https://nhattangroup.com/Account/Login` HTTP 200. Web PID 18713, Worker vẫn PID 1275. Không cập nhật hoặc khởi động lại SQL/Worker.

Công cụ tài khoản đặt ở `/opt/nhattangroup/staging/accounts-hotels-20261213`. Có thể kiểm tra lại không ghi dữ liệu bằng `python3 /opt/nhattangroup/staging/accounts-hotels-20261213/run.py --verify`. Không thử đăng nhập bằng 89 tài khoản trên Production trong đợt tạo này.

Kiểm tra độc lập sau commit đạt: Existing=89, ToCreate=0; đủ một vai trò, scope hợp lệ và liên kết nhân viên cho từng người. Cả 89 hash đã lưu khớp đầu vào chuẩn bị bằng mật khẩu theo ảnh, có 89 salt khác nhau; tổng hệ thống hiện có 120 tài khoản. Đã xóa tệp hash đầu vào tạm ở Windows và VPS. Web/Worker vẫn active với PID nêu trên, trang đăng nhập HTTP 200.
