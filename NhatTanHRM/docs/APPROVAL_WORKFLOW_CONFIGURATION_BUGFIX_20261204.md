# Sửa lỗi cấu hình Quy trình duyệt — 04/12/2026

## Lỗi đã xác nhận

1. Trong modal cấu hình riêng nhân viên, nút submit đầu tiên là **Khôi phục mặc định**. Nhấn Enter trong ô tìm người duyệt kích hoạt implicit submit với `reset=true`, vô tình khôi phục kế thừa thay vì tìm kiếm. Đã tái hiện trên giao diện package production với route Playwright chặn request trước khi gửi: payload có `employeeId=1014`, `requestTypes=LEAVE`, `reset=true`. Không gửi POST thử này đến server production.
2. SaveWorkflow/SaveWorkflowBulk lưu nhiều loại yêu cầu trong cùng transaction. Nếu một loại không chấp nhận reviewer, tất cả thay đổi được rollback đúng quy tắc. Tuy nhiên Branch/Edit không render TempData Error/Success, khiến người dùng không thấy lý do từ chối hoặc xác nhận lưu.
3. Modal tìm tên reviewer bằng cách dò option của các select khác trên trang; reviewer chỉ có trong cấu hình riêng không có option ở nơi khác nên hiện `#1015`. Đã chuyển sang ánh xạ ID–tên từ dữ liệu panel, không phụ thuộc các ô tìm kiếm khác.
4. Partial loại yêu cầu luôn chỉ tích loại đang mở, dù cùng cấu hình đã lưu cho nhiều loại. Panel nay đọc các cấu hình active của đúng chi nhánh, so sánh tập reviewer ở từng cấp cho cùng đối tượng (chi nhánh/phòng ban/nhân viên) rồi tích lại các loại có cùng cấu hình. Modal cũng liệt kê mọi loại đã có cấu hình riêng của nhân viên; loại dùng người duyệt khác được giữ riêng, không tự tích để ghi đè. Đóng/mở modal nạp lại checkbox theo dữ liệu đã lưu, bỏ các lựa chọn chưa lưu của lần mở trước.

Đối chiếu SELECT production: hai override LEAVE cho employee 1014 và 1016 có IsActive=false; audit ghi Khôi phục cấu hình mặc định lúc 23:06:56 và 23:06:59 ngày 04/12/2026 giờ Việt Nam. Đây là bằng chứng server đã xử lý reset, không tự suy ra người dùng chủ ý nhấn nút. Chưa chứng minh mọi thao tác trước đó đều xuất phát từ Enter.

Bộ tìm reviewer hiện trả Luân cho nghỉ/tăng ca/giải trình, không trả Luân cho thay đổi hồ sơ. Chọn Luân rồi áp dụng thêm PROFILE_CHANGE có thể bị từ chối vì quyền loại này. Không tự cấp quyền hoặc thay người được chọn.

## Thay đổi tập trung

- branch-workflow.js chặn Enter trong ô tìm reviewer để không submit form.
- Modal đặt Lưu cấu hình riêng trước Khôi phục mặc định, tránh chọn reset làm submit mặc định.
- Branch/Edit render Success bằng role=status và Error bằng role=alert.
- Hai action lưu bổ sung tên loại yêu cầu thất bại và thông báo không loại nào trong lượt lưu được cập nhật. Giữ nguyên transaction, anti-forgery, quyền, ANY và ưu tiên Nhân viên → Phòng ban → Chi nhánh.
- Tên reviewer được đọc từ JSON serialize an toàn của ViewModel; không mở rộng truy vấn vượt bộ lọc quyền hiện có. Người không còn được phép nhìn thấy vẫn dùng nhãn dự phòng, không bỏ query filter để lấy tên.
- Dữ liệu các loại đơn được phục hồi từ cấu hình đã lưu; checkbox vẫn là phạm vi áp dụng cho lượt lưu, không phải công tắc Enabled. Không có loại nào tự bật hoặc bị xóa cấu hình khi bỏ tích.
- Không sửa Authorization V2, schema/migration hoặc dữ liệu production.

## Kiểm chứng

- Trước sửa: test hồi quy thất bại tại kiểm tra thông báo lỗi hiển thị.
- Sau sửa: **280 assertions workflow PASS**, database riêng `HRM_AuthorizationV2Test_20261204_a518e94f`. Có kiểm lỗi quyền ở loại thứ hai, rollback toàn bộ cấu hình và thông báo thành công sau khi lưu.
- Browser sau bản sửa modal: **29 checks PASS**, gồm Enter không tạo POST/reset, submit mặc định là Save, tên reviewer đúng sau lưu/mở lại, tích đủ các loại cùng cấu hình, không tích loại có reviewer khác và không giữ checkbox chưa lưu từ lần mở trước. Browser regression tiếp tục xác minh lưu/reload, desktop/mobile và quyền hạn chế.
- Bản mã cuối build Release: **0 lỗi, 0 cảnh báo**; workflow suite chạy lại **280 PASS**, bằng chứng mới tại `artifacts/approval-workflow/modal-build.txt`, `modal-suite.txt`, `modal-browser.txt`. Ảnh modal mobile đã kiểm trực tiếp: `modal-saved-reviewer-mobile.png` cùng thư mục.
- `git diff --check` PASS.
- Bằng chứng: `artifacts/approval-workflow/feedback-before-fix.txt`, `feedback-after-fix.txt`, `feedback-browser.txt`, `artifacts/software-release/schema-activation/enter-submit-diagnosis.json`.

## Trạng thái production và bước tiếp theo

Mới sửa source và kiểm thử riêng. Production vẫn package 2026.12.04.1; không sửa file bất biến, restart, Apply, cleanup, ghi journal, đổi quyền hoặc sửa cấu hình reviewer trong lượt sửa lỗi này. Không tác động ISUP Worker, không tạo đơn giả. Chưa chuẩn bị/nghiệm thu package phát hành mới trong lượt này; không coi source tests là nghiệm thu package mới.

Trong lúc chưa có bản sửa production: không nhấn Enter trong ô tìm người duyệt; dùng nút **Lưu cấu hình riêng** rõ ràng. Nếu áp dụng nhiều loại, reviewer cần đủ quyền ở từng loại, đặc biệt PROFILE_CHANGE. Người dùng tự chọn hoặc cấp quyền; không tự khôi phục các override đã reset.

Để đưa bản sửa vào production cần chuẩn bị package version mới dạng binary-only, migration list rỗng theo history hiện tại, ký bằng khóa production hiện có, nghiệm thu đúng package và preflight/backup theo Release Coordinator. Dừng trước production Apply để người dùng phê duyệt, theo giới hạn triển khai đã đặt từ đầu phiên. Không vá trực tiếp package 2026.12.04.1 hoặc sửa hash để bỏ gate.
