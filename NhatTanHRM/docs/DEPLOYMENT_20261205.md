# Triển khai ngày 05/12/2026

Đã chuyển website sang Publish thông thường theo yêu cầu người dùng. Không tạo backup, database mới, commit hoặc push. Không sửa, dừng hay khởi động ISUP Worker; lúc kiểm kê ban đầu không có tiến trình Worker đang chạy. Giữ nguyên runtime Worker tại artifacts/isup-worker-local, bin/obj dự án Worker, SDK và IsupKeys.

- Production: `%LOCALAPPDATA%\NhatTanHRM\Production`; Kestrel HTTPS 7189/HTTP 5057. Đã restart thành công, PID cuối 27672; login HTTPS 200, stderr rỗng tại thời điểm kiểm tra.
- Launcher hiện hành: tools/Start-Website.ps1. Cấu hình môi trường riêng tại ProductionHost/host-environment.json; bỏ ApprovalWorkflow__SchemaReady, giữ cả bốn ApprovalWorkflow.Enabled=false và cấu hình host hiện có.
- Di chuyển 13 tệp runtime từ package đang dùng sang Production, giữ đường dẫn tương đối của hợp đồng, ảnh, tài liệu và Web Push. Đối chiếu trực tiếp nội dung các tệp trùng trước khi bỏ package cũ; không tạo bản sao lưu mới.
- Xóa hai package 2026.12.04.1/2, ba package rehearsal, các candidate/publish thử, .build/build-output/test-output, bin/obj cũ, 12.046 binary artifacts, 53 root bin/obj artifacts và 15 script release cũ. Xóa ReleaseTools/ReleaseTrust/ReleaseKeys đã nghỉ dùng. Giữ tài liệu/log lịch sử và dữ liệu đính kèm; fixture uploads nằm trong obj được chuyển ra artifacts/retained-runtime-files trước khi dọn obj.
- EF đã áp đủ 9 migration Workspace đến 20261205072202_AddWorkspaceReports. HRM_DB có 67 dòng history, không còn pending. Giữ migration lịch sử không có file trong checkout. Không chạy activation, seeder hoặc backfill.
- Catalog tăng từ 148 lên 174 quyền. Defaults 40, role grants 285, user overrides 74 và AuthV2 audit 14 không đổi. WorkTasks 5, WorkTaskHistories 19 không đổi. Giữ trigger bảo vệ SuperAdmin và lịch sử audit; chúng không còn là điều kiện phát hành/startup.

Kiểm tra: build solution Release và website Debug đều 0 lỗi/0 cảnh báo build; 2.084 kiểm tra offline Workspace/Authorization/Scheduling/Attendance/Notification/Startup đạt. Production và Development đều qua đăng nhập bằng credential hiện có, GET các trang tổng quan, nhân viên, danh mục, hợp đồng, tài khoản, Authorization V2, hộp duyệt; đăng xuất/anonymous boundary và CSRF. Không gửi POST thay đổi dữ liệu nghiệp vụ.

Profile F5 https đã chạy thực tế trên localhost7190/5058 với Development/HRM_DB, không đăng ký Worker Production; đã dừng phiên thử để trả cổng cho Visual Studio. Chỉ giữ build Debug hiện tại và publish Production mới, cùng runtime Worker được bảo vệ.

Giới hạn nghiệm thu: credential sẵn có là SuperAdmin không liên kết nhân viên; WorkManagement/MyWork/WorkReports/Workspaces.Create từ chối đúng quy tắc. Chưa nghiệm thu thao tác Workspace bằng tài khoản nhân viên trên HRM_DB; không tự cấp quyền, liên kết tài khoản hoặc tạo dữ liệu để vượt giới hạn này. Bộ hồi quy Workspace offline đạt 1.779 checks; không gọi kết quả đó là nghiệm thu thao tác trực tiếp trên database thật.

Quy trình tiếp theo: viết code → build → Update-Database khi cần → F5. Triển khai bằng dotnet publish; xem DEVELOPMENT_WORKFLOW.md và SOFTWARE_RELEASE_RUNBOOK.md.
