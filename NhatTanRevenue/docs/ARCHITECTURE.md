# Kiến trúc và phạm vi tích hợp

## Luồng dữ liệu

`ViewModel → khung Razor → bộ lọc JavaScript → controller → RevenueService → IRevenueDataSource`.

`MockRevenueDataSource` cung cấp danh mục cơ sở, giao dịch tổng hợp, số đêm phòng, số lượt thuê, chỉ tiêu theo ngày, trạng thái phòng và nhật ký mô phỏng. `RevenueService` chịu trách nhiệm tổng hợp, tính tỷ lệ có trọng số, chia nhóm và đối chiếu kỳ. View không chứa số liệu kinh doanh cố định.

Chart.js nhận dữ liệu từ endpoint cùng origin. Đổi bộ lọc, tab và trang chức năng qua fetch/History API, không tải lại toàn trang. Direct link của mỗi menu vẫn do MVC phục vụ, hỗ trợ nút Back/Forward. Yêu cầu trả về chậm được đánh số để tránh ghi đè kết quả mới bằng dữ liệu cũ.

`ExcelExport` tạo XLSX bằng Open XML trong ZIP, không phụ thuộc Excel hoặc thư viện trả phí. Giá trị số dùng ô số, chuỗi dùng inline string và được escape bằng XmlWriter. Xuất giao dịch áp dụng kỳ, cơ sở, nhóm và từ khóa đang lọc; file tổng hợp áp dụng bộ lọc chung. Báo cáo in dùng stylesheet print.

## Thay bằng nguồn thật

Interface này là hợp đồng nội bộ của ứng dụng, **không phải mô hình API OHOTEL**. Khi có tài liệu, thêm adapter để ánh xạ dữ liệu được xác nhận vào các DTO nội bộ. Đăng ký provider thay thế tại `Program.cs`; giữ nguyên tính toán và giao diện khi các trường thực tế đáp ứng được hợp đồng.

Cần xác nhận trước khi tích hợp:

- Cơ chế xác thực, cấp quyền, URL, giới hạn gọi và phân trang của API.
- Danh mục 9 cơ sở chính thức, mã ánh xạ, phòng và loại phòng.
- Ngày kinh doanh, múi giờ, doanh thu đã ghi nhận, thuế/phí, giao dịch hủy và điều chỉnh.
- Cách tính thuê giờ/qua đêm/theo ngày; số đêm phòng, phòng ngừng khai thác và công suất.
- Kênh bán và quy tắc phân loại doanh thu dịch vụ.
- Đồng bộ lần đầu/lịch sử, đồng bộ tăng dần, chống trùng, xử lý lỗi/thử lại.
- Tính đầy đủ của dữ liệu và quy tắc hiển thị N/A khi API không cung cấp trường tương ứng.

Tài khoản, phân quyền sản phẩm và lưu trữ bền vững chưa triển khai trong giai đoạn giao diện. Ứng dụng mặc định chỉ chạy localhost để nghiệm thu. Trước khi đưa dữ liệu thật lên môi trường dùng chung cần thiết kế xác thực và lưu trữ trong một phạm vi triển khai riêng được duyệt.

## Đã chủ động giới hạn

Không cấu hình bí mật OHOTEL, không gọi API, không tạo kết nối database, không migration, không tác động các hệ thống khác. Nút đồng bộ chỉ ghi nhật ký mô phỏng với 0 bản ghi nhập mới. Không có nghiệp vụ đặt phòng, nhận phòng, trả phòng hay thanh toán.

Cấu hình Data Protection tạm thời và loại bỏ bước khởi tạo key ring dùng chung của profile Windows, vì bản mô phỏng không có phiên đăng nhập hoặc payload mã hóa cần lưu lâu dài. Khi triển khai xác thực cần cấu hình riêng và thay lại theo thiết kế bảo mật của sản phẩm.
