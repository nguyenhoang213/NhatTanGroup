# Production 2026.12.04.2 — triển khai sửa lỗi cấu hình workflow

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Đã triển khai theo yêu cầu “bạn đẩy luôn giúp tôi đi”, hoàn thành trước yêu cầu thay đổi chế độ Development tiếp theo. Trạng thái cuối Healthy, operation `824f0369-cdc5-423f-ae4d-33762b4344bc`; AppliedAt 23:40:34 ngày 04/12/2026 giờ Việt Nam, health lúc 23:43:06. Website PID 7480, ISUP Worker PID 34848 giữ nguyên.

- Package: `C:\Users\hoang\AppData\Local\NhatTanHRM\Releases\2026.12.04.2`.
- PackageHash: `5E48A34A18A074F0FBAD2F4A5A07B38576A1E8D625BD7F93589DD6BF3668376E`.
- AssemblyHash: `41BAB0BC3EF3A2733EA5F69FBE72D94C1C5337DDA96A97E153F266956673391C`.
- SourceHash: `008254B809075484C53A97B6490A384588FBC5689BB2F0BF3FC65AB7AEC4FC69`.
- Commit metadata: `6c0026356e9e340123a53a811e11f1314d9171ce+dirty`. Không commit/push thay người dùng. Mã Development thay đổi sau lần phát hành này chưa được triển khai vào package production.
- Bản cập nhật binary-only: 0 migrations, history vẫn 58, SchemaHash giữ `70EFD837143663C1E12B908E4E898C203063E9A789E313ED1F4F89C1F08B1DDB`.
- Nghiệm thu đúng package: 19 kiểm tra trên bản sao riêng, hai lần startup/login, lưu và mở lại reviewer/type, Enter không reset. Smoke production: 37 kiểm tra, không POST workflow hoặc tạo đơn giả. Source regression trước đó: 280 workflow, 29 browser.
- Cửa sổ từ bắt đầu dừng website đến login HTTP 200: 14,476 giây, đo loopback. Giữ hosting Kestrel/Windows identity, cổng 7189/5057 và kho DPAPI; không tác động Worker 7660/7661.
- 13 file runtime được backup/copy và đối chiếu SHA256. Ba bảng ApprovalWorkflows, ApprovalWorkflowStep, ApprovalWorkflowApprover giữ nguyên hash so với bản restore của backup ngay trước triển khai.
- SQL backup set 1144: `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\HRM_DB_before_AuthorizationV2Cleanup_20261204T164032Z_e5fff3503ced498287cd66a9c3c766ee.bak`. Restore-test vào `HRM_AuthorizationV2Test_20261204_bb9f27e9`. Tên helper có Cleanup, không chạy lại cleanup. Không restore đè HRM_DB.
- SchemaReady=true; Enabled cả bốn vẫn false. Không đổi reviewer/quyền.

Ops/receipt/plan/backup file/launcher: `C:\Users\hoang\AppData\Local\NhatTanHRM\ProductionOps\2026.12.04.1\release-2026.12.04.2`. File Start-Website.ps1 tại đây dùng package mới và cấu hình host ngoài package. Bằng chứng mới: artifacts/software-release/production/release2-locations.json cùng các release2-*.txt. Rehearsal cuối và log nội bộ ở đường dẫn trong rehearsal-path.txt thuộc ops; các lượt thử công cụ trung gian không được cộng vào số PASS cuối.
