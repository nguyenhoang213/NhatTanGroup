# NhatTanAccounting

Kế toán nội bộ đa công ty / cơ sở của Nhật Tân Group. Một project ASP.NET Core MVC .NET 10, EF Core SQL Server, Identity; database duy nhất `Accounting_DB`. Không tham chiếu project, mã nguồn hoặc database nghiệp vụ của ứng dụng khác.

Đã có backend chứng từ và sổ kép, quy trình duyệt, quyền động, danh mục, kho bình quân liên hoàn, công nợ, ngân sách, hồ sơ tài sản / công cụ, tạo nháp phân bổ, sao kê / đối soát, báo cáo và bộ tiếp nhận dữ liệu tích hợp. Các nghiệp vụ chuyên biệt dùng bảng chứng từ chung; xem phạm vi và giới hạn trong [báo cáo nghiệm thu](docs/ACCEPTANCE.md).

## Chạy với SQL Server

```powershell
dotnet restore
dotnet user-secrets set "ConnectionStrings:Accounting" "Server=YOUR_SERVER;Database=Accounting_DB;User ID=YOUR_LOGIN;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=False"
$env:ASPNETCORE_ENVIRONMENT='Development'
# Đặt ACCOUNTING_ADMIN_PASSWORD bằng cơ chế secret của máy, không đưa vào Git.
dotnet run -- --initialize --seed
dotnet run --urls http://127.0.0.1:5279
```

`--initialize` áp dụng migration, `--seed` khởi tạo quản trị `admin`, vai trò, một công ty, một cơ sở, kỳ của năm hiện tại, tài khoản và danh mục mẫu. Mật khẩu phải có ít nhất 12 ký tự, chữ hoa / thường, số và ký hiệu. Không có mật khẩu mặc định. Seed không tạo chứng từ đã ghi sổ, không chạy tự động khi khởi động bình thường.

Ngày 15/12/2026 đã kết nối SQL Server cục bộ bằng Windows Authentication của tài khoản hoang, tạo Accounting_DB, áp dụng migration và chạy đạt 40 kiểm thử SQL. Lỗi SSPI trước đó thuộc tài khoản sandbox, đã được giải quyết khi phiên thực thi dùng đúng tài khoản Windows.

## Kiểm tra và demo

```powershell
dotnet build -c Debug
dotnet build -c Release
dotnet run -c Release --no-build -- --self-test-memory
# Chỉ chạy khi Accounting_DB đã có migration và có kết nối hợp lệ:
dotnet run -c Release --no-build -- --self-test
```

Demo có backend trong bộ nhớ, tách khỏi database thật; dữ liệu mất khi dừng:

```powershell
$env:ASPNETCORE_ENVIRONMENT='Development'
# ACCOUNTING_ADMIN_PASSWORD phải được đặt trước.
dotnet run -- --demo --urls http://127.0.0.1:5279
```

`--demo` bị từ chối trong Production. Các kiểm tra trong bộ nhớ không chứng minh transaction, chỉ mục, FK hoặc tranh chấp đồng thời của SQL Server.

Tài liệu: [kiến trúc](docs/ARCHITECTURE.md), [sử dụng](docs/USER_GUIDE.md), [triển khai Ubuntu](docs/DEPLOYMENT.md), [tích hợp](docs/INTEGRATIONS.md), [nghiệm thu](docs/ACCEPTANCE.md).
