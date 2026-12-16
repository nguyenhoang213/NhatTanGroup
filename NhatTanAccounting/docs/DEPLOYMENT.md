# Triển khai Ubuntu

Tài liệu chuẩn bị triển khai; trong phiên xây dựng này chưa publish, copy lên VPS, tạo service hoặc thay đổi ứng dụng khác.

## Chuẩn bị

Cài ASP.NET Core Runtime 10 và SQL Server tương thích trên máy chủ phù hợp hoặc SQL Server ở máy riêng. Làm theo [hướng dẫn .NET trên Ubuntu của Microsoft](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu). Máy build có SDK hỗ trợ net10.0. Mã hiện dùng EF Core / Identity 10.0.16; restore theo csproj, không lấy phiên bản mới nhất tự động.

Tạo tài khoản hệ điều hành riêng `nhattan-accounting`, thư mục ứng dụng `/opt/nhattan-accounting/current`, dữ liệu riêng `/var/lib/nhattan-accounting/keys`, cấu hình `/etc/nhattan-accounting/accounting.env`. Chỉ tài khoản service / quản trị được đọc key ring và environment; chmod thư mục dữ liệu 700, environment 600. Key ring hiện dùng quyền filesystem, chưa có cơ chế mã hóa key tại rest bằng KMS. Giữ key ring qua mỗi lần cập nhật để cookie còn giải mã được.

SQL Server dùng database **Accounting_DB**. Tài khoản migrate có quyền tạo / cập nhật database này. Tài khoản web chỉ có quyền đọc / ghi các bảng nghiệp vụ cần thiết; không cấp quyền trên HRM_DB hoặc database của ứng dụng khác. Dùng certificate SQL hợp lệ và `Encrypt=True;TrustServerCertificate=False` trong Production. Không dùng Integrated Security của Windows trên Linux; cấu hình SQL Authentication hoặc cơ chế đã được quản trị xác nhận.

## Build, migration, bootstrap

Các lệnh dưới đây do người triển khai thực hiện khi đã được cho phép:

```bash
dotnet restore
dotnet build -c Debug --no-restore
dotnet build -c Release --no-restore
dotnet ef migrations has-pending-model-changes
dotnet ef migrations script --idempotent -o artifacts/Accounting_DB.sql
dotnet publish -c Release -o artifacts/publish
```

Xem xét SQL trước khi áp dụng vào **Accounting_DB**. Có thể áp dụng bằng tài khoản migration qua `dotnet NhatTanAccounting.dll --initialize` với đúng biến `ConnectionStrings__Accounting`, hoặc chạy SQL idempotent đã kiểm tra bằng công cụ quản trị. Web không migrate khi startup. Không dùng tài khoản runtime có quyền migrate cho vận hành lâu dài. Các migration có đầy đủ Identity, nghiệp vụ, FK, chỉ mục, check constraint và snapshot; IsDebit có sẵn trong schema khởi tạo.

Đặt `ACCOUNTING_ADMIN_PASSWORD` qua secret an toàn rồi chạy `dotnet NhatTanAccounting.dll --seed` một lần. Trong Production phải cung cấp connection bằng environment (user-secrets chỉ dành Development). Xóa biến bootstrap khỏi môi trường sau khi dùng. Không có tài khoản / mật khẩu được seed tự động vào runtime web. Seed lại không đặt lại mật khẩu admin đã tồn tại.

Sau khi database sẵn sàng, chạy `dotnet NhatTanAccounting.dll --self-test` bằng tài khoản dành kiểm thử trên Accounting_DB trước khi cho người dùng truy cập; fixture rollback trong transaction, không phải phép đo tải và không kiểm thử hai connection đồng thời. Chỉ chạy ở cửa sổ bảo trì đã thống nhất vì transaction Serializable có thể chặn thao tác khác. Không chạy InMemory demo làm production.

## Cấu hình runtime

Tạo file environment từ [mẫu](deployment/accounting.env.example); thay domain, SQL server, login, password và chứng thư theo thực tế. Mẫu service tại [nhattan-accounting.service](deployment/nhattan-accounting.service), reverse proxy tại [nginx.conf](deployment/nginx.conf). App chỉ lắng nghe loopback; nginx kết thúc TLS và ghi đè forwarded headers. ASP.NET chỉ tin các proxy loopback theo mặc định. Nếu chuyển proxy sang IP riêng, cấu hình KnownProxies cụ thể trong mã / cấu hình trước khi triển khai; không mở tin tất cả nguồn.

Health readiness: `GET /health/ready` trả 200 khi kết nối được và không còn pending migrations; trả 503 khi chưa sẵn sàng. Không đưa thông tin credential / database chi tiết ra response. Kiểm tra đăng nhập, pháp nhân, quyền scoped, một chứng từ nháp, ghi sổ / bỏ ghi sổ trong kỳ mở và số liệu báo cáo sau triển khai theo quy trình nghiệm thu riêng.

Ghi log qua journalctl của service. Thực hiện sao lưu Accounting_DB và key ring theo chính sách của quản trị; không có job backup hoặc quyền tự chỉnh cấu hình các ứng dụng khác trong mã này. Khi đổi cấu hình / phiên bản, giữ dữ liệu và key ring, kiểm tra migration trước, không tự hạ migration có dữ liệu chuyển quỹ cùng tài khoản. Chưa triển khai hay diễn tập phục hồi VPS trong phiên này.
