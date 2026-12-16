# Kết quả chuẩn bị gói VPS — 13/12/2026

Đã publish Web và ISUP Worker Release `linux-x64`, framework-dependent .NET 10; bổ sung công cụ chuyển Data Protection cho Windows và Linux. Gói hiện tại ở `artifacts/vps-deployment/quanlynhansu-linux-x64.tar.gz`, khoảng 159 MiB, có hướng dẫn `DEPLOY.md` bên trong. Không kèm SQL, mật khẩu, khóa thật hoặc tệp nghiệp vụ. Đây là chuẩn bị/kiểm thử cục bộ, chưa SSH hoặc triển khai lên VPS.

## Cấu trúc khớp VPS

- User/group `hrm`; unit `nhattangroup-hrm-web.service` và `nhattangroup-hrm-worker.service`.
- Binary `/opt/nhattangroup/hrm/{web,worker}`, SDK `/opt/nhattangroup/hrm/native-sdk`.
- Dữ liệu `/var/lib/nhattangroup/hrm/{data,keys,spool,ipc,state}`; config `/etc/nhattangroup/hrm`.
- SQL `127.0.0.1:1433`, HRM_DB, login hrm_app; giữ container/volume/DB đã restore. Không kèm Compose SQL trong gói này.
- Web loopback 5086 qua Nginx tại one.nhattangroup.vn; ISUP DNS only isup.nhattangroup.vn, CMS 7660 và Alarm 7661, chưa start Worker hoặc chuyển thiết bị.

Khác bộ cũ: user quanlynhansu và các gốc /opt, /var/lib, /etc/quanlynhansu được render sang đường dẫn trên. Installer cho VPS có sẵn giữ env/Nginx và từ chối ghi đè unit khác nội dung; không cài/khởi động SQL. Publisher giữ app đang dừng và chỉ restart app vốn đang chạy. Các công cụ cũ vẫn có để phục vụ cấu trúc thử trước đây; dùng gói/profile mới cho VPS này.

## Kiểm chứng

1. **15 native libraries**: mọi thư viện SDK là ELF x86-64; ldd không thiếu dependency trên Ubuntu 24.04 WSL; CMS/Alarm load được và có các export Init/Fini/StartListen/StopListen/GetLastError/SetSDKInitCfg/SetSDKLocalCfg/SetLogToFile. Không gọi Init hoặc liên hệ thiết bị khi kiểm dependency. Chỉ đóng gói thư viện .so và HCAapSDKCom, loại database/log phát sinh trong SDK thử. Nguồn SDK hiện có là QuickNV.HikvisionISUPSDK.Native 1.0.3 trong workspace; không suy đoán phiên bản firmware/SDK từ phiên bản wrapper. Báo cáo `artifacts/linux-production/native-current.json`.
2. **170 kiểm tra Linux** đạt, gồm ABI/callback, named pipe CurrentUserOnly, nonce, lease và kho khóa mã hóa dùng chung; **7 kiểm tra startup** đạt, không kết nối database nghiệp vụ.
3. **14 kiểm tra gói triển khai** trên distro WSL Ubuntu-24.04 đạt: install/unit, publish lần đầu không start, import giữ đường dẫn/không overwrite tệp khác, không echo mật khẩu khi cấu hình, DPAPI tổng hợp chuyển sang Linux hrm thành công, master key nguồn giữ nguyên, key files được mã hóa, SDK root-owned chỉ đọc, quyền thư mục dùng chung, host Production chạy dưới hrm, cập nhật độc lập giữ dữ liệu/config, Nginx TLS và hai app cuối kiểm thử đều dừng. Báo cáo `artifacts/linux-production/prepared-vps-checks.json`.

Host thử dùng SQL endpoint không tồn tại và dữ liệu/khóa giả; HTTP 503 kèm thông báo HRM_DB khi thử trang nghiệp vụ là hành vi chặn sẵn có, được xác nhận đúng. Không tạo/restore HRM_DB thử. Đây không phải kiểm đăng nhập/nghiệp vụ trên bản restore VPS. Cần đối chiếu 92 migration nguồn, quyền SQL hrm_app, khóa/tệp thật và các trang có dữ liệu sau khi cấu hình máy đích; startup không migrate/seed/grant.

## Giữ tác vụ nền tắt

Thêm lựa chọn `BackgroundJobs:Enabled` cho Web, mặc định true để giữ hành vi khi không cấu hình. Mẫu VPS đặt false và chặn cả 8 nhóm hosted writer (batch sinh trắc, tự bắt đầu công việc, chốt công, trạng thái hợp đồng, notification, browser push, recurring, reminders). Giữ ApprovalWorkflow. Worker không sửa mã; mẫu LinuxProductionEnabled/BiometricsEnabled false và chưa start/enable unit. IPC giữ nguyên cơ chế, cùng UID/TMPDIR/key ring, PrivateTmp=false.

Công cụ export/import chỉ được chuẩn bị, chưa chạy với dữ liệu/khóa thật. Export tổng hợp chỉ dùng key ring giả riêng, không chạm kho khóa Windows thực. Không dừng hoặc thay hệ thống Windows, không chạy migration, không thay cấu hình máy chấm công. Mật khẩu SQL/PFX nhập kín trên máy đích; không shell-source file env systemd.

## Trước khi vận hành

Thực hiện từng bước trong [DEPLOY_VPS_NHATTANGROUP.md](DEPLOY_VPS_NHATTANGROUP.md). Kiểm lại SDK bằng user hrm trên VPS thực tế; WSL dùng cùng distro nhưng không xác nhận thư viện đã cài của VPS. SDK đi kèm libssl/libcrypto tên 1.0.0; kiểm load không chứng nhận tình trạng cập nhật bảo mật của SDK nhà cung cấp. Dữ liệu Windows còn thay đổi sau restore SQL: archive tệp là snapshot trực tiếp, cần đối chiếu SQL/tệp/spool cuối cùng khi xác nhận chuyển thật. Chưa bật background jobs hoặc nhận thiết bị chỉ vì Web đã khởi động.
