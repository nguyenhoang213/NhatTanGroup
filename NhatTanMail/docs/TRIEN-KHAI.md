# Triển khai Nhật Tân Mail

Ví dụ dùng `mail.nhattangroup.vn` cho webmail và `mx.nhattangroup.vn` cho Mailcow, với địa chỉ người dùng dưới `nhattangroup.vn`. Ưu tiên hai máy hoặc IP độc lập để quản lý cổng TLS và dịch vụ thư. Nếu dùng chung VPS, đặt Mailcow HTTP/HTTPS sau reverse proxy và giữ cổng SMTP/IMAP trực tiếp đến Mailcow. [Hướng dẫn reverse proxy Mailcow](https://docs.mailcow.email/post_installation/reverse-proxy/r_p/)

## VPS Ubuntu và Mailcow

1. Chọn Ubuntu LTS được Mailcow hỗ trợ trên VPS có IP tĩnh, quyền đặt PTR và cổng TCP 25 đi/đến. Đối chiếu dung lượng, RAM, phiên bản Docker Engine và Compose plugin theo tài liệu chính thức. [Yêu cầu hệ thống](https://docs.mailcow.email/getstarted/prerequisite-system/)
2. Sau khi cài Docker từ nguồn chính thức, tạo cấu hình Mailcow và khởi động stack.

   ```bash
   cd /opt
   sudo git clone https://github.com/mailcow/mailcow-dockerized
   cd /opt/mailcow-dockerized
   sudo ./generate_config.sh
   sudo docker compose pull
   sudo docker compose up -d
   sudo docker compose ps
   ```

   Nhập `mx.nhattangroup.vn` khi được hỏi hostname. Hoàn tất cấu hình quản trị, đổi thông tin xác thực ban đầu, bật MFA và thêm tên miền `nhattangroup.vn` trong Mailcow. [Cài đặt Mailcow](https://docs.mailcow.email/getstarted/install/)

3. Trên firewall của nhà cung cấp hoặc chuỗi lọc Docker phù hợp, cho phép TCP 25 cho SMTP liên máy chủ, 587 cho submission STARTTLS, 993 cho IMAPS và 80/443 cho web/ACME theo phương án chứng chỉ. Chỉ mở 465, 110/995, 143 hoặc 4190 nếu có dịch vụ sử dụng. Giới hạn SSH theo IP quản trị và SQL Server theo mạng riêng. Kiểm tra quy tắc thực tế từ máy ngoài VPS vì cổng Docker publish có thể đi qua các chuỗi riêng. [Cổng và firewall Mailcow](https://docs.mailcow.email/getstarted/prerequisite-system/)

## Cloudflare DNS

| Bản ghi | Tên | Giá trị mẫu |
| --- | --- | --- |
| A | `mx` | IPv4 tĩnh Mailcow, DNS only |
| AAAA | `mx` | IPv6 Mailcow khi có đủ định tuyến, firewall và PTR |
| A hoặc AAAA | `mail` | Máy chủ ứng dụng webmail |
| MX | `@` | `10 mx.nhattangroup.vn` |
| TXT | `@` | `v=spf1 mx -all` nếu Mailcow là nguồn gửi duy nhất |
| TXT | `<selector>._domainkey` | Bản ghi DKIM chính xác do Mailcow tạo |
| TXT | `_dmarc` | `v=DMARC1; p=none; rua=mailto:dmarc@nhattangroup.vn` |
| PTR | IP SMTP | `mx.nhattangroup.vn`, đặt trên trang nhà cung cấp VPS |

Cấu hình `mx` ở chế độ DNS only. Tạo hộp thư nhận báo cáo DMARC trước khi thêm `rua`. Đối chiếu tất cả nguồn gửi hợp lệ trước khi chuyển DMARC sang `quarantine` hoặc `reject`. Kiểm tra danh sách nguồn gửi trước khi thay bản ghi SPF hiện tại. [DNS Mailcow](https://docs.mailcow.email/getstarted/prerequisite-dns/) · [Giới hạn proxy Cloudflare](https://developers.cloudflare.com/dns/proxy-status/limitations/)

```bash
dig +short MX nhattangroup.vn
dig +short TXT nhattangroup.vn
dig +short TXT dkim._domainkey.nhattangroup.vn
dig +short TXT _dmarc.nhattangroup.vn
dig -x <PUBLIC_IP> +short
openssl s_client -connect mx.nhattangroup.vn:993 -servername mx.nhattangroup.vn -verify_hostname mx.nhattangroup.vn -verify_return_error </dev/null
openssl s_client -starttls smtp -connect mx.nhattangroup.vn:587 -servername mx.nhattangroup.vn -verify_hostname mx.nhattangroup.vn -verify_return_error </dev/null
```

Sử dụng tên miền thực tế và selector đã cấu hình. Xác nhận PTR phân giải xuôi về IP gửi thư, chứng chỉ bao phủ hostname và chưa hết hạn.

## SQL Server, khóa và tài khoản

- Tạo database `NhatTanMail_DB` và tài khoản SQL ứng dụng riêng. Dùng SQL Server trong mạng riêng, kết nối TLS và trust store phù hợp. Sao lưu trước khi cập nhật schema.
- Áp dụng migration bằng tài khoản có quyền DDL trong phiên bảo trì. Ví dụ xuất script SQL idempotent bằng công cụ `dotnet-ef` 10.0.16. Đặt các biến môi trường trong phiên chạy từ nguồn bí mật.

  ```bash
  dotnet tool install --global dotnet-ef --version 10.0.16
  dotnet ef migrations script --idempotent --project src/NhatTanMail.Web -o artifacts/NhatTanMail_DB.sql
  ```

  Đọc và áp dụng script lên đúng database. Khi chạy bằng `sqlcmd`, bật `QUOTED_IDENTIFIER` bằng tùy chọn `-I` để tạo các chỉ mục lọc của Identity. Có thể dùng `Database__ApplyMigrations=true` cho lần khởi tạo được kiểm soát với quyền DDL, sau đó chuyển lại `false` và dùng tài khoản vận hành có quyền tối thiểu.

- Từ Mailcow, cấp khóa API theo quyền cần dùng và giới hạn IP nguồn nếu phiên bản hỗ trợ. Có thể đăng ký domain đã tạo trên Mailcow hoặc dùng tùy chọn tạo domain khi nhập cấu hình trong Admin. Đối chiếu API mailbox groups, IMAP grants và Sieve trên bản Mailcow được chọn. [Tài liệu API Mailcow](https://docs.mailcow.email/manual-guides/mailcow-UI/u_e-mailcow_ui-api/) · [OpenAPI Mailcow](https://github.com/mailcow/mailcow-dockerized/blob/master/data/web/api/openapi.yaml)
- Dùng cấu hình mẫu trong `deployment/environment.example`. Ví dụ chuỗi SQL gồm `Server=sql.internal;Database=NhatTanMail_DB;User ID=...;Password=...;Encrypt=True;TrustServerCertificate=False`.
- Tạo thư mục key ring `/var/lib/nhattanmail/keys` chỉ cho service account đọc và ghi. Thông tin xác thực Mailcow dùng ASP.NET Core Data Protection. Bảo vệ key ring bằng quyền filesystem và mã hóa volume hoặc cơ chế quản lý khóa hạ tầng. Giữ key ring đồng bộ giữa các instance của cùng môi trường và sao lưu cùng dữ liệu SQL.
- Đặt `Bootstrap__Email` và `Bootstrap__Password` qua tệp môi trường quyền đọc hạn chế để tạo SuperAdmin ban đầu. Gỡ các biến bootstrap sau khi đăng nhập xác nhận. SuperAdmin bootstrap có thể quản trị mà không cần hộp thư Mailcow.

## Publish lên Linux

1. Cài ASP.NET Core Runtime 10 trên máy ứng dụng. Publish trên máy build.

   ```bash
   bash scripts/publish-linux.sh
   ```

2. Chuyển output đến `/opt/nhattanmail/releases/<version>` và trỏ `current` đến bản được duyệt. Tạo user `nhattanmail`, thư mục key ring và tệp `/etc/nhattanmail/environment` theo mẫu. Đặt quyền tệp môi trường ở mức `0600`. Kiểm tra rằng tệp hệ thống tìm đúng đường dẫn `dotnet`.
3. Điều chỉnh mẫu systemd và Nginx trong `deployment/`. Cài chứng chỉ HTTPS cho hostname webmail. Chạy `nginx -t`, tải lại Nginx và bật service.

   ```bash
   sudo systemctl daemon-reload
   sudo systemctl enable --now nhattanmail
   sudo systemctl status nhattanmail
   sudo journalctl -u nhattanmail -n 100
   ```

4. Kiểm tra `/Account/Login`, đăng nhập một tài khoản thử riêng, mở `/Admin`, xác thực khóa API, đọc IMAP và kiểm tra gửi/nhận đã được duyệt. Giữ ứng dụng phía sau reverse proxy loopback như mẫu. Tài liệu Microsoft giải thích cấu hình systemd, Nginx và forwarded headers. [ASP.NET Core trên Linux với Nginx](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/linux-nginx?view=aspnetcore-10.0)

Khi cập nhật, sao lưu, chuẩn bị artifact và migration trước khi đổi symlink. Dừng service trong cửa sổ bảo trì nếu migration yêu cầu, đổi symlink và khởi động lại. Khi cần quay về bản trước, đối chiếu khả năng tương thích schema trước khi đổi symlink.

## Sao lưu và khôi phục

- Dùng helper `backup_and_restore.sh` của Mailcow để sao lưu volumes và cấu hình theo lịch. Kiểm tra quyền thư mục, mã hóa bản sao và thử restore trên hạ tầng riêng. [Sao lưu Mailcow](https://docs.mailcow.email/backup_restore/b_n_r-backup/) · [Khôi phục Mailcow](https://docs.mailcow.email/backup_restore/b_n_r-restore/)
- Sao lưu đầy đủ SQL Server và key ring trong cùng kế hoạch phục hồi. Cất bản sao tách khỏi máy ứng dụng cùng cấu hình môi trường đã mã hóa.
- Trước khi mở lại gửi thư sau sự cố, giữ các tác vụ `Unknown` hoặc `Sending` quá hạn để đối soát. Tìm `Message-ID` hoặc mã tác vụ trong log SMTP và bản sao Sent. Thư `Sent` với cảnh báo thiếu bản sao IMAP đã được SMTP chấp nhận.
- Worker chuyển các tác vụ `Sending` chưa cập nhật trong 15 phút sang `Unknown` để người vận hành đối soát. Hàng đợi chỉ lấy tác vụ `Queued`.

## Chẩn đoán gửi và nhận

| Hiện tượng | Kiểm tra |
| --- | --- |
| Không nhận thư | MX, A/AAAA, TCP 25 đến, `docker compose ps`, quota và log `postfix-mailcow` |
| Không gửi được | TCP 587, STARTTLS, chứng chỉ, tài khoản Mailcow, hạn mức, log SMTP và hàng đợi ứng dụng |
| Thư vào spam | SPF, DKIM, DMARC, PTR, IP reputation và xác nhận alignment trong header nhận |
| Đăng nhập ứng dụng được nhưng không mở được thư | Chứng chỉ IMAP, cổng 993, trạng thái provision, thông tin xác thực Mailcow và key ring |
| Lỗi API | URL HTTPS, khóa API, IP nguồn được phép, phản hồi Mailcow và log ứng dụng |
| Thư đã gửi thiếu bản sao Sent | Đối chiếu log SMTP, Special-Use Sent và thao tác APPEND qua IMAP |
| Bị gián đoạn sau cập nhật | Kiểm tra `journalctl -u nhattanmail`, schema/migrations, systemd và log Nginx |

Thao tác ví dụ trong tài liệu cần được người vận hành phê duyệt trước khi áp dụng vào hệ thống thật. [Nhật ký Mailcow](https://docs.mailcow.email/post_installation/firststeps-logging/)

## Nghiệm thu trên môi trường thử Mailcow

1. Kiểm tra ba trạng thái trên dashboard với cấu hình thử. Mailcow API dùng HTTPS. IMAP kiểm tra TLS trực tiếp. SMTP kiểm tra TLS trực tiếp trên cổng 465 hoặc STARTTLS trên cổng submission khác. Các phép kiểm tra giao thức chỉ bắt tay kết nối. [Chế độ TLS của MailKit](https://mimekit.net/docs/html/T_MailKit_Security_SecureSocketOptions.htm)
2. Tạo hai tài khoản thử. Xác minh quyền từng người, báo thư mới qua IDLE, thao tác đọc/xóa/di chuyển và tệp đính kèm. Đối chiếu UID, UIDVALIDITY và bản sao Sent trực tiếp trong Mailcow.
3. Dùng hai tài khoản thử kiểm tra gửi, nhận, nhóm phân phối và hộp thư dùng chung. Xác nhận việc thu hồi thành viên cũng thu hồi quyền đọc qua IMAP. Kiểm tra Sieve theo thứ tự thực thi của phiên bản Mailcow sẽ vận hành.
4. Mô phỏng mất kết nối sau khi bắt đầu nộp thư trên môi trường thử. Xác nhận tác vụ vào `Unknown`, giữ bản nháp để đối soát và không xuất hiện lần gửi thứ hai. Đối chiếu bằng `Message-ID`.
5. Kiểm tra quét tệp, số liệu Rspamd/Postfix, DNS công khai, chứng chỉ và hành vi PWA trên thiết bị vật lý. Ghi lại kết quả cùng phiên bản Mailcow và thời điểm thử.
