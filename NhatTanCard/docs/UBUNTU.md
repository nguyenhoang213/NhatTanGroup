# Triển khai NhatTanCard trên Ubuntu VPS

Hướng dẫn dùng Ubuntu 24.04, Nginx, systemd và SQL Server truy cập qua mạng riêng. Cần tên miền, chứng chỉ TLS và chứng chỉ máy chủ SQL được VPS tin cậy.

## 1. Đóng gói và chuẩn bị máy chủ

Chạy từ thư mục dự án trên máy có SDK.

```bash
dotnet publish NhatTanCard.csproj -c Release -p:UseAppHost=false -o artifacts/publish
```

Trên VPS, cài runtime và font DejaVu dùng cho PDF tiếng Việt. Tạo tài khoản hệ thống và thư mục riêng cho khóa Data Protection.

```bash
sudo apt update
sudo apt install aspnetcore-runtime-10.0 nginx fonts-dejavu-core
sudo useradd --system --no-create-home --shell /usr/sbin/nologin nhattancard
sudo install -d -m 0755 /opt/nhattancard
sudo install -d -o nhattancard -g nhattancard -m 0700 /var/lib/nhattancard/keys
```

Chép nội dung `artifacts/publish` vào `/opt/nhattancard`. Tạo `NhatTanCard_DB` trên SQL Server và cấu hình login cho ứng dụng có quyền đọc, ghi trên database. Dùng tài khoản có quyền thay đổi lược đồ cho bước migration.

## 2. Áp dụng migration và tạo tài khoản quản trị

Chạy lệnh sau từ thư mục ứng dụng với biến `ConnectionStrings__NhatTanCard` của tài khoản migration và hai biến `Bootstrap__Username`, `Bootstrap__Password` đã được cấp vào môi trường của tiến trình từ kho bí mật. Mật khẩu tối thiểu 12 ký tự và thỏa quy tắc Identity.

```bash
cd /opt/nhattancard
dotnet NhatTanCard.dll --initialize
```

Tham số `--initialize` áp dụng migration đang chờ. Nếu đã có quản trị viên, lệnh giữ tài khoản đó. Bỏ các biến bootstrap khỏi môi trường sau khi dùng. Có thể kiểm tra trước kịch bản SQL bằng `dotnet ef migrations script --idempotent` trên máy phát triển.

## 3. Cấu hình systemd

Tạo `/etc/nhattancard.env` với quyền `0600`. Thay các giá trị mẫu trong tệp trên VPS.

```ini
ConnectionStrings__NhatTanCard="Server=sql.example.internal;Database=NhatTanCard_DB;User ID=nhattancard_app;Password=REPLACE;Encrypt=True;TrustServerCertificate=False"
Security__KeyDirectory=/var/lib/nhattancard/keys
AllowedHosts=card.example.vn
```

Tạo `/etc/systemd/system/nhattancard.service`.

```ini
[Unit]
Description=NhatTanCard
After=network-online.target
Wants=network-online.target

[Service]
User=nhattancard
WorkingDirectory=/opt/nhattancard
ExecStart=/usr/bin/dotnet /opt/nhattancard/NhatTanCard.dll --urls http://127.0.0.1:5080
Environment=ASPNETCORE_ENVIRONMENT=Production
EnvironmentFile=/etc/nhattancard.env
Restart=on-failure

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now nhattancard
sudo journalctl -u nhattancard -n 50
```

## 4. Cấu hình HTTPS

Thêm cấu hình Nginx cho tên miền thật và thay đường dẫn chứng chỉ. Giữ Kestrel lắng nghe loopback.

```nginx
server {
    listen 80;
    server_name card.example.vn;
    return 301 https://$host$request_uri;
}
server {
    listen 443 ssl;
    server_name card.example.vn;
    ssl_certificate /path/to/fullchain.pem;
    ssl_certificate_key /path/to/privkey.pem;
    client_max_body_size 13m;
    location / {
        proxy_pass http://127.0.0.1:5080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
```

Chạy `sudo nginx -t` và `sudo systemctl reload nginx`. Mở tên miền HTTPS, đăng nhập và thử tạo một phiếu nháp. Sao lưu database cùng khóa Data Protection theo quy trình vận hành của máy chủ.

Tham khảo chính thức.

- [Cài .NET trên Ubuntu](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu-install)
- [Triển khai ASP.NET Core với Nginx trên Linux](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/linux-nginx?view=aspnetcore-10.0)


