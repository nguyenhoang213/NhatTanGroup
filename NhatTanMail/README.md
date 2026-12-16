# Nhật Tân Mail

Webmail nội bộ Nhật Tân Group, dùng ASP.NET Core MVC .NET 10. Production sử dụng Mailcow qua IMAP, SMTP và API quản trị. SQL Server `NhatTanMail_DB` lưu Identity, cấu hình và hàng đợi. Demo dùng dữ liệu trong bộ nhớ và chỉ chuyển thư giữa các tài khoản mô phỏng.

## Chạy Demo

```powershell
dotnet restore NhatTanMail.slnx
dotnet run --project src/NhatTanMail.Web --launch-profile http
```

Mở URL hiện trong terminal. Mật khẩu dùng thử là `DemoMail!2026`.

| Tài khoản | Quyền |
| --- | --- |
| `minh@nhattangroup.vn` | Nhân viên có dữ liệu mẫu |
| `linh@nhattangroup.vn` | Nhân viên để kiểm tra luồng gửi và nhận nội bộ |
| `admin@nhattangroup.vn` | Quản trị tại `/Admin` |

Dữ liệu Demo được đặt lại khi khởi động lại ứng dụng. Giữ Demo trên máy phát triển vì dùng thông tin đăng nhập công khai.

## Chạy thử với SQL Server cục bộ trên Windows

Sau khi tạo `NhatTanMail_DB` trên SQL Server `localhost` và áp dụng migration, chạy các lệnh sau từ thư mục dự án.

```powershell
dotnet build NhatTanMail.slnx -c Release
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/run-local-sql.ps1
```

Mở [https://localhost:5243/Account/Login](https://localhost:5243/Account/Login). Script tạo tài khoản quản trị thử `admin-local@nhattanmail.test` ở lần chạy đầu. Xem mật khẩu ban đầu trong PowerShell trên chính máy đã tạo tài khoản.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/run-local-sql.ps1 -ShowLocalLogin
```

Mật khẩu ban đầu và key ring của bản chạy thử được Windows bảo vệ theo tài khoản người dùng, trong `%LOCALAPPDATA%\NhatTanMail\LocalSql`. Nếu đã đổi mật khẩu trong ứng dụng, dùng mật khẩu mới. Cấu hình này kết nối SQL cục bộ và để trống SMTP, IMAP và Mailcow API.

## Cấu trúc

```text
NhatTanMail/
├── src/NhatTanMail.Web/
├── tests/
├── docs/
├── tools/
├── scripts/
├── deployment/
├── artifacts/
├── logs/
├── .gitignore
├── .gitattributes
├── AGENTS.md
├── README.md
└── NhatTanMail.slnx
```

- [Kiểm thử và nghiệm thu](docs/NGHIEM-THU.md)
- [Hướng dẫn triển khai Mailcow và webmail](docs/TRIEN-KHAI.md)
- [Ảnh giao diện Desktop và Mobile](artifacts/screenshots)

