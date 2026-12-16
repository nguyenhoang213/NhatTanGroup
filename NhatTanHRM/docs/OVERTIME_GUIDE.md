# Quản lý tăng ca

## Nhân viên

Mở **Xin nghỉ phép, tăng ca → Tăng ca** hoặc tab **Yêu cầu → Tăng ca** trên điện thoại. Chọn chi nhánh, ngày giờ theo HH:mm, lý do và nội dung công việc. Với ca qua đêm, chọn ngày kết thúc tương ứng. Nếu có nghỉ, nhập ngày giờ bắt đầu nghỉ và số phút nghỉ. Một đơn ghi một khoảng tối đa 24 giờ. Khi nhập đủ thời gian, bảng xem trước đối chiếu lịch và hiện loại tăng ca, thời lượng và hệ số từng khoảng. Khoảng chưa đủ căn cứ sẽ ghi **Cần kiểm tra**.

## Người duyệt

- Hệ thống gửi đơn đến những người được phân công ở phòng ban hiện tại của người gửi. Chức vụ được cấp quyền toàn bộ phòng ban và SuperAdmin có thể xử lý toàn hệ thống. Khi không có người duyệt phòng ban khác với người gửi, Admin của chi nhánh thực hiện vẫn có quyền xử lý. Hệ thống chặn tự duyệt.
- Có thể thu hẹp giờ được duyệt hoặc điều chỉnh sau duyệt khi chưa xác nhận tính lương. Sau khi có dữ liệu chấm công đã ánh xạ tại chi nhánh thực hiện, chọn hai lượt, nhập số phút nghỉ và giờ nghỉ nếu có. Chi tiết đơn hiển thị chênh lệch giữa số phút thực tế và số phút duyệt.
- Khi xác nhận tính lương, chọn khoảng nằm trong cả giờ thực tế và giờ duyệt. Hệ thống loại phút nghỉ, tự chia theo giờ và loại ngày, chặn khoảng trùng ca và yêu cầu hệ số xác nhận cho từng khoảng. Các thông tin dùng chuyển lương được lưu cùng mã phiên bản. Đơn cũ đã xác nhận theo cách thủ công vẫn giữ dữ liệu lịch sử, cần rà soát riêng trước khi chuyển vào luồng tính lương theo khoảng.
- **Tổng hợp tăng ca** hỗ trợ lọc tên, mã, chi nhánh, phòng ban, tháng/năm, khoảng ngày và trạng thái. Có thể xem theo nhân viên và xuất Excel. Báo cáo hiển thị số giờ, loại và hệ số đã xác nhận trong khoảng lọc.

## Quản trị hệ thống

Cấu hình `Overtime:Limits:<BranchId>` bằng các khóa `Confirmed`, `DailyMinutes`, `MonthlyMinutes`, `AnnualMinutes` sau khi xác nhận quy định áp dụng. Chưa có cấu hình xác nhận thì vẫn gửi đơn được, nhưng hệ thống chặn duyệt và xác nhận tính lương. Kiểm tra cộng cả đơn đã duyệt của nhân viên ở các chi nhánh khác. Với khoảng qua ngày, toàn bộ phút của đơn được đối chiếu theo từng ngày/kỳ liên quan để tránh bỏ lọt giới hạn. Đây là chặn kỹ thuật theo cấu hình; người duyệt vẫn phải kiểm tra quy định áp dụng và các ngoại lệ trước khi duyệt.

**SuperAdmin** có thể quản lý ngày lễ nhiều ngày trong danh mục ngày lễ. Tại **Cấu hình hệ số tăng ca**, nhập bảy tỷ lệ theo phần trăm và chọn ngày hiệu lực. Các số gợi ý chỉ hiện khi chưa lưu cấu hình. Phiên bản mới được lưu ở trạng thái chưa xác nhận và chưa thể dùng để chốt lương.

Nguồn lương giờ và quyền xem tiền sẽ đến từ phân hệ tiền lương. Trong giai đoạn này chưa có tổng tiền trên báo cáo. Đối chiếu thực tế phụ thuộc dữ liệu chấm công đã ánh xạ.
