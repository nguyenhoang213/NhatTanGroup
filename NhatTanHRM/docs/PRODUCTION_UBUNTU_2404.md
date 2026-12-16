# Production Ubuntu 24.04 — kiến trúc đã chốt ngày 13/12/2026

**Cập nhật theo VPS đã chuẩn bị:** user `hrm`, `/opt/nhattangroup/hrm`, `/var/lib/nhattangroup/hrm`, `/etc/nhattangroup/hrm`, SQL/HRM_DB đã restore. Dùng [DEPLOY_VPS_NHATTANGROUP.md](DEPLOY_VPS_NHATTANGROUP.md) và gói trong `artifacts/vps-deployment`; không chạy installer/Compose SQL của cấu trúc cũ bên dưới. `publish.sh` nay giữ trạng thái dừng của app, chỉ restart app vốn đang chạy.

Chưa triển khai VPS. Tài liệu và công cụ dưới đây chuẩn bị cho lần triển khai được người dùng xác nhận; không phải yêu cầu tự khởi động Production hoặc tự chuyển database.

## Kiến trúc

- Một VPS Ubuntu 24.04 LTS x64.
- Website và ISUP Worker chạy trực tiếp bằng hai unit systemd độc lập, cùng user/group `quanlynhansu`, không root và không thêm user này vào nhóm Docker.
- SQL Server **2025 Express** trong một container Docker, một named volume bền vững, chỉ publish `127.0.0.1:1433`. Chỉ dùng HRM_DB cho dữ liệu ứng dụng, không tạo database Production khác.
- Nginx: `one.nhattangroup.vn` → HTTPS → Kestrel `127.0.0.1:5086`.
- Thiết bị ISUP: `isup.nhattangroup.vn`, DNS only → IPv4 VPS, CMS 7660 và Alarm 7661. Native Server Information hiện dùng IPv4; `Isup__AdvertisedAddress` phải là IP VPS tương ứng với bản ghi DNS.
- Giữ nguyên named pipe `QuanLyNhanSu.ISUP.Biometrics.v1`, `CurrentUserOnly`, Data Protection và nonce. Hai unit cùng UID, cùng TMPDIR và không tách namespace bằng PrivateTmp.

## Thư mục

| Đường dẫn | Nội dung/quyền |
| --- | --- |
| `/opt/quanlynhansu/web` | Binary website, root sở hữu; ứng dụng chỉ đọc. |
| `/opt/quanlynhansu/worker` | Binary Worker, cập nhật độc lập website. |
| `/opt/quanlynhansu/native-sdk` | SDK Linux x64 và thư viện phụ thuộc; root sở hữu, service đọc/nạp. |
| `/etc/quanlynhansu/common.env`, `web.env`, `worker.env` | Cấu hình tách khỏi publish; root:quanlynhansu 0640, không đưa bí mật vào Git. |
| `/etc/quanlynhansu/sql.env` | Mật khẩu sa cho container, root:root 0600; không truyền cho app. |
| `/etc/quanlynhansu/key-protection.pfx` | Chứng thư bảo vệ kho khóa có private key, root:quanlynhansu 0640. Khác chứng thư HTTPS. |
| `/var/lib/quanlynhansu/keys` | Kho khóa hiện hữu đã chuyển tương thích; quanlynhansu 0700, dùng chung hai service. |
| `/var/lib/quanlynhansu/data` | Dữ liệu/tệp nghiệp vụ, quanlynhansu 0700. |
| `/var/lib/quanlynhansu/spool`, `ipc`, `state` | Spool, namespace IPC và dữ liệu SDK; quanlynhansu 0700. |
| `quanlynhansu_sql_data` | Named volume Docker gắn tại `/var/opt/mssql`; không đụng tới khi publish ứng dụng. |

Publish tạo symlink từ `PrivateUploads`, `App_Data`, `wwwroot/uploads` đến các thư mục tương ứng bên ngoài binary. Kho tài liệu mới dùng `Documents__StoragePath=/var/lib/quanlynhansu/data/PrivateUploads/Documents`. Không dùng rsync trực tiếp vào toàn bộ `/opt/quanlynhansu` hoặc `/var/lib/quanlynhansu`.

## Nguồn SQL đã kiểm chỉ đọc

Windows SQL Server `17.0.1000.7` (SQL Server 2025 RTM), Enterprise Evaluation; HRM_DB compatibility **170**, collation `SQL_Latin1_General_CP1_CI_AS`, recovery FULL. File dữ liệu 200 MB và log 200 MB (dung lượng file đã cấp, không phải lượng dữ liệu sử dụng). Có 91 migration history, migration cuối trước phần tài liệu là `20261208164236_AddCandidateProbationConversion`.

Không thấy FileTable, FILESTREAM, memory-optimized table, CLR người dùng, full-text index, external data source, CDC, replication hoặc persisted SKU feature trong metadata đã đọc. TDE đang tắt. Có bảy trigger nghiệp vụ và một Windows database principal; cần bảo toàn trigger, Identity/Authorization V2/grants/audit khi chuyển và đối chiếu login/user SQL ở máy đích. Các kiểm tra này chưa thay thế một lần restore và nghiệm thu trên dữ liệu thật.

Đích phải là SQL Server 2025 cùng hoặc mới hơn build nguồn; không restore xuống 2022. Người dùng đã chọn **Express 2025**, không dùng Developer/Evaluation cho Production. Express có giới hạn tài nguyên và dung lượng; cần đối chiếu tải thực tế và dữ liệu sinh trắc/đính kèm trong database khi vận hành. Bản SQL container đã tải sẽ được ghi bằng phiên bản thực tế trong báo cáo kiểm thử, không suy đoán từ tag `2025-latest`.

Phương án chuyển tiêu chuẩn là backup/restore HRM_DB Windows → HRM_DB Linux, với `MOVE` cho đường dẫn file Linux; đối chiếu login SID/Windows user, quyền runtime và khóa Data Protection riêng. **Chưa tạo backup, restore, thay recovery model hoặc chuyển database** trong đợt chuẩn bị. Quy tắc không tự backup vẫn áp dụng. Recovery FULL cần được đưa vào phương án quản lý transaction log khi chốt chuyển dữ liệu; không tự đổi sang SIMPLE hoặc thêm lịch backup.

## Chuẩn bị VPS, sau khi được xác nhận triển khai

1. Cài Docker Engine/Compose, Nginx, ASP.NET Core Runtime 10.0.16 hoặc bản vá tương thích mới hơn, ICU, fontconfig, font DejaVu, rsync, Python 3, tzdata. Dùng x64; không dùng image ARM/emulation cho SDK hiện có.
2. Chạy `sudo bash deployment/ubuntu/install-layout.sh`. Script chỉ chuẩn bị user, đường dẫn, mẫu cấu hình và unit; không khởi động/enable app hoặc SQL, không restore/migrate database.
3. Điền cấu hình riêng tại `/etc/quanlynhansu`, chuyển đúng kho khóa/chứng thư và các tệp nghiệp vụ. Không tạo kho khóa mới thay thế khóa đang mã hóa dữ liệu. Cấu hình SMTP, WebPush, font và bốn cờ ApprovalWorkflow theo mẫu; không chép User Secrets vào Git.
4. Chạy SQL bằng Compose riêng: `sudo docker compose -f /etc/quanlynhansu/compose.sql.yml up -d sql`. Lệnh này chưa tạo HRM_DB. Không chạy `down -v`, không gỡ volume và không dùng script khởi tạo database tự động.
5. Chỉ sau khi kế hoạch chuyển HRM_DB được cho phép mới thực hiện chuyển dữ liệu, xử lý login riêng cho app, kiểm migration, khóa giao dịch SQL, trigger và quyền. Không dùng sa làm tài khoản web/Worker; không seed hoặc cấp grants Authorization V2 tự động.
6. Đối chiếu migration mới của Quản lý tài liệu với nguồn trước khi áp. Tạo các bảng/cột/quyền mới bằng migration EF; không sửa migration đã áp, không xóa dữ liệu cũ.
7. Publish web/Worker cho `linux-x64`, framework-dependent. Dùng `publish.sh web /absolute/web-output` và `publish.sh worker /absolute/worker-output` riêng. Script chỉ dừng/khởi động đúng unit được chọn; không có lệnh Docker hoặc SQL, không xóa dữ liệu nghiệp vụ. Nếu source thiếu file hoặc target chứa thư mục dữ liệu thật chưa chuyển thành symlink, script dừng để xử lý rõ ràng.
8. Cài chứng thư HTTPS thật cho `one.nhattangroup.vn`, điền Nginx theo mẫu, kiểm `nginx -t` rồi enable site. Không alias `/uploads`; đường dẫn này phải đi qua kiểm quyền ASP.NET. Không cache tệp nhân sự/HTML/JSON bằng quy tắc static cache.
9. Khi nghiệm thu xong, mới enable/start hai service và chuyển từng thiết bị/chi nhánh. Tránh hai bản web Production cùng chạy các tác vụ nền trên HRM_DB hoặc hai Worker cùng xử lý thiết bị.

Website và Worker cập nhật cùng schema tương thích theo từng chức năng. Cập nhật độc lập không có nghĩa có thể chạy binary cũ với schema không tương thích; không tự Down/restore sau lỗi.

## DNS, cổng và SSMS

- `one.nhattangroup.vn` trỏ VPS; mẫu hiện giả định Nginx trực tiếp là proxy đầu tiên. Nếu bật thêm CDN proxy cho website, phải cấu hình IP tin cậy của tầng đó trước khi dùng IP khách cho rate limit; không tin header do khách tự gửi.
- `isup.nhattangroup.vn` là bản ghi DNS only; không đi qua HTTP proxy của Cloudflare/CDN cho CMS/Alarm.
- Web: 80/443. CMS: 7660 theo TCP/UDP mà thiết bị thực tế dùng. Alarm cấu hình MQTT/type 2: TCP 7661; chỉ mở UDP 7661 khi giao thức thiết bị thực sự cần. Không mở 1433 ra Internet.
- Kênh ảnh khuôn mặt giữ listener 7662 ở loopback. Nếu cần cho máy tải ảnh, dùng location `/biometric-face/` trên Nginx theo khối tùy chọn và cấu hình FaceImageBaseUrl; không tự mở public 7662. Không ghi access log URL bearer ảnh tạm.
- Đồng bộ giờ VPS/thiết bị, timezone dịch vụ Asia/Ho_Chi_Minh.

Từ Windows mở tunnel bằng tài khoản SSH quản trị riêng, không phải user service nologin:

```powershell
ssh -N -T -o ExitOnForwardFailure=yes -L 127.0.0.1:11433:127.0.0.1:1433 vps-admin@VPS_IP
```

SSMS kết nối `tcp:127.0.0.1,11433` bằng SQL Authentication. Bind tunnel chỉ localhost Windows. Mã hóa kết nối SQL; nếu dùng chứng thư tự ký tại endpoint loopback, việc Trust Server Certificate phải được chọn có chủ đích như cấu hình mẫu, không dùng cho endpoint SQL công khai.

## Kiểm thử WSL

Distro riêng `Ubuntu-24.04` được cài cho đợt này; không thay Ubuntu 26.04 và phiên Development LAN cũ. `deployment/ubuntu/wsl-rehearsal.py` từ chối chạy ngoài WSL Ubuntu 24.04 và trên SQL fixture có user database.

Fixture dùng **hai unit systemd thực**, user quanlynhansu, native SDK thật lắng nghe loopback 7660/7661, các class IPC hiện có và EF InMemory. Operation fixture đã Completed, không có thiết bị/key thật nên không phát lệnh ghi phần cứng. Chứng thư/mẫu/spool/tệp thử là dữ liệu tổng hợp. Docker Express chỉ có database hệ thống; SQL thử RowVersion, applock, decimal và JSON trong tempdb.

Kiểm độc lập publish, quyền SDK/tệp, IPC khác UID, lưu dữ liệu volume sau restart và Nginx TLS được ghi ở `artifacts/linux-production/wsl-rehearsal.json` và các log fixture. Không coi kết quả này là nghiệm thu restore HRM_DB, hiệu năng Production hoặc toàn bộ phần cứng tại chi nhánh.

Nguồn đối chiếu: [Microsoft — container SQL](https://learn.microsoft.com/en-us/sql/linux/quickstart-install-connect-docker?view=sql-server-ver17), [chuyển Windows → Linux](https://learn.microsoft.com/en-us/sql/linux/sql-server-linux-migrate-restore-database?view=sql-server-ver17), [nền tảng Linux](https://learn.microsoft.com/en-us/sql/linux/sql-server-linux-release-notes?view=sql-server-ver17), [giới hạn edition 2025](https://cdn-dynmedia-1.microsoft.com/is/content/microsoftcorp/microsoft/bade/documents/products-and-services/en-us/owned-and-operated/SQL-Server-2025-Editions.pdf).
