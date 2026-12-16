# Kiểm tra giao diện mobile toàn hệ thống — 09/12/2026

## Bổ sung theo ảnh giao diện người dùng gửi — 09/12/2026

- Nhân viên, nhân viên thử việc, quản lý chấm công, ánh xạ ID máy và sự kiện chấm công dùng thẻ **hai cột** trên mobile, giữ đầy đủ thông tin/nút thao tác. Thao tác dài và dòng trống chiếm đủ chiều ngang. Desktop tiếp tục dùng bảng.
- Lịch chấm công cá nhân và lịch của nhân viên trong quản lý dùng vùng cuộn ngang riêng, giữ chiều rộng ô ngày; giờ chấm không bị bẻ thành nhiều dòng. Ngày chưa xếp ca hiện tối đa ba lần chấm cùng số lượt còn lại; chọn ngày vẫn xem đủ dữ liệu gốc trong modal. Bổ sung khoảng trống để tuần cuối không bị menu mobile che.
- **140 kiểm tra trình duyệt đạt**, dùng ngày RAM có 15 lần chấm và đọc các danh sách/lịch nhân viên hiện có qua fixture SQL chỉ đọc. Kiểm 360/390/430/768/1366 px, modal bằng bàn phím, toàn bộ 15 lượt trong chi tiết, cuộn ngang cục bộ, nhãn thẻ, ô ID còn sửa được và giữ CSRF; không gửi yêu cầu ghi hoặc liên hệ thiết bị.
- Release build đạt 0 lỗi/0 cảnh báo. Đã nạp bản Release mới lên Development `https://localhost:7191` / `http://localhost:5058` sau khi xác minh và dừng đúng host Debug cũ chỉ nghe loopback. Smoke đăng nhập, trang nghiệp vụ cơ bản, CSRF và đăng xuất đạt. Không thay database, Production hoặc ISUP Worker.

Nguồn regression: `tests/NhatTanHRM.Tests/AuthorizationV2/browser-attendance-mobile.py`. Log và ảnh riêng tư: `artifacts/attendance-mobile-fix-20261209`. Đây là lượt bổ sung cho các trường hợp nội dung dày và thẻ quá dài được ảnh thực tế chỉ ra; không thay thế bằng chứng và giới hạn của đợt rà bên dưới.

## Phạm vi và kết quả

Hoàn tất phạm vi rà giao diện trên Edge mô phỏng màn hình **360×844, 390×844, 768×844**. Dùng hai tài khoản hiện có (quản trị không liên kết nhân viên và tài khoản liên kết nhân viên) qua fixture MVC/Identity chỉ đọc SQL. Interceptor chặn mọi câu SQL ghi; trình duyệt chặn các yêu cầu thay đổi dữ liệu sau bước cấp cookie riêng cho fixture. Không cấp quyền, thay mật khẩu, gửi email hoặc tạo dữ liệu thử trong HRM_DB.

Tiến độ đợt rà mobile: **100% phạm vi nêu trong báo cáo**. Release build cuối đạt 0 lỗi/0 cảnh báo; 529 kiểm tra Authorization V2/nghiệp vụ và 747 kiểm tra HTTP đạt, còn 2 giới hạn provider RAM đã ghi riêng. EF xác nhận model khớp migration hiện hành. Website Development chạy bản mới tại localhost:7191/5058. Các fixture RAM/SQL chỉ đọc đã dừng, tệp phiên tạm đã xóa.

| Bộ kiểm tra | Kết quả cuối |
| --- | --- |
| 56 đường dẫn trang × 2 tài khoản × 3 kích thước, thêm menu và 14 modal | **264 đạt, 87 không được cấp quyền, 0 lỗi còn mở**; các lượt bị từ chối quyền không tính là đã kiểm giao diện trang đó |
| 14 form/modal × 3 kích thước, có chuyển tab | **42 đạt**, không lỗi JavaScript/yêu cầu ghi dữ liệu |
| Hồi quy form tăng ca và API xem trước chỉ đọc | **26 đạt**, kiểm bật/tắt nghỉ, số phút 120 → 105 → 120, binding, CSRF và độ rộng ở cả ba kích thước |
| Form công việc RAM, desktop/390px | **38 đạt** |
| Lịch cá nhân RAM, desktop/390px | **36 đạt** |
| Báo cáo công việc RAM | **25 đạt** |
| Dashboard công việc RAM | **23 đạt** |
| Thiết lập/bảng lương RAM, desktop/390px | **68 đạt** |
| Tuyển dụng công khai thật, thao tác thành công mô phỏng | **28 đạt** |
| Quên mật khẩu/đường lỗi OTP, không gửi thư/đổi mật khẩu thật | **20 đạt** |

Các nhóm số đếm có thể kiểm trùng, không cộng thành số chức năng. File `results.json` giữ lần rà phát hiện 3 lỗi của cùng form tăng ca ở ba kích thước; `resolved-results.json` giữ kết quả cuối sau chạy `browser-overtime-mobile.py` thành công. Không xóa bằng chứng lỗi ban đầu.

Đã rà tổng quan, quản lý nhân sự/nhân viên thử việc, tài khoản, chi nhánh/phòng ban/chức vụ/loại hợp đồng, hợp đồng, tuyển dụng, địa chỉ, ca làm/mẫu lịch/xếp lịch, công/chốt công, nghỉ phép/tăng ca, đơn/duyệt, công việc, lương, bản tin, phân quyền và các trang cá nhân được cấp quyền. Kiểm tra menu đóng/mở, độ rộng toàn trang, vùng cuộn bảng riêng, tab, form/modal, CSRF và lỗi JavaScript. Các màn hình công việc/lương còn có kiểm tra tương tác bằng dữ liệu RAM.

## Lỗi đã sửa

1. **Chú thích lịch bị co thành cột chữ trên màn hình nhỏ.** Gom dấu chỉ thị với nhãn và cho hàng chú thích xuống dòng. Đã kiểm ảnh lịch thật và lịch thử việc mô phỏng.
2. **Form đăng ký tăng ca lỗi JavaScript khi mở.** Form dùng danh sách khoảng nghỉ, còn script xem trước và phía lưu chỉ xử lý một khoảng nghỉ với `BreakDate/BreakTime/BreakMinutes`. Đồng bộ biểu mẫu với nghiệp vụ đang lưu: một khoảng nghỉ/đơn, ngày/giờ/số phút; bật/tắt sẽ bật/tắt validation, xóa và bỏ gửi khoảng nghỉ khi không chọn. Script xem trước chịu được phần tử tùy chọn vắng mặt và nghe sự kiện của form. Biểu mẫu cũ gửi collection bị trả lỗi rõ ràng để tải lại, không bỏ qua dữ liệu nghỉ. Không thay schema hoặc cách tính lương tăng ca.

Lần đầu bộ rà gọi nhầm `News/Create`; đã sửa sang màn hình soạn `News/Edit` hiện có. Kiểm modal dùng kích thước vùng `.modal-body` thay cho fragment con để không báo nhầm gutter âm hợp lệ của Bootstrap. Hai chỉnh sửa này thuộc bộ kiểm tra, không tính là lỗi ứng dụng.

## Bằng chứng và giới hạn

Nguồn kiểm tra: `tests/NhatTanHRM.Tests/AuthorizationV2/browser-mobile-system.py`, `browser-mobile-forms.py`, `browser-overtime-mobile.py`. Chạy fixture bằng `--serve-system-sql-read-ui`. Fixture chỉ mở cổng loopback ngẫu nhiên, cookie/key riêng tạm thời; không dùng Program ứng dụng, không chạy Worker. File phiên cục bộ được xóa khi dừng fixture. Ảnh có thể chứa dữ liệu nhân sự nên chỉ giữ trong `artifacts/mobile-review-20261209`, không đưa vào Git hoặc báo cáo công khai.

Đây là kiểm tra trình duyệt mô phỏng mobile, chưa thay việc thao tác trên thiết bị Android/iOS thật. Không khẳng định đã nghiệm thu mọi tổ hợp dữ liệu/luồng ghi SQL, mọi chi tiết không có bản ghi mẫu, hoặc màn hình bị thiếu quyền. Không thử kết nối/đồng bộ máy chấm công theo yêu cầu. Không publish Production.
