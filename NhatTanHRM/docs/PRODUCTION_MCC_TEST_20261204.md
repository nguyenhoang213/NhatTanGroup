# Chạy HRM_DB để test thêm máy chấm công — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Người dùng đã xác nhận phát hành thật sau backup, sau đó thu hẹp mục đích sử dụng sang kiểm thử MCC. Không bật chức năng Workflow.

- Bản binary Phase9 cũ được thử trước nhưng GET `/Attendance/Device` trả 200 trong khi form/ISUP fields/nút Lưu bị ẩn bởi TagHelper cũ. Đã chuyển sang package đã sửa, không mở ngoại lệ Development hoặc sửa hash journal.
- Package production `C:\Users\hoang\AppData\Local\NhatTanHRM\Releases\2026.12.04.1`, version `2026.12.04.1`, AssemblyHash `79D25F5D85FF47878CC68EAC634A6A541A88ABEA0DF5B122642D2AAE219E7032`; immutable bytes khớp package nghiệm thu. Khóa production riêng ngoài Git; machine trust anchor cố định, không dùng khóa test.
- Preflight và xác thực SuperAdmin từ cấu hình bí mật thành công. Backup **#1141**, restore thực/CHECKDB tới `HRM_AuthorizationV2Test_20261204_6a6feed8` trước thay đổi. Backup/copy và kiểm hash 13 tệp runtime, giữ nguyên nguồn cũ.
- Đã áp dụng đúng hai migration đã được phê duyệt bằng release coordinator và ghi receipt nối tiếp; không chạy cleanup/backfill hoặc sửa journal cũ. Các flag SchemaReady và Enabled của Workflow vẫn false để chỉ test MCC.
- Website Production PID lúc bàn giao **10044**, cổng HTTPS **7189**, HTTP **5057**, dùng **HRM_DB**. Worker cũ PID parent **21668** vẫn tồn tại; không sửa, dừng hay khởi động Worker.
- Đăng nhập thật và GET `/Attendance/Device`: HTTP **200**, có Name/IsupDeviceId/IsupKey/BranchId, antiforgery và nút Lưu. Không tạo máy giả trên HRM_DB. Người dùng thực hiện thao tác thêm máy thật để test.

Mở **https://localhost:7189/Attendance/Device**. Tài khoản đăng nhập hiện có; ISUP Device ID/key phải trùng Platform Access trên máy, chọn đúng chi nhánh và Đang sử dụng. Profile Development trong source vẫn không được nối HRM_DB; dùng website package đang chạy để test.

Bằng chứng local: `artifacts/software-release/production/mcc-form-acceptance.json`, `mcc-web.json`, `locations.json`; receipt/backup/status/logs và runtime backup trong thư mục Ops được ghi ở `locations.json`. Không lưu password/private key vào tài liệu hoặc Git.
