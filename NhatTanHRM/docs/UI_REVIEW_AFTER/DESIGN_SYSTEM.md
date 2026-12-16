# Quy chuẩn giao diện Nhật Tân HRMS

Phạm vi: MVC/Razor và Bootstrap hiện tại. Không đổi model nghiệp vụ, quyền, công thức hoặc cơ chế phê duyệt.

## Nền tảng

- Màu nhận diện `#dc2626`, font Arial. Giữ logo hiện có.
- Cỡ chữ: tiêu đề trang 22px, tiêu đề khu vực/modal 16px, nội dung 14px, thông tin phụ 12px. Icon giữ kích thước riêng; không ép toàn bộ phần tử trong modal kế thừa một cỡ chữ.
- Padding trang desktop 20px, mobile 12px; safe-area được cộng tại khung trang, header, thanh điều hướng dưới. Không cộng lặp tại body trên iOS PWA.
- Khoảng cách 8/12/16/24px; card 10px, nút/input 6–8px. Điều khiển desktop tối thiểu 36px, mobile 44px; textarea và bộ chọn chuyên biệt giữ kiểu phù hợp.
- Sidebar desktop 250px, thu gọn 68px; mobile dùng offcanvas và thanh điều hướng dưới như trước.

## Tổ chức CSS

`design-system.css` đặt biến và thành phần Bootstrap trong `.hrms-ui`; không dùng selector `*` ép typography, không đặt width/min-width chung cho bảng lịch, Kanban hoặc ma trận. Trang đăng nhập, khôi phục và tuyển dụng nạp cùng quy chuẩn, giữ layout riêng.

`app-layout.css`/`sidebar.css` quản lý khung; `modal-layout.css` quản lý khung modal. CSS tính năng vẫn chỉ tải tại những trang dùng tính năng đó. Các thay đổi riêng cho lịch, công việc và dashboard nằm trong CSS của từng module.

Bootstrap 5.3.3 và Bootstrap Icons 1.11.3 được phục vụ từ `wwwroot/lib`, giữ nguyên phiên bản và giấy phép. Menu/modal không phụ thuộc CDN khi mạng ngoài bị gián đoạn.

Giữ `!important` ở những chỗ cần thắng Bootstrap utility có `!important` (ví dụ hiển thị thông tin ca trong chế độ danh sách), hoặc bảo vệ `[hidden]`. Không dùng `!important` cho thang chữ chung.

## Thành phần

- Bảng: tiêu đề rõ, padding 8×12px; bảng rộng có vùng cuộn riêng. `data-mobile-list` chuyển thành thẻ; `data-mobile-compact` bố trí hai cột. STT chỉ là số thứ tự trình bày, được ẩn trên mobile; các trường nghiệp vụ giữ nguyên.
- Nhân viên: ưu tiên tên, mã, trạng thái; thao tác nằm trong menu ba chấm. Các endpoint và bước xác nhận xóa giữ nguyên.
- Bộ lọc: giữ tìm kiếm/chi nhánh ở vùng chính; phần nâng cao dùng `details/summary`, cùng form và cùng tham số GET. Thu gọn không xóa giá trị lọc.
- Tab, phân trang, badge, alert và tooltip dùng Bootstrap; thông tin phụ tối thiểu 12px ở các thành phần đã chuẩn hóa. Giữ nhãn/trạng thái bàn phím.
- Loading: trong vùng đang tải, trì hoãn hiển thị ngắn để tránh nhấp nháy. Giữ nội dung nền trong khi chờ; lỗi mạng có phản hồi và cho phép thử lại.
- Modal S/M/L/XL theo Bootstrap (`modal-sm`, mặc định, `modal-lg`, `modal-xl`). Record modal chọn cỡ theo loại hồ sơ/số trường. Header/footer không cuộn theo body. Với form một phần, footer chuyển kích hoạt về điều khiển gốc để giữ submitter, validation, CSRF và script biểu mẫu; đồng bộ trạng thái disabled khi đang lưu. Form nghiệp vụ nhiều thao tác giữ bố cục chuyên biệt.
- Tài khoản: hồ sơ, đổi mật khẩu, đăng xuất nằm trong một menu. Đăng xuất tiếp tục là POST có anti-forgery. Header hiển thị thương hiệu, trang hiển thị tiêu đề một lần.

## Module đặc thù

- Dashboard dùng một cây nội dung responsive; dữ liệu và thành phần vẫn theo model/quyền của tài khoản.
- Công việc giữ folder Cá nhân/Không gian chung, List/Kanban/Lịch và cây nhiều cấp. Mobile List thành thẻ; thống kê cuộn trong vùng riêng, bộ lọc phụ thu gọn. Không đổi quyền kéo thả hoặc endpoint ghi.
- Chấm công/lịch cá nhân: mobile có Danh sách ngày/Lưới lịch; dùng lại cùng nội dung ngày và cửa sổ chi tiết. Desktop giữ lịch. Chuyển bố cục không phát sinh ghi dữ liệu.
- Chốt công: chi nhánh không có nhân viên mặc định thu gọn; tiêu đề giữ số nhân viên, mục cần xử lý, thời điểm tính và trạng thái.
- Lương: giữ tìm kiếm, chi nhánh và nút lọc; các trường ngày hiệu lực, mẫu, phòng ban, chức vụ và thiếu cấu hình nằm trong bộ lọc nâng cao, không bỏ trường.

## Kiểm tra khi bổ sung màn hình

Kiểm cả 1920×1080, 1366×768, 768×1024 và 390×844; kiểm overflow ở document và modal, điều khiển bàn phím, lỗi Console, validation, GET/AJAX và giữ trạng thái. Không dùng dữ liệu thật để thử thao tác ghi. Báo cáo nghiệm thu ghi rõ phần không có dữ liệu hoặc không đủ quyền.
