# Hướng dẫn VPS Ubuntu / Nginx

Chưa triển khai lên VPS. Các tệp trong deployment là mẫu để quản trị viên chuẩn bị, không chứa domain hay secret thật. Website chạy độc lập với HRM và ISUP Worker, dùng tài khoản hệ điều hành, port, DataRoot, Identity cookie và WEBSITE_DB riêng.

## Điều kiện

Ubuntu được .NET 10 hỗ trợ (ví dụ 24.04), ASP.NET Core runtime 10, Nginx, chứng chỉ TLS và SQL Server truy cập được. Máy build cần SDK hỗ trợ net10.0 và EF CLI 10. SQL Server có thể ở máy riêng; chỉ mở quyền mạng cần thiết giữa VPS và SQL. Không dùng Windows Integrated Security từ Ubuntu nếu chưa có cấu hình Kerberos riêng; dùng SQL login dành riêng WEBSITE_DB với secret lưu ngoài mã nguồn.

Hướng dẫn chính thức: [cài .NET trên Ubuntu](https://learn.microsoft.com/dotnet/core/install/linux-ubuntu), [ASP.NET Core với Nginx](https://learn.microsoft.com/aspnet/core/host-and-deploy/linux-nginx), [EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying).

## Build và migration

```bash
dotnet restore src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj
dotnet build NhatTanWebsite.slnx -c Debug
dotnet build NhatTanWebsite.slnx -c Release
dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release
dotnet publish src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj -c Release -r linux-x64 --self-contained false -o artifacts/publish-linux
```

Đầu ra framework-dependent cần ASP.NET Core runtime 10 trên VPS. Thư viện ảnh SkiaSharp có native assets Linux. Không dùng System.Drawing hoặc Windows-only API để xử lý ảnh. Cần kiểm tra runtime và xử lý ảnh trực tiếp trên Ubuntu trước khi nghiệm thu production; cross-publish thành công chưa thay thế bài kiểm này.

Quản trị viên SQL chuẩn bị WEBSITE_DB và tài khoản riêng. Áp migration bằng tài khoản triển khai có DDL, sau đó dùng runtime login có quyền ứng dụng trên WEBSITE_DB. Không grant quyền hoặc seed ở startup. Không tự sửa migration đã áp. Có thể tạo script để DBA duyệt:

```bash
dotnet ef migrations script --idempotent --project src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj --context WebsiteDbContext -o artifacts/website-migrations.sql
```

Design factory dùng DSN mẫu WEBSITE_DB để tạo SQL, không kết nối database. Khi chạy EF database update, cấu hình biến `ConnectionStrings__Website` từ nguồn secret của máy triển khai; ứng dụng chỉ chấp nhận tên WEBSITE_DB. Không lấy tài khoản/connection string HRM. Không tự sao lưu, phục hồi hoặc thao tác database HRM.

## Thư mục và cấu hình

Tạo service user `nhattanwebsite` không đăng nhập shell. Đặt output publish ở `/srv/nhattanwebsite/current`. Mã ứng dụng do người triển khai sở hữu, service chỉ đọc. DataRoot `/var/lib/nhattanwebsite` do service sở hữu với quyền 700; chứa `media`, `cv`, `keys`. Chỉ thư mục này cần quyền ghi. Không đặt DataRoot trong thư mục publish hoặc wwwroot. Cập nhật bản publish không xóa/ghi đè DataRoot.

Lưu các biến từ `deployment/website.env.example` vào `/etc/nhattanwebsite.env`, file thuộc root, chmod 600. Thay domain, SQL_HOST, login, mật khẩu và certificate trust thật ngoài Git. `AllowedHosts` và `Website__Origin` cần khớp domain HTTPS để canonical/sitemap đúng. Website__DataRoot và ASPNETCORE_URLS đã có trong systemd mẫu.

Data Protection keys được lưu tại DataRoot/keys, giữ cookie qua lần khởi động lại. Bảo vệ quyền đọc thư mục; hệ thống chưa cấu hình HSM hay mã hóa khóa bằng certificate của tổ chức. Không đưa khóa, CV hoặc ảnh gốc vào thư mục static của Nginx.

## Khởi tạo chủ động

Sau khi migration đầy đủ, chạy application CLI `--initialize` bằng service user với các biến cấu hình được cấp từ secret manager hoặc terminal quản trị an toàn. Cần thêm tạm Bootstrap__Email và Bootstrap__Password. CLI không tự migrate; dừng nếu còn pending. Xóa Bootstrap__Password khỏi cấu hình sau khi đã có SuperAdmin. Không để ASPNETCORE_ENVIRONMENT=Testing trên VPS.

`--database-status` là lệnh chỉ đọc để kiểm tra WEBSITE_DB và pending migrations, không khởi động web. Không in connection string vào log.

## systemd và Nginx

Sao chép mẫu service vào `/etc/systemd/system/nhattanwebsite.service`, mẫu Nginx vào site riêng. Thay domain/certificate path, kiểm `nginx -t` trước khi reload. Chỉ enable/start service sau khi được chủ hệ thống cho phép triển khai. Không sửa unit của HRM hay ISUP Worker.

App chỉ nghe `127.0.0.1:5088`; Nginx kết thúc TLS và gửi Host/X-Forwarded-Proto/X-Forwarded-For. Ứng dụng chỉ tin reverse proxy loopback mặc định; không bật tin cậy mọi proxy. Chỉ thay KnownProxies khi kiến trúc thực tế có proxy ở máy khác và đã xác nhận địa chỉ tin cậy.

Mẫu giới hạn request 55MB, phù hợp batch tối đa 10 ảnh (body controller 52MB). Một ảnh tối đa 10MB; CV tối đa 5MB. Rate limit mặc định theo IP: 10 lần đăng nhập và 5 lần liên hệ/ứng tuyển trong 5 phút, không xếp hàng. Nếu chạy nhiều instance, giới hạn và cache cần được điều phối tại reverse proxy hoặc shared service.

## Kiểm sau triển khai thử

Kiểm `/vi`, `/en`, `/admin`, HTTPS redirect, cookie Secure, header CSP, sitemap, robots, canonical/hreflang; đăng nhập, phân quyền Editor; tạo/sửa/xuất bản/hẹn giờ/khôi phục; upload/thumbnail/cắt ảnh; gửi liên hệ, ứng tuyển, tải CV có quyền; restart service kiểm DataRoot/keys và tệp vẫn còn; chạy Playwright ở ba kích thước. Rà log bằng `journalctl -u nhattanwebsite`. Không nghiệm thu chỉ từ trạng thái service Running.
