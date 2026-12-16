# Tạo tài khoản nhân viên theo yêu cầu ngày 13/12/2026

Danh sách cố định 27 người đã được đối chiếu bằng mã/ID nhân viên và tên, rồi xác nhận cách phân nhóm với người dùng. Nguyễn Vũ Long vào Ban giám đốc; Trịnh Đức Triển vào Quản lý cơ sở với All. Phạm Thị Thu Trang chọn NV000021 (Kế toán kho, Văn phòng), không phải nhân viên trùng tên NV000098. Không sửa chức danh hoặc chi nhánh hồ sơ.

Ứng dụng độc lập sử dụng ApplicationDbContext, UserManager, PasswordHasher và engine Authorization V2 hiện có; không chạy Web startup, migration, seeder, gửi email hoặc Worker.

- `--self-test`: kiểm tra danh sách và Identity hasher, không kết nối DB.
- `--prepare-hashes FILE`: nhận mật khẩu từ biến môi trường `HRM_NEW_ACCOUNT_PASSWORD`, chỉ ghi các hash có salt riêng. Tệp đầu vào tạm phải có quyền hạn chế và được xóa sau khi sử dụng. Không đưa mật khẩu vào mã nguồn, báo cáo hay tham số dòng lệnh.
- `--check`: trên Linux, đọc ConnectionStrings__DefaultConnection từ môi trường triển khai, chỉ chấp nhận HRM_DB qua SQL Docker loopback. Đối chiếu hồ sơ, tài khoản trùng/liên kết, email và nhóm hiện có; không ghi dữ liệu.
- `--apply HASH_FILE`: transaction Serializable và khóa cấu hình Authorization V2 hiện có. Tạo tài khoản bằng UserManager với hash Identity đã chuẩn bị, gán đúng một nhóm và một scope, thêm audit tạo tài khoản và tăng policy version. Không ghi đè hoặc đặt lại mật khẩu tài khoản đã tồn tại. Nếu có xung đột thì rollback.
- `--verify`: đối chiếu toàn bộ tài khoản đã tạo, nhóm/scope, nhân viên liên kết và trạng thái quyền hiệu lực. Không ghi dữ liệu.

Trong transaction áp dụng, chụp trạng thái tài khoản cũ và nhóm/quyền trong RAM để đối chiếu trước commit; không xuất các hash/stamp trong trạng thái đó. Không tạo file sao lưu DB. Không thay đổi nhóm, grants, override của tài khoản cũ, metadata hồ sơ hoặc database schema.

Triển khai chỉ chạy công cụ standalone; không khởi động lại Web, SQL hoặc Worker. Tệp CSV bàn giao nằm tại docs/TAI_KHOAN_NHAN_VIEN_20261213.csv, không chứa mật khẩu.

## Bổ sung danh sách khách sạn và nhà hàng

`accounts-hotels-20261213.csv` chứa 89 tài khoản theo ảnh tiếp theo của người dùng, mã NV000031–NV000119. `prepare-hotel-plan.py` kiểm danh sách và tạo `artifacts/production-accounts/hotels/plan.json`; đặt `HRM_ACCOUNT_PLAN` trỏ tới tệp này khi chạy công cụ. Không đặt biến này vẫn dùng danh sách 27 người ban đầu. Mật khẩu tiếp tục nhận riêng qua biến môi trường, không lưu vào CSV/JSON kế hoạch.

85 người dùng Nhân viên/Self. Theo xác nhận, Trần Thị Thúy Ngọc và Nguyễn Thị Ngọc Huyền dùng Trưởng bộ phận/OwnBranch vì hồ sơ chưa có phòng ban; Nguyễn Ngọc Nam và Nguyễn Mạnh Hùng dùng Quản lý cơ sở/OwnBranch. Nguyễn Quang Hiệp là Nhân viên/Self. Giữ chi nhánh và chức danh hiện có trong HRM_DB, kể cả khi tên cơ sở trên ảnh là tên cũ. Hai người tên Lê Minh Hoàng liên kết lần lượt NV000060 và NV000070; Phạm Thị Thu Trang trong đợt này là NV000098.

`run-hotel-batch.py` dùng môi trường Web hiện tại trên VPS để chạy `--check`, `--apply`, `--verify`. `verify-hotel-batch.py` kiểm độc lập vai trò/phạm vi/liên kết và đối chiếu hash trong RAM, không xuất hash hoặc mật khẩu; xóa tệp hash đầu vào trên VPS sau khi đạt. Khi chạy lại kiểm tra sau khi đã xóa hash, chỉ dùng `run.py --verify`.
