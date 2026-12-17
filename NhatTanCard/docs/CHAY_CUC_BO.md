# Chạy NhatTanCard cục bộ

## Bản điện tử đã nâng cấp trên máy hiện tại (16/12/2026)

Địa chỉ bản mới: `http://127.0.0.1:5081/ElectronicCards`, dùng database hiện có `localhost/NhatTanCard_DB`. Đăng nhập bằng tài khoản ứng dụng đang có. Không tạo database mới, không chạy fixture vào dữ liệu nghiệp vụ, không upload VPS.

Migration `20261216055151_RedesignElectronicDocumentsAndCommissions` đã áp dụng sau khi sao lưu COPY_ONLY/CHECKSUM và xác minh bản sao hợp lệ. Chi tiết: [NGHIEM_THU_DIEN_TU.md](NGHIEM_THU_DIEN_TU.md).

Khởi động lại bản đã build bằng `powershell -ExecutionPolicy Bypass -File artifacts/Start-LocalNhatTanCard.ps1`. Script mặc định dùng DLL trong `bin/CatalogReady`, không build, không migrate; chỉ khởi động nếu cổng 5081 trống và migration đã có. Danh mục thống nhất và tài khoản đối tác theo công ty: [DANH_MUC_THONG_NHAT.md](DANH_MUC_THONG_NHAT.md). Kết quả sidebar và số dư: [SIDEBAR_VA_SO_DU.md](SIDEBAR_VA_SO_DU.md).

Kiểm tra chỉ đọc trên database hiện có, không tạo/chèn/xóa dữ liệu: `dotnet tests/bin/Redesign/net10.0/NhatTanCard.Tests.dll --localhost-check`.

## Thiết lập ban đầu

Cần .NET SDK hỗ trợ dự án net10.0 và SQL Server mà tài khoản phát triển được phép truy cập. Chạy từ thư mục NhatTanCard. Ví dụ sau dùng Windows Authentication với SQL Server cục bộ.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__NhatTanCard = 'Server=localhost;Database=NhatTanCard_DB;Integrated Security=True;TrustServerCertificate=True'
$env:Bootstrap__Username = 'admin'
$env:Bootstrap__Password = Read-Host 'Nhập mật khẩu khởi tạo' -MaskInput
dotnet run --project NhatTanCard.csproj -- --initialize
Remove-Item Env:Bootstrap__Password
Remove-Item Env:Bootstrap__Username
dotnet run --project NhatTanCard.csproj -- --urls http://127.0.0.1:5080
```

`Read-Host -MaskInput` cần PowerShell 7.2 trở lên. Tài khoản khởi tạo yêu cầu mật khẩu tối thiểu 12 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt. Khi quản trị viên đã tồn tại, `--initialize` chỉ áp dụng migration còn chờ. Truy cập `http://127.0.0.1:5080` rồi đăng nhập.

Ứng dụng dùng database SQL Server thật `NhatTanCard_DB`. Không chạy bản web mẫu RAM hoặc chế độ `--browser` để người dùng thao tác. Phân hệ thẻ điện tử truy cập tại `http://127.0.0.1:5080/ElectronicCards`.

