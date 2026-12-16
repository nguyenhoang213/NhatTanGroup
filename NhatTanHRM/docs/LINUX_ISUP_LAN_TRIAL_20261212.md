# Worker Linux nhận thiết bị trong LAN — 12/12/2026

## Cấu hình đang chạy

- Web Development vẫn chỉ nghe `127.0.0.1:5086`.
- Worker Linux x64 Development nghe CMS TCP/UDP `172.26.43.235:17660` và Alarm MQTT/TCP `172.26.43.235:17661` trong WSL.
- Windows chuyển tiếp **TCP** `192.168.1.184:17660` và `:17661` tới hai cổng tương ứng của WSL. Firewall riêng `NhatTanHRM.LinuxIsupLanTrial` chỉ nhận tại IP LAN này, remote `LocalSubnet`. Không cấu hình NAT trên router hoặc mở ra Internet.
- `LinuxDeviceTrial=true`, `LinuxSdkTrial=false`; chỉ cho phép `MCCNH` và `MCCTEST`. Tắt cả hai kênh sinh trắc học. Máy ngoài danh sách bị từ chối trong callback và hàng đợi lưu chấm công.
- `LinuxDeviceTrial` chỉ chấp nhận Linux/Development, IP RFC1918 cụ thể, danh sách thiết bị không trống, cổng riêng và tắt sinh trắc học. Hành vi mặc định của Worker Windows/Production được giữ.

## Khóa thiết bị

Khóa cũ được Windows DPAPI bảo vệ nên Linux không đọc trực tiếp được. Công cụ `IsupKeyExport` chỉ SELECT cấu hình của các Device ID được chỉ định, giải mã dưới tài khoản Windows hiện hành, rồi `store_isup_device_secret.py` chuyển dữ liệu qua stdin vào `/opt/quanlynhansu-test/system/isup-device-settings.json` (0600).

Không ghi mật khẩu vào repo/log/tham số lệnh và không thay `IsupKeyCiphertext` trong HRM_DB. Worker ưu tiên giải mã ciphertext hiện tại; chỉ dùng khóa chuyển riêng trong chế độ Linux LAN và khi ciphertext nguồn còn khớp chính xác. Thiết bị bị vô hiệu hóa không dùng được fallback; nếu ciphertext thay đổi thì khóa chuyển cũ không được dùng tiếp.

Lần kiểm tra ban đầu: MCCTEST có bản ghi đang hoạt động và đã chuyển được khóa. MCCNH chưa có đúng Device ID trong HRM_DB; cần khai báo trên web với chi nhánh và Encryption Password trước khi đăng ký. Khóa mới tạo trên web Linux được giải mã trực tiếp bằng kho khóa Linux hiện hành.

## Thông số trên máy

- ISUP/EHome 5.0.
- Server Address: `192.168.1.184`.
- Server Port: `17660`.
- Device ID: `MCCNH` (máy mặt) hoặc `MCCTEST` (máy vân tay).
- Encryption Password: khớp khóa cấu hình cho đúng thiết bị trên web. MCCTEST giữ nguyên khóa đang sử dụng.
- Alarm MQTT/TCP `17661` được trả trong ServerInfo; không dùng cổng web 5086 làm cổng EHome.

## Bằng chứng và giới hạn

- 141 kiểm tra Linux qua, gồm kích thước/offset theo header Linux, callback từ luồng C++ vào bộ xử lý CMS/Alarm thật, buffer thiếu, allowlist, bảo vệ khóa và bộ lọc lưu sự kiện. Helper tại `tools/linux-system/native-abi`; không có activation/manifest/receipt mới.
- 321 kiểm tra sinh trắc học Windows và bộ kiểm tra Attendance offline qua; không chạy fixture ghi HRM_DB hoặc Worker Production.
- CMS/Alarm khởi tạo và lắng nghe thành công; cả hai cổng TCP LAN kết nối được qua Windows.
- Chỉ khi log có xác thực, session key và trạng thái Online của máy thật mới kết luận đăng ký thành công. Kết nối TCP rỗng có thể tạo log lỗi giao thức native; launcher đã chuyển sang kiểm tra bảng socket để không tạo các kết nối rỗng lặp lại.

IP Windows/WSL có thể đổi sau khởi động lại. Đối chiếu lại hai IP trước khi chạy công cụ mạng; không tự chuyển sang Listen All. `Open-LinuxIsupLan.ps1` cần Windows administrator và không ghi đè mapping của dịch vụ khác.
