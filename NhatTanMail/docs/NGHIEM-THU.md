# Nghiệm thu Nhật Tân Mail

Ứng dụng được kiểm thử trong Demo độc lập trên Windows. Desktop dùng Microsoft Edge với viewport 1440 × 960. Mobile dùng WebKit giả lập iPhone 13. Thao tác quản trị, DNS kiểm thử và thư phát sinh trong Demo dùng dữ liệu mô phỏng.

Debug và Release build với 0 lỗi, 0 cảnh báo. Bộ kiểm thử gồm bảy ca .NET chạy mặc định, hai ca SQL Server cục bộ khi bật tùy chọn và ba nhóm kịch bản trình duyệt. Có 18 ảnh nghiệm thu, script migration SQL idempotent và bản publish framework-dependent cho Linux x64.

## Chạy kiểm thử

```powershell
dotnet build NhatTanMail.slnx -c Debug
dotnet build NhatTanMail.slnx -c Release
dotnet test NhatTanMail.slnx -c Debug
python -m pip install -r tests/requirements.txt
python -m playwright install webkit
```

Để chạy thêm hai ca SQL, dùng tài khoản Windows có quyền tạo cơ sở dữ liệu trên SQL Server `localhost` và có SQL Server LocalDB. Ca kiểm thử sinh tên database riêng, chạy migration, xác minh hai worker chỉ gửi mô phỏng một lần khi kết quả SMTP không rõ, rồi kiểm tra khôi phục bản sao lưu có checksum vào database mới. Dữ liệu trong các database và tệp sao lưu kiểm thử là dữ liệu mô phỏng. Bộ kiểm thử tự dọn tài nguyên do nó tạo.

```powershell
$env:NHATTAN_VERIFY_LOCAL_SQL = '1'
dotnet test NhatTanMail.slnx -c Release
```

Để kiểm tra ứng dụng MVC kết nối SQL từ lúc khởi động đến đăng nhập, chạy bài kiểm thử HTTPS bên dưới. Bài kiểm thử cần SQL Server trên `localhost`, `sqlcmd`, Edge và chứng chỉ phát triển ASP.NET Core đã có trên máy. Nó tạo một database riêng, lưu bản nháp, khởi động lại ứng dụng và đọc lại bản nháp qua API. Cấu hình Mailcow được để trống trong tiến trình kiểm thử. Database, key ring và log thử được dọn khi kết thúc.

```powershell
dotnet build NhatTanMail.slnx -c Release
python tests/sql_app_smoke.py
```

Chạy `scripts/verify-demo.ps1` trong môi trường PowerShell cho phép chạy script. Script dựng Debug, khởi động Demo loopback, chạy Edge và WebKit, ghi ảnh và dừng tiến trình do script tạo. Cũng có thể chạy thủ công trong hai terminal.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/NhatTanMail.Web --no-launch-profile --urls http://127.0.0.1:5206
```

```powershell
$env:PYTHONIOENCODING = 'utf-8'
python tests/demo_browser.py
```

## Phạm vi kiểm thử

| Khu vực | Kiểm tra |
| --- | --- |
| Hộp thư | Đăng nhập, đọc và tải tệp, trả lời, tìm kiếm nâng cao, đánh dấu sao, xóa và khôi phục thư, nhãn độc lập với thư mục |
| Soạn và gửi | Lưu nháp, tải tệp, giao thư giữa hai tài khoản, hẹn giờ và hủy, làm sạch HTML chứa script và ảnh từ xa |
| Cá nhân | Mở danh bạ và cài đặt, Tiếng Việt/English, giao diện sáng/tối, đọc chia khung, kết nối ngoại tuyến PWA |
| Quản trị | Dashboard, tạo tài khoản, nhập/xuất Excel, kiểm tra DNS mô phỏng, mở danh sách địa chỉ và nhật ký, TOTP, liệt kê và thu hồi phiên |
| Truy cập | Nhân viên bị từ chối vào Admin, đọc thư của người khác trả 404, hộp dùng chung Demo giới hạn cho thành viên |
| Mobile | Đăng nhập, chiều rộng màn hình, danh sách thư, đọc thư, menu và trình soạn thư |
| Tích hợp giả lập | Phân tích kết quả API Mailcow, xác thực endpoint, từ chối chia sẻ hộp cá nhân, Sieve và cách ly Demo |

Ảnh chụp các trạng thái giao diện được lưu trong [artifacts/screenshots](../artifacts/screenshots).

## Phạm vi còn phải nghiệm thu

- SQL Server cục bộ đã qua migration, kiểm tra tranh chấp hàng đợi và khôi phục từ bản sao lưu. Nghiệm thu vận hành còn gồm kết nối SQL Server trên hạ tầng triển khai, quyền tài khoản ứng dụng và khôi phục đồng bộ SQL, key ring và Mailcow. Demo dùng EF Core InMemory và đặt lại dữ liệu khi tiến trình khởi động lại.
- IMAP, SMTP, Mailcow API, độ tương thích Dovecot IDLE, IMAP ACL, alias, Sieve, hạn mức gửi, số liệu Rspamd/Postfix và bản sao Sent cần kiểm tra trên bản Mailcow thực tế. Luồng hộp thư dùng chung Production yêu cầu Mailcow hỗ trợ mailbox groups và IMAP grants. [OpenAPI Mailcow](https://github.com/mailcow/mailcow-dockerized/blob/master/data/web/api/openapi.yaml)
- DNS công khai, chứng chỉ TLS và việc gửi/nhận giữa hệ thống ngoài Internet cần môi trường được phê duyệt. Diagnostics Production dùng DNS-over-HTTPS của Cloudflare để đọc MX, TXT và PTR, đồng thời kiểm tra TLS của máy chủ IMAP được cấu hình.
- Tiếng Việt và English áp dụng cho đăng nhập, webmail, biểu mẫu cài đặt và các màn hình quản trị. Dữ liệu người dùng giữ nguyên ngôn ngữ gốc. Một số thông báo từ backend hoặc máy chủ thư vẫn dùng ngôn ngữ của nguồn phát sinh.
- Danh sách gom các thư theo Message-ID/References trong trang hiện tại. Khi mở cuộc hội thoại, ứng dụng tìm thêm thư liên quan trong các thư mục đang truy cập được. Thư mục IMAP đã chuyển vào thùng rác được khôi phục về Inbox theo luồng Production. Demo ghi lại thư mục trước khi xóa.
- Danh sách phiên hiển thị trình duyệt, IP và thời điểm đăng nhập. Người dùng có thể thu hồi từng phiên khác hoặc thu hồi tất cả. TOTP cấp mã khôi phục dùng một lần khi bật. Kiểm tra tệp đính kèm ở ứng dụng giới hạn định dạng, kích thước và chữ ký thực thi cơ bản. Nghiệm thu quét virus Production trên Mailcow thuộc bước kết nối máy chủ thật.
- Thống kê nhận toàn hệ thống Production đang dựa trên số thư Rspamd đã quét. Số này có thể gồm luồng ngoài thư đến. Kiểm tra số liệu theo kỳ với hệ thống giám sát khi triển khai.

## Hợp đồng tích hợp danh bạ HRM

`GET /api/integration/v1/directory?page=1` trả về danh bạ công ty đang hoạt động với các trường `id`, `email`, `name`, `branch` và `department`. Mỗi trang có tối đa 100 bản ghi và cờ `more`. Cấu hình `Integration__DirectoryToken` từ kho bí mật và gửi qua header `Authorization: Bearer <token>` qua HTTPS. Endpoint trả 404 khi chưa cấu hình token từ 32 ký tự. API chỉ đọc dữ liệu nội bộ Nhật Tân Mail. 

