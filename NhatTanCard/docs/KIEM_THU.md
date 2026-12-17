# Kiểm thử NhatTanCard

Chạy từ thư mục gốc NhatTanCard.

```powershell
dotnet restore
dotnet build tests/NhatTanCard.Tests.csproj -c Redesign -p:UseAppHost=false
dotnet tests/bin/Redesign/net10.0/NhatTanCard.Tests.dll
dotnet ef migrations has-pending-model-changes --configuration Redesign --no-build
```

Bộ kiểm thử ngoại tuyến sử dụng EF Core InMemory để kiểm tra nhập nhiều dải, trùng dải, xuất một phần và xuyên lô, chiết khấu, chuyển kho, trả hàng, đảo giao dịch, giá vốn hợp nhất, quyền công ty và xuất Excel/PDF. Đây là dữ liệu mẫu trong bộ nhớ của tiến trình kiểm thử.

## SQL Server

Theo chỉ dẫn mới trên máy hiện tại, không tạo thêm database và không chạy fixture vào database nghiệp vụ. Dùng `dotnet tests/bin/Redesign/net10.0/NhatTanCard.Tests.dll --localhost-check` để chỉ đọc `localhost/NhatTanCard_DB`, kiểm tra schema và dịch truy vấn SQL mà không khởi động testhost hoặc ghi dữ liệu. Phần hướng dẫn database thử nghiệm bên dưới chỉ áp dụng khi có yêu cầu riêng cho môi trường kiểm thử.

Đặt `NHATTANCARD_TEST_SQL` trỏ tới SQL Server và database thử nghiệm trống, có tên bắt đầu bằng `NhatTanCard_Test_`. Chạy lại bộ kiểm thử để áp dụng migration, gửi hai giao dịch xác nhận xuất cùng dải và thực thi các nhóm báo cáo trên SQL Server. Mỗi lần chạy cần database thử nghiệm sạch. Bộ kiểm thử không xóa database sau khi chạy.

## Thẻ điện tử và hoa hồng

`ElectronicCardChecks` và `ElectronicRedesignChecks` chạy trong cùng project, kiểm tra phiếu nhiều dòng, giá theo ngày, nháp/ghi sổ/hủy, FIFO xuyên lô, trả hàng, tồn theo thời gian, số dư trả trước/công nợ, cách ly công ty, chiết khấu thủ công, hoa hồng cố định/theo mốc/lũy tiến, snapshot, điều chỉnh sau chốt, chi nhiều lần, chống trùng và lợi nhuận không trừ chi trả hai lần. Có HTTP kiểm tra đăng nhập, CSRF, Razor, Excel và quyền xem/sửa/xuất. Testhost chỉ chạy trong thời gian kiểm thử rồi dừng, không phải bản web để người dùng sử dụng.

Kiểm thử InMemory không chứng minh transaction, rowversion hoặc dịch truy vấn SQL. Nhóm SQL vẫn cần chạy trên database `NhatTanCard_Test_*` có quyền đăng nhập phù hợp, kèm kiểm tra migration trên bản sao chứa dữ liệu cũ. Không trỏ biến thử nghiệm vào database nghiệp vụ.

## Đối chiếu giao diện

Không khởi động web demo RAM hoặc dùng `--browser`. Để chụp giao diện từ HTML do MVC/Razor thật sinh ra trong lượt kiểm thử:

```powershell
$env:NHATTANCARD_CAPTURE_UI = '1'
dotnet tests/bin/Redesign/net10.0/NhatTanCard.Tests.dll
Remove-Item Env:NHATTANCARD_CAPTURE_UI
```

Snapshot HTML trong `artifacts/redesign-ui` tự chứa CSS/JS hiện hành và ảnh logo, chặn submit/fetch tới ứng dụng. Đây là ảnh với dữ liệu kiểm thử, không phải xác nhận giao diện Production hoặc kết nối SQL.

Mở Edge headless với hồ sơ kiểm thử riêng và cổng debug riêng, rồi chạy `powershell -ExecutionPolicy Bypass -File tests/redesign-ui.ps1 -DebugEndpoint http://127.0.0.1:9237`. Script đọc snapshot từ file, chụp desktop/mobile, kiểm tra tràn trang và tương tác dòng Pincode/Topup/Enter. Không dùng hồ sơ trình duyệt của người dùng. Kết quả kiểm thử SQL và ảnh trên ứng dụng kết nối SQL cần được bổ sung trước triển khai.

