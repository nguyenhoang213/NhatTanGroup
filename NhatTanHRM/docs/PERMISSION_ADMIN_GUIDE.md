# Hướng dẫn quản lý vai trò và phân quyền

## Quyền quản trị

Trong giai đoạn hiện tại, chỉ SuperAdmin mở được mục **Quản lý vai trò** và **Phân quyền tài khoản**. Quyền quản lý tài khoản nghiệp vụ không tự cấp quyền sửa vai trò hay quyền truy cập.

## Tạo vai trò và phân quyền module

1. Mở **Quản lý vai trò** rồi chọn **Tạo vai trò**.
2. Nhập tên, mã duy nhất, mô tả và trạng thái.
3. Mở **Phân quyền** tại vai trò vừa tạo.
4. Tìm theo module, chọn các quyền cần thiết và phạm vi Company, Branch, Department hoặc Self. Với Branch/Department, chọn ít nhất một ID.
5. Lưu. Mặc định các quyền không được chọn là từ chối.

Vai trò hệ thống SuperAdmin/Admin/Employee không thể xóa hoặc đổi tên. Vai trò đang được gán tài khoản không thể xóa; hãy chuyển tài khoản sang vai trò khác trước.

## Gán quyền cho tài khoản

1. Mở **Phân quyền tài khoản**, tìm tài khoản và chọn **Phân quyền**.
2. Gán không hoặc nhiều vai trò.
3. Với quyền trực tiếp, chọn kế thừa, cho phép riêng hoặc từ chối riêng. Deny áp dụng trên phạm vi đã chọn.
4. Chọn chi nhánh/phòng ban cụ thể nếu dùng scope tương ứng. Self lấy EmployeeID liên kết từ hồ sơ, không nhập thủ công.
5. Mở **Xem quyền hiệu lực** để kiểm tra nguồn cấp từ role, allow riêng và deny riêng trước khi xác nhận.

SuperAdmin không xuất hiện như role có thể gán. Không thể sửa quyền tài khoản SuperAdmin qua màn hình này.

## Lịch sử và phục hồi

Mục lịch sử phân quyền hiển thị actor, đối tượng, thay đổi trước/sau, thời gian và IP. Không chỉnh sửa/xóa log bằng giao diện. Đổi mật khẩu SuperAdmin dùng trang **Đổi mật khẩu** và yêu cầu mật khẩu hiện tại. Phục hồi mất quyền truy cập dùng tool ngoài giao diện sau khi build, cấu hình secret riêng và xác minh database có đúng một SuperAdmin; tool yêu cầu nhập lại chính xác UserId.

## Áp dụng migration

Không chạy trên Production trước khi sao lưu và restore thử. Migration cố ý không hỗ trợ rollback destructive. Xem `DEVELOPMENT_PROGRESS.md` và `PERMISSION_GUIDE.md` để biết trạng thái kiểm thử và các giới hạn phạm vi còn lại.