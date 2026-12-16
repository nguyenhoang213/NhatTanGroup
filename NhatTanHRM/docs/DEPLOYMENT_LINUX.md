# Chạy thử Web và ISUP Worker trên Linux

**Cập nhật 13/12/2026:** Kiến trúc Production đã chốt Ubuntu 24.04, hai service cùng user quanlynhansu và SQL Server 2025 Express Docker trên cùng VPS. Đã kiểm thử lab WSL 24.04; chưa triển khai VPS. Xem [hướng dẫn Production](PRODUCTION_UBUNTU_2404.md) và [bàn giao mới](BAN_GIAO_20261213.md). Các mục dưới ghi lịch sử phiên thử Development ngày 12/12, gồm các giới hạn và trạng thái khóa tại thời điểm đó; không dùng thay hướng dẫn Production mới.

Cập nhật 12/12/2026: đã đối chiếu ABI/callback và mở chế độ Worker Linux Development LAN riêng cho `MCCNH`, `MCCTEST`. Web vẫn chỉ nghe localhost. Thông số mạng, khóa và kết quả tại [thử nghiệm LAN](LINUX_ISUP_LAN_TRIAL_20261212.md); chế độ `LinuxSdkTrial` loopback cũ vẫn từ chối thiết bị.

Đã khởi động Web MVC và ISUP Worker thật trên Ubuntu 26.04.1 LTS/WSL2 x64 ngày 12/12/2026. Đây là bản thử Development trên localhost, chưa phải chuyển hệ thống Production sang Linux. SQL Server/HRM_DB hiện hữu không được di chuyển hoặc thay đổi trong đợt này.

## Trạng thái đã kiểm

- ASP.NET Core Runtime 10.0.16, ICU 78; có gói native SkiaSharp Linux cùng phiên bản 4.151.2 với managed library.
- Website nghe `http://127.0.0.1:5086` (trên Windows mở `http://localhost:5086`). Sau khi người dùng cho phép cấu hình SQL, Web đã kết nối HRM_DB và trang đăng nhập trả HTTP 200; trang nhân viên/sinh trắc chuyển người chưa đăng nhập về trang đăng nhập.
- Worker nghe CMS TCP/UDP trên `127.0.0.1:17660`, Alarm chế độ MQTT trên TCP `127.0.0.1:17661`; giữ nguyên Worker Windows/Production.
- Đã kiểm dừng và khởi động lại hai tiến trình. Bộ sinh trắc học chạy trên Linux đạt 321 kiểm tra; 10 kiểm tra C# Linux về kho khóa/native loader và 11 kiểm tra tiến trình/cổng/cấu hình đều đạt. Bằng chứng tại `artifacts/isup-linux-probe/`.

## Giới hạn Worker Linux

`Isup:LinuxSdkTrial=true` là lựa chọn thử nghiệm rõ ràng, mặc định tắt. Chỉ chấp nhận Linux + Development, địa chỉ loopback, cổng riêng và tắt sinh trắc học. Worker từ chối callback thiết bị trước khi đọc payload; chưa cho máy thật đăng ký, chưa xử lý Alarm hoặc ghi dữ liệu từ máy. Native loader vẫn chặn Linux nếu không bật lựa chọn thử này.

Các layout listener đã hoạt động trong phép thử x64. Chưa chứng nhận toàn bộ ABI đăng ký/Alarm theo header Linux tương ứng. Việc nhận thiết bị thật cần một bước kiểm riêng trước khi bỏ giới hạn thử. Không coi IPC sinh trắc học hoặc toàn bộ chức năng Worker đã tương thích Linux.

## Kho khóa

Trên Windows tiếp tục dùng kho khóa cũ và DPAPI. Linux yêu cầu cấu hình riêng:

```text
Isup__KeyProtection__Directory=<thư mục tuyệt đối, dùng chung giữa Web và Worker Linux>
Isup__KeyProtection__CertificatePath=<đường dẫn tuyệt đối tới PFX có khóa riêng>
Isup__KeyProtection__CertificatePassword=<nạp từ nguồn bí mật>
```

Kho khóa Linux được mã hóa bằng chứng thư; thư mục có quyền 0700. Chứng thư, khóa riêng và mật khẩu thử nằm trong `/opt/quanlynhansu-test/system`, ngoài repo, với quyền truy cập hạn chế. Chứng thư thử có hạn 90 ngày, không dùng làm chứng thư Production. Cookie Development Linux có tên riêng để tránh ảnh hưởng phiên localhost Windows.

Kho khóa Linux mới không giải mã được các khóa/mẫu sinh trắc đã mã hóa bằng kho DPAPI Windows hiện hữu. Chưa chuyển đổi hoặc ghi lại dữ liệu này. Muốn vận hành thật cần phương án dùng khóa tương thích được duyệt riêng; không thay khóa hiện hữu hoặc đưa khóa giải mã vào repo/log.

## Lệnh quản lý bản thử hiện tại

Chạy từ thư mục gốc repo trong Ubuntu, bằng tài khoản có quyền truy cập thư mục thử `/opt/quanlynhansu-test` (lượt kiểm WSL hiện tại dùng root):

```bash
python3 tools/linux-system/manage.py status
python3 tools/linux-system/manage.py stop
python3 tools/linux-system/manage.py start
python3 tools/linux-system/check.py
```

Script chỉ gửi tín hiệu dừng tới PID có command line khớp đúng DLL thử đã lưu; không dừng tiến trình Windows hoặc dịch vụ Production. Log riêng ở `/opt/quanlynhansu-test/system/web.log` và `worker.log`. Không tự cài dịch vụ chạy cùng hệ thống.

Hai thư mục publish: `artifacts/isup-linux-probe/linux-web` và `linux-worker`. Cần publish cho `linux-x64`, `--self-contained false`; runtime thử tại `/opt/quanlynhansu-test/dotnet`. SDK QuickNV 1.0.3 Linux x64 nằm tại `artifacts/isup-linux-probe/package/runtimes/linux-x64/native`; script đặt LD_LIBRARY_PATH gồm thư mục này và HCAapSDKCom.

## Kết nối HRM_DB đã cấu hình theo xác nhận người dùng

Cấu hình Windows hiện hữu tiếp tục dùng Windows Integrated Authentication. Theo xác nhận “ok” sau khi duyệt kế hoạch cấu hình SQL, đã bật Mixed Mode và TCP cho SQL Server mặc định MSSQLSERVER, tạo login/user `hrm_linux_trial` chỉ thuộc `db_datareader` và `db_datawriter` trong HRM_DB, và khởi động lại SQL Server một lần. Không bật sa hoặc cấp sysadmin/db_owner/quyền sửa schema cho tài khoản thử.

SQL chỉ bind TCP 1433 trên `127.0.0.1` và giao diện WSL `172.26.32.1`, không bind IP Wi-Fi/LAN. Quy tắc firewall `NhatTanHRM.LinuxSqlTrial` chỉ cho client WSL hiện tại `172.26.43.235` tới địa chỉ WSL của Windows. Địa chỉ WSL có thể thay đổi sau khi khởi động lại; nếu thay đổi cần đối chiếu lại binding, firewall và cấu hình bí mật, không tự bật Listen All hoặc mở SQL ra LAN.

Mật khẩu được sinh ngẫu nhiên và chuyển qua stdin vào `/opt/quanlynhansu-test/system/connection-string`, quyền 0600; không có mật khẩu trong repo, log hoặc tham số lệnh. Kết nối thử dùng mã hóa TLS và TrustServerCertificate cho endpoint WSL nội bộ. Đây không phải cấu hình tin cậy chứng thư cho máy chủ Production từ xa. Launcher chỉ dùng tệp này nếu nó tồn tại; nếu thiếu, dùng địa chỉ không phục vụ SQL `127.0.0.1:1` với timeout ngắn, để Web báo đúng trạng thái chưa kết nối.

Đã kiểm SQL Authentication trực tiếp từ .NET trên Linux: HRM_DB kết nối được, đủ 91 migration history, không có pending migrations; quyền sysadmin/db_owner/ALTER LOGIN/ALTER DATABASE/CREATE TABLE đều bằng 0. Windows Authentication cũng kết nối lại thành công sau lần restart. Chỉ kiểm metadata, không sửa bản ghi nghiệp vụ hoặc thực thi migration. Bằng chứng: `linux-sql-check.log` và `sql-trial-setup.log` trong artifacts/isup-linux-probe.

Startup chỉ kiểm kết nối và EF pending migrations, không seed, migrate hoặc cấp quyền. Duy trì các quy tắc HRM_DB và Authorization V2 hiện hành. Đã kiểm GET trang đăng nhập trên trình duyệt desktop/mobile và kiểm chuyển hướng bảo vệ trang; không gửi mật khẩu Web, tạo phiên đăng nhập thử hoặc sửa dữ liệu nghiệp vụ để xác minh.

Nếu triển khai thật sau này: chạy bằng tài khoản dịch vụ riêng sau reverse proxy, không dùng root hoặc mở cổng Development; kiểm TLS, quyền tệp, upload, PDF/ảnh, IPC và toàn bộ luồng thiết bị với cấu hình đích thực tế trước khi chuyển vận hành.
