# Kiểm thử NhatTanCard

Chạy từ thư mục gốc NhatTanCard.

```powershell
dotnet restore
dotnet build
dotnet run --project tests/NhatTanCard.Tests.csproj
dotnet ef migrations has-pending-model-changes
```

Bộ kiểm thử ngoại tuyến sử dụng EF Core InMemory để kiểm tra nhập nhiều dải, trùng dải, xuất một phần và xuyên lô, chiết khấu, chuyển kho, trả hàng, đảo giao dịch, giá vốn hợp nhất, quyền công ty và xuất Excel/PDF. Đây là dữ liệu mẫu trong bộ nhớ của tiến trình kiểm thử.

## SQL Server

Đặt `NHATTANCARD_TEST_SQL` trỏ tới SQL Server và database thử nghiệm trống, có tên bắt đầu bằng `NhatTanCard_Test_`. Chạy lại bộ kiểm thử để áp dụng migration, gửi hai giao dịch xác nhận xuất cùng dải và thực thi các nhóm báo cáo trên SQL Server. Mỗi lần chạy cần database thử nghiệm sạch. Bộ kiểm thử không xóa database sau khi chạy.

## Trình duyệt

1. Chạy `dotnet run --project tests/NhatTanCard.Tests.csproj -- --browser` khi biến SQL thử nghiệm chưa được đặt. Máy chủ mẫu dùng `127.0.0.1:5230`.
2. Mở Edge/Chromium với một thư mục hồ sơ kiểm thử và `--remote-debugging-port=9228`.
3. Chạy `.\tests\browser.ps1` từ thư mục dự án bằng phiên PowerShell cho phép chạy script workspace. Script kiểm tra dashboard, tạo phiếu nháp, chiết khấu, tra cứu, tải chứng từ, quyền công ty và chế độ mobile. Ảnh chụp nằm trong `artifacts/`.

