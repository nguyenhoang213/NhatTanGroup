# Tài khoản nhân viên đã tạo trên VPS

Đã commit 27 tài khoản mới vào HRM_DB Production trên VPS nhattangroup ngày 13/12/2026, liên kết đủ 27 hồ sơ nhân viên đang hoạt động. Tên đăng nhập theo ảnh người dùng; mật khẩu đã thiết lập theo ảnh, không ghi trong tài liệu hoặc mã nguồn.

| Nhóm vai trò | Số tài khoản mới | Phạm vi |
| --- | ---: | --- |
| Ban giám đốc | 4 | All |
| Hành chính nhân sự | 4 | All |
| Kế toán | 7 | All |
| Kiểm soát nội bộ | 3 | All |
| Quản lý cơ sở | 1 | All |
| Nhân viên | 8 | Self |

Nguyễn Vũ Long (`longnv`) được xếp Ban giám đốc theo xác nhận. Trịnh Đức Triển (`trientd`) thuộc Quản lý cơ sở, phạm vi All theo xác nhận. Các vị trí kỹ thuật cơ sở/xây dựng/điện nước dùng Nhân viên, không cấp quyền IT thiết bị/sinh trắc học. Nhân viên trùng tên Phạm Thị Thu Trang được chọn đúng NV000021, Kế toán kho Văn phòng. Không sửa chi nhánh/chức danh hoặc tên hồ sơ hiện có.

Danh sách đầy đủ: [TAI_KHOAN_NHAN_VIEN_20261213.csv](TAI_KHOAN_NHAN_VIEN_20261213.csv). Tệp không chứa mật khẩu.

## Cách thực hiện và kiểm tra

- Công cụ standalone `tools/production-accounts`, chạy tại `/opt/nhattangroup/staging/accounts-20261213/`; đọc chuỗi kết nối từ môi trường Web hiện hành, không in thông tin đăng nhập SQL.
- Kiểm tra trước ghi: 27 tên đăng nhập chưa tồn tại, nhân viên/nhóm hợp lệ; không pending migration. Mật khẩu được băm bằng PasswordHasher Identity với salt riêng cho từng người, tệp hash tạm được giới hạn quyền truy cập.
- Transaction Serializable và khóa cấu hình Authorization V2 hiện có. Tạo qua UserManager, gán đúng một nhóm và một scope, lưu audit tạo tài khoản và cập nhật policy version. Không thay schema, không seed, không gửi email.
- Commit: Created=27, Skipped=0, Verified=27. Đối chiếu trạng thái trước/sau trong RAM xác nhận 4 tài khoản cũ và toàn bộ vai trò/grants cũ được giữ nguyên. Không tạo thêm SuperAdmin.
- Chạy lại kiểm tra độc lập sau commit: 27 tài khoản tồn tại, ToCreate=0; đủ liên kết nhân viên, một vai trò/người, scope hợp lệ, không có override riêng hay quyền Accounts.Edit. Đối chiếu đủ 27 hash đã lưu với đầu vào chuẩn bị; không xuất hash/mật khẩu.
- Tổng tài khoản sau tạo: 31. Web và Worker vẫn active, không restart dịch vụ khi tạo tài khoản. Không thay dữ liệu nghiệp vụ, nhân viên hoặc dữ liệu chấm công.
- Đã xóa tệp hash đầu vào tạm ở cả máy Windows và VPS sau khi xác minh.

Có thể chạy lại kiểm tra không ghi dữ liệu trên VPS:

```bash
python3 /opt/nhattangroup/staging/accounts-20261213/run.py --verify
```
