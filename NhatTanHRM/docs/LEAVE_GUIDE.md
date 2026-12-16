# Quản lý nghỉ phép

## Nhân viên

1. Mở **Xin nghỉ phép, tăng ca → Nghỉ phép** hoặc tab **Yêu cầu → Nghỉ phép** trên điện thoại. Danh sách hiển thị đơn của bạn và số dư theo năm, đơn vị.
2. Chọn **Tạo đơn**, chọn loại nghỉ, khoảng ngày và lý do. Để trống cả hai ô giờ nếu nghỉ cả ngày. Với nghỉ theo giờ, nhập giờ bắt đầu và kết thúc theo giờ Việt Nam. Khoảng nhiều ngày được đối chiếu với lịch đã công bố, kể cả phần ca qua đêm rơi vào ngày nghỉ.
3. Đính kèm PDF tối đa 2 MB nếu loại nghỉ yêu cầu minh chứng. Chỉ người tạo và người có quyền xử lý đơn được tải tệp.
4. Mở đơn để xem lịch liên quan và kết quả. Có thể hủy đơn đang chờ duyệt bằng cách nhập lý do. Liên hệ người duyệt nếu đơn đã được chấp thuận.

## Người duyệt

- Mỗi phòng ban có thể có nhiều người duyệt. Phạm vi được xác định theo phòng ban hiện tại của người gửi. Chức vụ được bật quyền toàn bộ phòng ban và **SuperAdmin** có thể xử lý ở mọi phòng ban. **Admin** của chi nhánh tiếp tục xử lý nếu không có người duyệt phòng ban khác với người gửi. Hệ thống chặn tự duyệt.
- Có thể gửi và duyệt đơn trước khi lịch được công bố. Khi thiếu giờ làm theo lịch trong khoảng nghỉ, người duyệt nhập số giờ, ngày hoặc công được xác nhận. Khi có lịch đã công bố hoặc đã khóa, hệ thống tính lại khoảng nghỉ và bỏ thời gian nghỉ giữa ca không tính giờ. Đơn tính theo giờ dùng phút đối chiếu. Nghỉ cả ngày theo đơn vị ngày đếm ngày có giờ làm. Với ngày lẻ hoặc đơn vị công, nhập số lượng được phép trong giới hạn lịch. Đối với đơn vị công, ca liên quan phải có công quy đổi.
- Đơn trừ phép năm được kiểm tra số dư khi duyệt. Đơn qua năm phải tách để ghi đúng số dư của từng năm. Hủy đơn đã duyệt sẽ hoàn lại đúng số lượng đã trừ. Từ chối và hủy cần lý do.
- Đơn đã duyệt thay thế phần giờ trùng ca trên lịch quản lý và lịch cá nhân. Lịch hiển thị tên loại nghỉ và phần giờ làm còn lại. Ca gốc được giữ để khôi phục phần hiển thị nếu đơn bị hủy. Dữ liệu đơn đã duyệt có truy vấn dùng lại cho bảng công. Việc hiển thị theo kỳ công và kiểm tra kỳ đã khóa sẽ được tích hợp khi có phân hệ bảng công.

## SuperAdmin

Trong **Phòng ban**, chọn một hoặc nhiều người ở mục **Người duyệt đơn nghỉ phép, tăng ca**. Trong **Chức vụ**, bật **Duyệt đơn nghỉ phép, tăng ca của tất cả phòng ban** cho chức vụ cần cấp quyền, chẳng hạn Giám đốc.

Mở **Loại nghỉ và số dư phép** để tạo hoặc sửa loại nghỉ, đặt đơn vị giờ/ngày/công, quyền hưởng lương, trừ phép năm, yêu cầu minh chứng và trạng thái sử dụng. Đơn đã gửi giữ thuộc tính tại thời điểm gửi. Trong **Số dư phép**, tìm nhân viên và nhập tổng được cấp cho từng năm và đơn vị, kèm lý do. Lịch sử ghi nhận cấp, trừ và hoàn phép. Chưa có cấp phép hoặc chuyển dư tự động.
