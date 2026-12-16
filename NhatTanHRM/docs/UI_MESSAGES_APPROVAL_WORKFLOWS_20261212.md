# Thông báo chung và trang Quy trình duyệt đơn — 12/12/2026

Trang mới: `/Branch/Workflows`, menu **Quản trị hệ thống → Phân quyền → Quy trình duyệt đơn**. Chọn chi nhánh và loại đơn để cấu hình; dùng lại `_WorkflowPanel`, tìm người duyệt và hai action lưu quy trình hiện hữu. Không tạo bảng, migration hoặc một bộ quy tắc duyệt khác.

- Trang và menu yêu cầu quyền `ApprovalWorkflows.View` hiện có. Chỉ liệt kê chi nhánh được phép; truyền chi nhánh ngoài phạm vi bị từ chối ở endpoint và action.
- Lưu vẫn yêu cầu `ApprovalWorkflows.Edit`, CSRF và kiểm tra nghiệp vụ/transaction cũ. Chế độ chỉ xem không có nút lưu mặc định/phòng ban; cấu hình nhân viên bị vô hiệu hóa thao tác sửa.
- Biểu mẫu trên trang riêng gửi `returnToWorkflows=true` để quay lại đúng trang, chi nhánh và loại đơn sau khi lưu hoặc khi có lỗi. Biểu mẫu ở tab chi nhánh giữ điều hướng cũ.
- Cảnh báo trước khi đổi chi nhánh hoặc loại đơn nếu có thay đổi chưa lưu. Lỗi tải cấu hình/người duyệt giữ thông tin phản hồi cụ thể từ máy chủ.

Thông báo kết quả chung dùng `_PageMessages` ở đầu nội dung trang. Đã bỏ các khối TempData Success/Error riêng trong 39 view, giữ các lỗi ModelState/validation tại biểu mẫu. Login và khôi phục mật khẩu cũng dùng thành phần chung trong bố cục riêng.

`RecordSaved` trả nội dung thành công trong JSON và tiêu thụ TempData tương ứng; không còn một thông báo JSON ở đầu trang và một thông báo TempData lặp lại trong bảng. Các lần cập nhật AJAX, mở chi tiết hoặc tạo danh mục tại chỗ đưa thông báo về cùng vị trí. Thông báo được xuất dưới dạng văn bản đã encode; hỗ trợ đóng, nội dung nhiều dòng và trạng thái trợ năng. Các phản hồi lỗi 400/409/422 giữ lý do/chi tiết validation; lỗi máy chủ cung cấp mã HTTP và hướng dẫn báo lỗi, không đưa trang stack trace vào giao diện.

Checkbox “Duyệt đơn nghỉ phép, tăng ca của tất cả phòng ban” đã bỏ ở cả tạo và sửa chức vụ. Action sửa không còn gán giá trị checkbox bị thiếu lên bản ghi, vì vậy giữ nguyên quyền duyệt đã có khi chỉ sửa tên/mô tả/trạng thái chức vụ. Không xóa cột hoặc tự chuyển quyền của bản ghi cũ.

Kiểm tra đã thực hiện:

- 572 kiểm tra Authorization V2 offline, gồm menu/endpoint mới, phạm vi chi nhánh, tiêu thụ thông báo và bảo toàn quyền chức vụ.
- 749 kiểm tra MVC/Identity/CSRF HTTP đạt, 0 lỗi; 2 trường hợp giới hạn bởi provider InMemory. Không chạy SQL, Worker hoặc thiết bị trong bộ kiểm này.
- 74 kiểm tra modal desktop/mobile, gồm một hàng nút, giữ upload/validation, không tạo footer từ form ẩn và thông báo kết quả chỉ xuất hiện ở đầu trang.
- 30 kiểm tra trình duyệt dùng Razor thật trong fixture RAM: chọn chi nhánh/loại đơn, thay đổi chưa lưu, chế độ chỉ xem, lỗi cụ thể, gộp thông báo và chống chèn HTML.
- 15 kiểm tra AJAX danh sách hiện có đạt.

Bằng chứng nằm trong `artifacts/isup-linux-probe/` và `artifacts/work-ui/`. Không dùng thao tác sửa dữ liệu HRM_DB để kiểm chứng những thay đổi này. Các giới hạn Worker Linux/kho khóa DPAPI trong `DEPLOYMENT_LINUX.md` vẫn áp dụng.
