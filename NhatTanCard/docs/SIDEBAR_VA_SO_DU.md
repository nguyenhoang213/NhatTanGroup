# Sidebar và số dư nhà cung cấp – 16/12/2026

Đã chuẩn hóa đúng bảy nhóm theo yêu cầu: Tổng quan, Thẻ giấy, Thẻ điện tử, Chính sách kinh doanh, Báo cáo, Danh mục, Hệ thống. Quản trị viên có 24 mục; nhân viên chỉ thấy mục theo quyền hiện có. Nhập/xuất/tồn/sêri/chuyển công ty thẻ giấy giữ nguyên route và nghiệp vụ.

Menu cao 38px, font 13px, icon 16px nét 1,7px. Tiêu đề nhóm cùng cỡ/màu/độ đậm; chỉ mục đang chọn có chữ đỏ và nền đỏ nhạt. Nhóm dùng `details/summary`, nhớ trạng thái qua localStorage, vẫn khởi tạo lại đúng khi danh sách tải bằng AJAX. Logo cố định, phần menu cuộn riêng với thanh cuộn mảnh. Có chế độ thu gọn icon và menu mobile.

Các mục dùng chức năng thật, không thêm trang mẫu:

- **Trả hàng và điều chỉnh điện tử:** danh sách các khoản trả/giảm và phiếu hủy từ dữ liệu hiện có, lọc theo ngày/đối tác/sản phẩm/loại, liên kết phiếu gốc. Thao tác tài chính giữ tại chi tiết phiếu.
- **Lợi nhuận:** route báo cáo tổng hợp hiện có với `focus=profit`, đọc doanh thu, giá vốn thực tế và hoa hồng. Kiểm tra quyền lợi nhuận hiện có; không cấp quyền mới.
- **Tài khoản / Phân quyền:** hai chế độ `section=accounts` và `section=permissions` của route `Catalog/Accounts`; dùng lại dịch vụ và quyền `accounts` hiện có.
- **Báo cáo chiết khấu thẻ giấy:** tổng hợp theo khách hàng trong cùng khoảng ngày của báo cáo doanh số thẻ giấy. Route báo cáo chiết khấu cũ vẫn hoạt động.
- **Báo cáo điện tử:** giữ chỉ tiêu chiết khấu và hoa hồng ngay trong báo cáo tương ứng, không thêm menu con báo cáo hoa hồng.
- **Danh mục:** đối tác dùng chung danh tính, hiển thị công ty đã có tài khoản điện tử. Sản phẩm dùng chung nhà mạng, phân loại Thẻ giấy/Topup/Pincode và giữ riêng tài khoản, giá vốn/tồn từng công ty. Không gộp dữ liệu tài chính giữa hai phân hệ.

Các route cũ, kể cả `ElectronicCards/Catalog`, `ElectronicCards/Report`, `Reports/Discounts`, `Catalog/Settings`, vẫn được giữ. Cài đặt không được đặt thành mục mới vì không nằm trong sidebar được yêu cầu. Không tạo chức năng giả để thay cho nghiệp vụ chưa có.

## Số dư của tôi tại nhà cung cấp

Theo xác nhận của người dùng, đây là **tiền công ty đã nạp và còn ở từng nhà cung cấp điện tử**, không phải quỹ tiền mặt.

- Trang **Tiền nạp và số dư** tách rõ “Số dư của tôi tại nhà cung cấp” với “Tiền khách hàng đã nạp cho công ty”.
- Có số đầu kỳ, tiền nạp, tiền mua thực tế, hoàn/điều chỉnh, cuối kỳ chọn và số dư hiện tại. Tiền còn dư và khoản còn nợ NCC hiển thị riêng, không bù thành một chỉ tiêu gây nhầm.
- Lịch sử, nạp và hoàn tiền theo từng nhà cung cấp/công ty dùng chứng từ và quyền hiện có. Không cho sửa trực tiếp con số số dư. Chỉ phiếu mua đã ghi sổ mới trừ tiền; hủy hợp lệ hoàn nguyên theo nghiệp vụ cũ.
- Danh mục đối tác điện tử có cột “Số dư của tôi tại NCC” liên kết đến phần quản lý số dư. Lọc tháng cũ vẫn hiển thị riêng số dư hiện tại để tránh hiểu nhầm số cuối kỳ là tiền còn hôm nay.

## Cơ sở hoa hồng

Chính sách mới mặc định **doanh thu bán thực tế**. Ví dụ cơ sở bán 15.000.000đ, thưởng 2% → 300.000đ; số tiền nhập 16.000.000đ không dùng để tính khoản thưởng này. Chính sách cũ/snapshot vẫn giữ nguyên cơ sở đã chọn. Tỷ lệ thực tế ở tổng hợp được thể hiện trên doanh thu.

## Kiểm tra và chạy thực tế

- Build thành công, không lỗi/cảnh báo. Không phát sinh migration cho đợt thay đổi giao diện này.
- 145 kiểm tra hồi quy nghiệp vụ/HTTP đạt, bao gồm bảy nhóm menu, một mục active, quyền báo cáo lợi nhuận, các route mới theo chế độ, số dư nhà cung cấp và ví dụ hoa hồng 15 triệu × 2%.
- 28 kiểm tra chỉ đọc SQL/Razor localhost đạt; không chèn fixture hoặc tạo user đăng nhập. Có 33 kiểm tra trình duyệt về kích thước, trạng thái nhóm, cuộn, active, default hoa hồng và số dư cá nhân.
- Ảnh trong `artifacts/redesign-ui/sidebar-desktop.png`, `sidebar-detail.png`, `sidebar-bottom.png`, `sidebar-compact.png`, `sidebar-mobile.png`, `my-supplier-balances.png`, `commission-revenue-default.png`.
- Ảnh được chụp từ HTML Razor dựng bằng dữ liệu SQL localhost trong ngữ cảnh kiểm tra chỉ đọc, chặn submit/fetch. Không phải ảnh một tài khoản người dùng đã đăng nhập.
- Bản mới chạy tại `http://127.0.0.1:5081`, dùng database hiện có `localhost/NhatTanCard_DB`, DLL cấu hình `Sidebar`. Không tạo database và không upload VPS.

Log: `artifacts/sidebar-regression.log`, `artifacts/sidebar-local-checks.log`, `artifacts/sidebar-ui-checks.log`. Sau kiểm tra database giữ 3 chứng từ giấy, 17 biến động giấy; điện tử/chứng từ tiền/chính sách hoa hồng vẫn trống. Chưa thử ghi sổ/chi trả thật hoặc cạnh tranh ghi trên database nghiệp vụ.
