# Chạy NhatTanCard cục bộ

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

Để xem giao diện bằng dữ liệu mẫu mà không cần SQL Server, dùng chế độ `--browser` theo tài liệu [kiểm thử](KIEM_THU.md). Mọi thay đổi trong phiên mẫu nằm trong bộ nhớ.

