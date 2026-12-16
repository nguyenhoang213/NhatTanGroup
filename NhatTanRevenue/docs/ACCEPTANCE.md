# Báo cáo nghiệm thu giao diện Nhật Tân Revenue

Ngày hoàn tất: 15/12/2026. Dự án: `C:\Users\hoang\source\repos\NhatTanRevenue`.

Ứng dụng độc lập ASP.NET Core MVC .NET 10 theo cấu trúc `src`, `tests`, `tools`, `docs`, `artifacts` của các dự án trong repos. Đã kiểm tra NhatTanHotel là website giới thiệu khách sạn và tham khảo phong cách giao diện NhatTanHRM. Người dùng đã chọn tạo dự án NhatTanRevenue riêng.

## Chức năng hoàn thành

| Trang | Nội dung và thao tác đã có |
|---|---|
| Tổng quan | 7 KPI với giá trị kỳ trước, chênh lệch và tăng trưởng; xu hướng, kỳ đối chiếu, doanh thu/tỷ trọng cơ sở, công suất, loại thuê, kênh bán, tiến độ kế hoạch; bảng đủ 11 cột, sắp xếp từng cột và mở chi tiết cơ sở. |
| Tình trạng phòng | Tổng hệ thống, 6 trạng thái màu theo yêu cầu, bảng từng cơ sở, lưới theo tầng, lọc cơ sở/tầng/loại/trạng thái, modal chi tiết phòng. |
| Doanh thu | Đủ 6 tab; biểu đồ theo ngày/tuần/tháng/quý/năm; tìm kiếm, sắp xếp, phân trang và xuất giao dịch XLSX theo bộ lọc. |
| Báo cáo so sánh | Nhiều cơ sở, các kỳ chuẩn và 2 khoảng tùy chỉnh, cùng kỳ năm trước; doanh thu, tăng trưởng, công suất, ADR, RevPAR, hoàn thành; đường/cột nhóm/cột chồng/tỷ trọng/bảng; đối chiếu kỳ dở dang theo số ngày tương đương. |
| Hiệu suất | Công suất, ADR, RevPAR, lượt thuê, đêm phòng, doanh thu/giao dịch; hiệu suất cơ sở, ngày trong tuần, loại phòng; heatmap tương tác theo tháng. |
| Kế hoạch | Đặt mục tiêu tháng/quý/năm từng cơ sở; cộng toàn hệ thống, thực tế, còn thiếu, tiến độ, cần đạt/ngày và dự kiến cuối kỳ; nút xem trọn tháng/quý/năm. |
| Báo cáo tổng hợp | Mẫu ngày/tuần/tháng/quý/năm/cơ sở/toàn hệ thống; xem trước, in và xuất XLSX. |
| Quản lý cơ sở | Danh mục với mã, tên, địa chỉ mẫu, số phòng, mã OHOTEL, hoạt động, kết nối và đồng bộ; tìm kiếm, thêm, sửa và xem chi tiết mô phỏng. |
| Đồng bộ dữ liệu | Cấu hình chờ API, tần suất mô phỏng, trạng thái từng cơ sở, thời điểm chạy mô phỏng, nhật ký, thành công/lỗi; đồng bộ thủ công không gọi API hay tạo giao dịch mới. |
| Cài đặt | Kỳ/đơn vị thời gian mặc định lưu theo trình duyệt; thông tin VND, múi giờ, nguồn dữ liệu, lịch sử và công thức chỉ số. |

Bộ lọc chung hỗ trợ chọn nhiều cơ sở, ngày chuẩn/khoảng tùy chỉnh và kỳ đối chiếu. Thay đổi thông qua fetch, không tải lại toàn trang. Có trạng thái loading, lỗi/thử lại và không có dữ liệu. Sidebar thu gọn trên desktop, menu đóng/mở trên mobile.

## Kết quả kiểm tra

- Build toàn bộ `NhatTanRevenue.slnx` Release: **thành công, 0 warning, 0 error**.
- **35 kiểm tra dữ liệu/tính toán đạt**: tổng theo cơ sở, biểu đồ, giao dịch, loại thuê, kênh bán; ADR/RevPAR/công suất có trọng số; loại phòng; sơ đồ phòng; lịch sử trên 24 tháng; kỳ đối chiếu; N/A; mục tiêu trọn tháng và phân bổ đến hiện tại; đồng bộ không nhập thêm dữ liệu; cấu trúc XLSX và ô số thật.
- **99 kiểm tra trình duyệt đạt**: 10 trang, preset ngày và đơn vị thời gian, lọc cơ sở, cập nhật không reload, tooltip, các chế độ/chỉ số so sánh, tùy chỉnh kỳ, phòng/modal, doanh thu 6 tab/tìm kiếm/sắp xếp/phân trang, mục tiêu tháng/quý/năm, 7 mẫu báo cáo/in, thêm/sửa cơ sở, đồng bộ, cài đặt, sidebar, lỗi/loading/empty, tải Excel và responsive. Không có lỗi JavaScript.
- Kiểm tra bổ sung sau rà soát: xu hướng tăng trưởng hiển thị phần trăm thay vì doanh thu tuyệt đối; đủ **10 trang ở cả desktop 1600px, tablet 820px và mobile 390px**, không tràn ngang toàn trang. Bảng nhiều cột cuộn trong vùng riêng.
- Đã sửa heatmap gây tràn ngang ở tablet và chụp lại bộ ảnh.
- **39 ảnh thực tế bằng Chrome**, gồm 30 ảnh của 10 trang ở 3 kích thước và 9 ảnh sơ đồ/modal/chế độ so sánh/kế hoạch trọn kỳ/loading/empty/error. Bộ ảnh cuối dùng đúng 9 khách sạn và mục tiêu ban đầu.

Log và kết quả máy đọc: `artifacts/browser-log.txt`, `artifacts/browser-results.json`, `artifacts/capture-log.txt`, `artifacts/server-log.txt`. File Excel kiểm tra: `artifacts/summary.xlsx`.

## Xem ảnh

Cập nhật biểu đồ trên Tổng quan: mỗi cơ sở có 2 cột đặt cạnh nhau, gồm doanh thu (VND, trục trái) và tổng lượt phòng bán (trục phải). Cột lượt phòng chồng 3 phần: nghỉ giờ, qua đêm, ngày đêm; tổng cộng khớp chỉ số lượt thuê từ nguồn mô phỏng dùng chung. Có bộ chọn ngày, ngày trước/sau, hôm nay, tooltip và bảng dữ liệu mở rộng. Bộ lọc cơ sở chung áp dụng cho biểu đồ này. Đã bổ sung 5 kiểm tra tính nhất quán, nâng số kiểm tra dữ liệu đạt lên **40**. Theo yêu cầu mới nhất, **không hiển thị khối “Tình trạng phòng hiện tại” trên Tổng quan**; sơ đồ ô phòng vẫn ở trang Tình trạng phòng riêng.

[Ảnh biểu đồ 2 cột theo cơ sở](../artifacts/screenshots/daily-sales-desktop.png).

Cập nhật trang tình trạng phòng theo yêu cầu: mặc định hiển thị các ô phòng của từng cơ sở; mỗi tầng một hàng, số phòng tăng dần 101–110, 201–210… Ô sẵn sàng xanh lá, phòng bẩn vàng, có khách đỏ, khách ra ngoài tím. Giữ bộ lọc tầng/loại/trạng thái, bảng tổng hợp tùy chọn và modal chi tiết. Đã build lại thành công và kiểm tra thứ tự phòng, màu nền thực tế, modal đúng cơ sở khi số phòng trùng nhau, không tràn trang ở desktop/tablet/mobile. Các ảnh tình trạng phòng và modal bên dưới đã được chụp lại.

Mở [mục lục ảnh nghiệm thu](../artifacts/screenshots/index.html). Mục lục có liên kết desktop/tablet/mobile cho từng trang và ảnh các trạng thái chi tiết.

- [Tổng quan desktop](../artifacts/screenshots/overview-desktop.png)
- [Tổng quan mobile](../artifacts/screenshots/overview-mobile.png)
- [So sánh doanh thu](../artifacts/screenshots/comparison-desktop.png)
- [So sánh tăng trưởng](../artifacts/screenshots/comparison-growth.png)
- [Sơ đồ phòng](../artifacts/screenshots/rooms-grid.png)
- [Kế hoạch trọn tháng](../artifacts/screenshots/plans-full-month.png)

## Phần chờ API và các giới hạn của bản mô phỏng

Chờ tài liệu xác thực, endpoint, danh mục chính thức, quy tắc doanh thu và định nghĩa chỉ số OHOTEL để xây dựng adapter, kết nối thật, ánh xạ mã và đồng bộ lịch sử/tăng dần. Trạng thái kết nối và đồng bộ thật hiện là N/A/chưa kết nối.

Tên và địa chỉ cơ sở là dữ liệu mẫu. Thay đổi cơ sở, mục tiêu và nhật ký chỉ lưu RAM đến khi khởi động lại; cơ sở mới không tự có lịch sử hoặc sơ đồ phòng. Tần suất đồng bộ lưu như tùy chọn giao diện, chưa chạy lịch tự động. Dự kiến cuối kỳ là phép ngoại suy theo tốc độ bình quân. Báo cáo Excel giao dịch và tổng hợp dùng chung dữ liệu; không xuất ảnh biểu đồ vào Excel.

Chưa triển khai tài khoản/phân quyền và lưu trữ bền vững trong giai đoạn giao diện này. Không tạo migration, thay đổi database, gọi API OHOTEL hay mở rộng nghiệp vụ đặt phòng/nhận phòng/trả phòng/thanh toán.
