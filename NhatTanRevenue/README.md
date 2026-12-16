# Nhật Tân Revenue

Ứng dụng quản lý doanh thu và giám sát khách sạn của Nhật Tân Group. ASP.NET Core MVC .NET 10, giao diện tiếng Việt, màu chủ đạo `#dc2626`, Arial, sidebar thu gọn, responsive, Chart.js phục vụ cục bộ.

**Toàn bộ dữ liệu là mô phỏng. Không kết nối OHOTEL, không database, không migration, không nghiệp vụ đặt/nhận/trả phòng hoặc thanh toán.**

## Chạy ứng dụng

Yêu cầu .NET SDK có khả năng build `net10.0` và .NET 10 ASP.NET Core Runtime.

```powershell
cd C:\Users\hoang\source\repos\NhatTanRevenue
dotnet run --project src/NhatTanRevenue.Web
```

Mở `http://localhost:5217`. Có thể mở `NhatTanRevenue.slnx` bằng Visual Studio.

```powershell
dotnet build NhatTanRevenue.slnx -c Release --disable-build-servers -m:1 -p:UseSharedCompilation=false
dotnet tests/bin/Release/net10.0/NhatTanRevenue.Tests.dll
```

Các cờ build tắt server dùng lại giúp tránh tiến trình MSBuild của phiên sandbox khác giữ quyền ghi thư mục đầu ra.

## Cấu trúc

```text
src/NhatTanRevenue.Web/
  Controllers/          Trang MVC và endpoint nội bộ phục vụ giao diện
  Models/               DTO truy vấn, giao dịch, phòng, chỉ số và ViewModel
  Services/             IRevenueDataSource, MockRevenueDataSource, RevenueService, ExcelExport
  Views/Dashboard/      Khung giao diện, cấu hình ban đầu từ ViewModel
  wwwroot/              CSS, JavaScript và thư viện biểu đồ cục bộ
tests/                  Kiểm tra tính toán, đối chiếu dữ liệu và XLSX, không cần NuGet test framework
tools/                  Kiểm tra trình duyệt và chụp ảnh thực tế
docs/                   Hướng dẫn nghiệm thu, kiến trúc và phạm vi chờ API
artifacts/              Log kiểm tra, file XLSX và bộ ảnh nghiệm thu
```

Ứng dụng không tham chiếu project, cấu hình, tài khoản hay dữ liệu của NhatTanHRM/NhatTanHotel. Chỉ tham khảo cấu trúc và phong cách; Chart.js được sao chép kèm giấy phép MIT để chạy độc lập.

## Dữ liệu và cách tính

- Ban đầu 9 khách sạn `NT01`–`NT09`; tên, địa chỉ và tình trạng là dữ liệu mẫu, chưa phải danh mục cơ sở đã được xác nhận.
- Lịch sử từ ngày 01/01 của năm hiện tại trừ 2 đến ngày khởi động ứng dụng theo múi giờ Việt Nam; luôn có trên 24 tháng. Sử dụng seed cố định để dữ liệu có thể tái lập.
- Giao dịch phòng và dịch vụ là các dòng tổng hợp mô phỏng theo ngày, loại thuê, kênh bán và loại phòng; không chứa thông tin khách hàng hoặc dữ liệu đặt phòng.
- Tổng doanh thu = doanh thu phòng + doanh thu dịch vụ. Tất cả trang, biểu đồ và file xuất lấy từ cùng nguồn.
- Công suất = tổng đêm phòng đã bán / tổng đêm phòng khả dụng. ADR = doanh thu phòng / đêm phòng đã bán. RevPAR = doanh thu phòng / đêm phòng khả dụng.
- Số lượt thuê và số đêm phòng được mô phỏng riêng, không suy diễn thành giao dịch nhận/trả phòng.
- So sánh kỳ chưa kết thúc mặc định dùng cùng số ngày đã qua. Có thể đối chiếu cùng kỳ năm trước hoặc hai khoảng ngày độc lập. Chuỗi thời gian căn theo vị trí ngày trong kỳ; ngày thiếu ở kỳ trước trả `null`.
- Kế hoạch lưu riêng theo ngày, bao gồm các ngày còn lại của năm hiện tại. Mục tiêu tháng chia đều theo ngày; mục tiêu quý/năm chia đều cho các tháng rồi phân bổ theo ngày. Kỳ báo cáo mặc định thể hiện kế hoạch đã phân bổ đến ngày hiện tại; nút trọn kỳ thể hiện toàn bộ mục tiêu.
- Dự kiến doanh thu dùng tốc độ bình quân của số ngày đã qua, không phải dự báo từ mô hình thống kê.
- Thiếu dữ liệu/mẫu số hoặc mục tiêu bằng 0: chỉ số không xác định trả `null`, giao diện và Excel hiển thị `N/A`.
- Sơ đồ phòng là ảnh chụp trạng thái tại ngày sinh dữ liệu, độc lập với bộ lọc thời gian báo cáo. Khách ra ngoài vẫn tính là đang có khách; phòng trống bao gồm cả phòng chưa sẵn sàng.
- Thêm/sửa cơ sở và mục tiêu lưu trong RAM, mất khi khởi động lại. Cơ sở thêm mới chưa có lịch sử/sơ đồ phòng. Số phòng của cơ sở có lịch sử được giữ nguyên để bảo toàn tính nhất quán.
- Tùy chọn hiển thị và tần suất đồng bộ giả lập lưu trong localStorage. Tần suất chỉ là cấu hình giao diện, không chạy bộ lập lịch.

## Kiểm tra trình duyệt

Các script hỗ trợ `PLAYWRIGHT_PACKAGE`, `CHROME_PATH` và `REVENUE_URL`. Trên workspace hiện tại, mặc định tái sử dụng Playwright đã có trong `NhatTanHRM/artifacts/tools` để kiểm tra; đây không phải phụ thuộc chạy ứng dụng.

```powershell
node tools/browser-acceptance.cjs
# Khởi động lại ứng dụng để khôi phục đúng 9 khách sạn và mục tiêu ban đầu trước khi chụp ảnh:
node tools/capture-screenshots.cjs
```

Nếu máy chưa có Node trên PATH, dùng đường dẫn tới `node.exe`. Nếu chạy ngoài workspace hiện tại, đặt `PLAYWRIGHT_PACKAGE` trỏ đến gói Playwright đã cài và `CHROME_PATH` trỏ đến Chrome/Chromium.

Xem [báo cáo nghiệm thu](docs/ACCEPTANCE.md), [kiến trúc và tích hợp API](docs/ARCHITECTURE.md), hoặc mở `artifacts/screenshots/index.html` để duyệt bộ ảnh.
