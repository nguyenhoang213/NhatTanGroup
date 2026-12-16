# Triển khai NhatTanHRM trên VPS đã chuẩn bị

Gói `quanlynhansu-linux-x64.tar.gz` chỉ chứa Web/Worker Release framework-dependent `linux-x64`, SDK Linux, công cụ và mẫu cấu hình. Không chứa database, mật khẩu, tệp nghiệp vụ hoặc khóa thực. Không cần cài .NET SDK trên VPS. Thực hiện các lệnh VPS bằng tài khoản SSH quản trị có sudo; `hrm` chỉ là tài khoản dịch vụ.

## Đối chiếu với bộ cũ

| Thành phần | Bộ cũ | Gói dành cho VPS này |
| --- | --- | --- |
| User/group | quanlynhansu | hrm |
| Web / Worker | /opt/quanlynhansu/web, worker | /opt/nhattangroup/hrm/web, worker |
| SDK | /opt/quanlynhansu/native-sdk | /opt/nhattangroup/hrm/native-sdk |
| Dữ liệu gốc | /var/lib/quanlynhansu | /var/lib/nhattangroup/hrm |
| Cấu hình | /etc/quanlynhansu | /etc/nhattangroup/hrm |
| Service | quanlynhansu-web/worker | nhattangroup-hrm-web/worker |
| SQL | Bộ cũ có Compose khởi tạo container | Giữ SQL/Docker/HRM_DB đã restore; gói này không quản lý container |
| Publish lần đầu | Bộ cũ từng tự start | Bản sửa giữ trạng thái: app đang dừng vẫn dừng; đang chạy chỉ restart đúng app |

Trong `/var/lib/nhattangroup/hrm`, dùng `data/PrivateUploads`, `data/App_Data`, `data/uploads` cho tệp nghiệp vụ; `keys`, `spool`, `ipc`, `state` tách riêng. Đây là các thư mục con của đường dẫn dữ liệu bạn đã chuẩn bị. `Documents__StoragePath` trỏ `data/PrivateUploads/Documents`. Publish tạo symlink `PrivateUploads`, `App_Data`, `wwwroot/uploads`; tuyệt đối không dùng `rsync --delete` với thư mục dữ liệu/cấu hình.

## 1. Kiểm tra VPS

```bash
uname -m
lsb_release -ds
dotnet --list-runtimes
id hrm
sudo ss -lntup
sudo docker ps
sudo nginx -t
```

Yêu cầu x86_64, Ubuntu 24.04 và cả `Microsoft.NETCore.App`, `Microsoft.AspNetCore.App` 10.0.16 hoặc bản vá tương thích mới hơn. Giữ SQL chỉ tại `127.0.0.1:1433`; user/group dịch vụ không root, không cần quyền Docker. Cổng 5086/7662 chỉ loopback, không mở Internet.

Dependency bổ sung của công cụ/ảnh/PDF và SDK:

```bash
sudo apt-get update
sudo apt-get install -y rsync python3 binutils libc6 libstdc++6 libgcc-s1 zlib1g libicu74 libssl3t64 libfontconfig1 fonts-dejavu-core tzdata
```

SDK có `libHCISUPCMS.so`, `libHCISUPAlarm.so`, SS/Stream, `HCAapSDKCom`, các thư viện hpr/NetUtils/NPQos/sqlite/z và libssl/libcrypto đi kèm. Không đổi tên thư viện Windows hoặc thay bằng ARM. Một số thư viện đi kèm mang tên OpenSSL 1.0.0; đây là dependency của SDK đang dùng, không thay thế OpenSSL hệ thống. Kiểm tra load/dependency không phải chứng nhận cập nhật bảo mật của nhà cung cấp.

## 2. Upload và cài thư mục ứng dụng

Trên Windows, thay `<SSH_USER>` và `<VPS_IP>` bằng giá trị thật; dùng Python 3.12 trở lên cho công cụ chuyển dữ liệu:

```powershell
scp .\artifacts\vps-deployment\quanlynhansu-linux-x64.tar.gz <SSH_USER>@<VPS_IP>:~/
ssh <SSH_USER>@<VPS_IP>
```

Trên VPS:

```bash
sudo install -d -m 0755 /opt/nhattangroup/staging
sudo tar -xzf ~/quanlynhansu-linux-x64.tar.gz -C /opt/nhattangroup/staging
cd /opt/nhattangroup/staging/quanlynhansu-linux-x64
sudo bash deploy/install-prepared-vps.sh
sudo bash deploy/publish.sh web "$PWD/web"
sudo bash deploy/publish.sh worker "$PWD/worker"
sudo systemd-analyze verify /etc/systemd/system/nhattangroup-hrm-{web,worker}.service
```

Install giữ file `.env`, unit và Nginx đã tồn tại. Nếu máy đã có unit khác, đọc `systemctl cat` và so với mẫu trước khi dùng; không chạy song song hai tên service trỏ cùng binary. Lần đầu app vẫn dừng; không enable/start Worker. Không chạy lại bộ `install-layout.sh` cũ vì bộ đó dùng đường dẫn/user cũ và có mẫu SQL khác.

Nếu một unit cùng tên đã tồn tại nhưng khác mẫu, installer dừng và nêu đường dẫn để đối chiếu; không ghi đè. Giữ cấu hình Nginx hiện hữu nếu đã có và tích hợp upstream/domain/TLS đúng sau khi đọc mẫu.

Kiểm SDK trên chính VPS bằng tài khoản dịch vụ:

```bash
sudo -u hrm env LD_LIBRARY_PATH=/opt/nhattangroup/hrm/native-sdk:/opt/nhattangroup/hrm/native-sdk/HCAapSDKCom python3 deploy/check-native.py /opt/nhattangroup/hrm/native-sdk
ldd /opt/nhattangroup/hrm/web/libSkiaSharp.so
```

Lệnh kiểm 15 ELF x64, mọi dependency của chúng, khả năng load CMS/Alarm và các export mà Worker dùng. Không gọi SDK Init, mở listener hoặc liên hệ thiết bị. Phải xử lý mọi `not found` trên VPS trước khi chạy Worker sau này; kết quả WSL không thay thế kiểm máy đích.

## 3. Chuẩn bị tệp và khóa trên Windows

Giải nén gói triển khai vào một thư mục công cụ trên Windows. Dùng đúng tài khoản Windows đã chạy ứng dụng để đọc DPAPI. Tìm content root thực của Web/Worker và cấu hình storage thực; không chọn nhầm thư mục source nếu hệ thống Windows chạy từ publish khác.

```powershell
tar -xzf .\artifacts\vps-deployment\quanlynhansu-linux-x64.tar.gz -C C:\HRM-Transfer
python C:\HRM-Transfer\quanlynhansu-linux-x64\deploy\export-shared-data.py --web-root "C:\DUONG-DAN-WEB-DANG-CHAY" --documents "C:\DUONG-DAN-DOCUMENTS-THUC" --spool "C:\DUONG-DAN-SPOOL-WORKER-THUC" --output "C:\HRM-Transfer\hrm-shared-data.tar.gz"
```

Tạo trước `C:\HRM-Transfer` trong vị trí chỉ người quản trị được đọc. Nếu đã xác nhận không có spool chờ, thay `--spool ...` bằng `--no-spool`. Với bản Development đã dùng trong cuộc trao đổi này, Documents từng đặt ở `%LOCALAPPDATA%\NhatTanHRM\DevelopmentData\Documents` và hiện đã dọn sạch mẫu; cần đối chiếu lại hệ thống Windows thực tế.

Công cụ sao chép ảnh/tệp dưới `wwwroot/uploads`, hợp đồng và tệp riêng dưới `PrivateUploads`, dữ liệu `App_Data`, Documents ngoài publish và spool. Giữ tên/đường dẫn tương đối, không xóa hay sửa nguồn, không dừng Windows. Tệp thay đổi trong lúc copy sẽ khiến lần xuất dừng; Windows vẫn hoạt động nên đây chỉ là snapshot tại thời điểm xuất.

Nếu Windows đặt tệp đề nghị/giải trình ở ngoài content root, thêm `--work-request-attachments "DUONG-DAN-THUC"` và/hoặc `--attendance-explanations "DUONG-DAN-THUC"`; công cụ chuyển chúng sang thư mục App_Data tương ứng với cấu hình VPS. Không bỏ qua các override storage đang dùng thực tế.

Khóa tại `%LOCALAPPDATA%\NhatTanHRM\IsupKeys` được đọc qua DPAPI dưới đúng tài khoản. Công cụ giữ ID, descriptor, ngày và revocation của master key, bọc lại bằng chứng thư PFX mới có mật khẩu được nhập kín (tối thiểu 16 ký tự). Không tạo master key thay thế, không ghi master key giải mã ra đĩa, không thay ciphertext trong HRM_DB. Chứng thư này chỉ bảo vệ kho khóa, khác TLS Nginx. Giữ mật khẩu PFX để điền cấu hình VPS. Nếu hệ thống thật chạy bằng tài khoản Windows khác, chạy export dưới tài khoản đó; không xuất khóa từ tài khoản không liên quan.

Archive chuyển dữ liệu chứa dữ liệu nhân sự và private key PFX đã mã hóa, phải lưu kín và truyền qua SSH. Không đưa vào Git hoặc gói binary. SQL đã restore có thể lệch với các thay đổi Windows xảy ra sau thời điểm restore; cần đối chiếu SQL/tệp/spool lần cuối khi chốt chuyển thật. Spool là sự kiện chờ, không phải thư mục ảnh; chưa được replay khi Worker vẫn dừng.

## 4. Import trên VPS và điền bí mật

```powershell
scp C:\HRM-Transfer\hrm-shared-data.tar.gz <SSH_USER>@<VPS_IP>:~/
```

```bash
chmod 600 ~/hrm-shared-data.tar.gz
cd /opt/nhattangroup/staging/quanlynhansu-linux-x64
sudo python3 deploy/import-shared-data.py ~/hrm-shared-data.tar.gz
sudo python3 deploy/configure-production.py
sudo bash deploy/verify-keyring.sh
```

Import yêu cầu hai app ở VPS đang dừng, kiểm đường dẫn và từ chối symlink/thành phần archive bất thường. Chỉ thêm tệp mới hoặc chấp nhận tệp đã tồn tại có nội dung giống hệt; không ghi đè tệp khác nội dung. Nếu báo khác biệt, xử lý theo nguồn đúng trước khi thử lại. Nhập kín mật khẩu SQL `hrm_app` và PFX khi cấu hình, không đặt vào lệnh/shell history. Trình cấu hình chỉ thay mẫu chưa điền; file đã cấu hình được giữ lại để chỉnh bằng `sudoedit`.

`verify-keyring.sh` chạy .NET dưới UID hrm qua systemd transient unit, đọc config riêng, giải mã probe được tạo bằng kho khóa nguồn. Không kết nối SQL hoặc thiết bị. Điều này xác nhận master key dùng chung đã chuyển được; vẫn cần kiểm các ciphertext nghiệp vụ thực tế dưới quyền phù hợp khi nghiệm thu.

Rà soát các file bằng `sudoedit /etc/nhattangroup/hrm/{common,web,worker}.env`:

- common: HRM_DB, loopback SQL, hrm_app, đường dẫn keys/PFX và mật khẩu chính xác.
- web: `BackgroundJobs__Enabled=false`, `WorkRecurring__Enabled=false`, `WorkReminders__Enabled=false`; giữ ApprovalWorkflow theo lựa chọn nghiệp vụ. SMTP/WebPush còn placeholder, chưa dùng khôi phục mật khẩu qua email/thông báo push trước khi điền thông số thật.
- worker: `Isup__LinuxProductionEnabled=false`, `Isup__BiometricsEnabled=false` và chưa thay placeholder IP nếu chưa chốt chuyển thiết bị. Worker vẫn dừng. Khi được xác nhận vận hành ISUP sau này mới điền IPv4 VPS, bật cờ Linux Production và tính năng sinh trắc cần dùng.

Hai unit cùng UID `hrm`, cùng TMPDIR `/var/lib/nhattangroup/hrm/ipc`, `PrivateTmp=false`, shared key ring và application name hiện có. Named pipe, CurrentUserOnly, nonce và giao thức Web–Worker giữ nguyên. Dữ liệu/keys/spool/ipc/state 0700 hrm:hrm; `.env`/PFX 0640 root:hrm, cấu hình 0750, binary/SDK root-owned chỉ đọc.

## 5. Kiểm HRM_DB đã restore

Qua SSMS/SSH tunnel với tài khoản quản trị SQL hiện hữu, đọc `SELECT @@VERSION`, `sys.database_principals`, quyền của user `hrm_app` và `dbo.__EFMigrationsHistory`. Không dùng sa trong `.env`; không tự cấp grants Authorization V2. Đối chiếu user/login SID sau restore theo tài khoản SQL đã chuẩn bị.

Nguồn được kiểm gần nhất có **92 migration**, cuối `20261213003148_AddCompanyDocuments`. Startup chỉ kiểm kết nối và pending EF migrations; không tự migrate/seed/grant. Nếu bản restore thiếu migration, dừng nghiệm thu và lập bước cập nhật schema riêng theo xác nhận; gói này không chạy migration. Giữ SQL Server 2025 cùng hoặc mới hơn build nguồn Windows, không restore xuống 2022. Không tạo database khác, không chạy Compose SQL của bộ cũ, không down/remove container/volume hiện tại.

## 6. Nginx và HTTPS

DNS `one.nhattangroup.vn` trỏ VPS. Cài chứng thư TLS thật trước khi bật mẫu HTTPS. Nếu chưa có chứng thư, có thể dùng Certbot standalone sau khi kiểm cổng 80 đang rảnh; nếu Nginx đang phục vụ site khác, dùng webroot hoặc quy trình ACME hiện có để tránh dừng site khác. Không bật site mẫu có đường dẫn cert chưa tồn tại.

Với domain này chưa có virtual host/TLS, dùng HTTP tạm cho ACME, không cần dừng Nginx:

```bash
sudo apt-get install -y certbot
sudo install -d -m 0755 /var/www/letsencrypt
sudo ln -s /etc/nginx/sites-available/nhattangroup-hrm-http /etc/nginx/sites-enabled/nhattangroup-hrm
sudo nginx -t
sudo systemctl reload nginx
sudo certbot certonly --webroot -w /var/www/letsencrypt -d one.nhattangroup.vn
sudo ln -sfn /etc/nginx/sites-available/nhattangroup-hrm /etc/nginx/sites-enabled/nhattangroup-hrm
sudo nginx -t
sudo systemctl reload nginx
```

Nếu đã có TLS/site cùng domain, đọc cấu hình hiện hữu và tích hợp mẫu; không tạo hai virtual host trùng domain. Khi bật HTTPS từ cert đã có, chỉ tạo symlink còn thiếu như dưới đây.

```bash
sudo ln -s /etc/nginx/sites-available/nhattangroup-hrm /etc/nginx/sites-enabled/nhattangroup-hrm
sudo nginx -t
sudo systemctl reload nginx
```

Chỉ tạo symlink nếu chưa tồn tại. Mẫu đưa mọi request, kể cả `/uploads`, qua ASP.NET tại 127.0.0.1:5086; không alias ảnh/tệp nhân sự. Không bật thêm proxy Cloudflare cho ISUP. Nếu Web dùng Cloudflare proxy, phải rà thêm trusted proxy/IP thực thay vì tin header tùy ý.

DNS `isup.nhattangroup.vn` phải **DNS only**, trỏ IPv4 VPS. Firewall hiện có 7660 TCP, 7661 TCP/UDP phù hợp cấu hình dự kiến; chưa có Worker nhận thiết bị. Không tự mở 7662: face transfer tùy chọn hiện để trống và listener chỉ loopback. Không thay cấu hình thiết bị hoặc DNS ISUP trong đợt chuẩn bị gói.

## 7. Chỉ khởi động Website để nghiệm thu

Sau khi SQL/quyền/keys/tệp/TLS đã được đối chiếu và cấu hình nền vẫn tắt:

```bash
sudo systemctl start nhattangroup-hrm-web
sudo systemctl status nhattangroup-hrm-web --no-pager
sudo journalctl -u nhattangroup-hrm-web -n 80 --no-pager
curl -I -H 'Host: one.nhattangroup.vn' http://127.0.0.1:5086/Account/Login
curl -I https://one.nhattangroup.vn/Account/Login
sudo systemctl is-active nhattangroup-hrm-worker
```

Worker phải còn `inactive` (is-active trả exit code khác 0 là bình thường). Tắt BackgroundJobs chặn 8 nhóm hosted writer của Web: batch sinh trắc, tự bắt đầu công việc, chốt công, cập nhật trạng thái hợp đồng, phát thông báo, browser push, công việc lặp và nhắc việc. Các thao tác nghiệp vụ trực tiếp qua giao diện vẫn ghi database theo quyền hiện hữu; không dùng chúng như kiểm thử chỉ đọc.

Kiểm đăng nhập, quyền xem, ảnh, tải hợp đồng/tài liệu và lịch sử. Chưa `enable` app trong giai đoạn nghiệm thu này, chưa `start` Worker, chưa bật tác vụ nền, chưa chuyển máy chấm công. Khi chốt vận hành sẽ có bước cho phép riêng; không coi Website mở được là đã hoàn tất chuyển SQL/tệp/spool/thiết bị.

## 8. Cập nhật phiên bản sau này

Từ repo Windows, tạo lại đúng một bản publish/gói hiện tại:

```powershell
powershell -ExecutionPolicy Bypass -File deployment\ubuntu\Publish-PreparedVps.ps1
scp .\artifacts\vps-deployment\quanlynhansu-linux-x64.tar.gz <SSH_USER>@<VPS_IP>:~/
```

Giải nén lại gói binary tại staging rồi chọn đúng app:

```bash
sudo tar -xzf ~/quanlynhansu-linux-x64.tar.gz -C /opt/nhattangroup/staging
cd /opt/nhattangroup/staging/quanlynhansu-linux-x64
sudo bash deploy/publish.sh web "$PWD/web"
# Khi thực sự cần cập nhật Worker, chạy riêng:
sudo bash deploy/publish.sh worker "$PWD/worker"
```

Chỉ service đang chạy của app được chọn mới dừng/restart; service đang dừng vẫn dừng. Không tác động SQL, app còn lại, dữ liệu, cấu hình hay khóa. Không chạy lại import/configure/install cho mỗi lần cập nhật binary. Không chỉnh schema tự động hoặc giữ nhiều bản package/build; kiểm tương thích schema trước khi cập nhật độc lập. Khi đang nghiệm thu tiếp tục giữ cờ nền tắt. Gói không tự SSH, upload, deploy hoặc chạy lệnh trên VPS.
