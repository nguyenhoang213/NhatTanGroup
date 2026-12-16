> Cập nhật 05/12/2026: đã triển khai Production bằng Publish thông thường và áp đủ 9 migration Workspace. Các mục chờ xác nhận/backup/giữ package dưới đây là kế hoạch lịch sử đã được chỉ đạo mới thay thế. Kết quả hiện hành: [DEPLOYMENT_20261205.md](DEPLOYMENT_20261205.md).

# Bàn giao tái cấu trúc kiến trúc — 05/12/2026

## Trạng thái và giới hạn

Đã hoàn tất mã nguồn theo yêu cầu bỏ release gate và kích hoạt từng Phase. Chưa thay đổi HRM_DB, chưa sao lưu, áp migration, gỡ trigger, cấp quyền, triển khai hoặc khởi động Production. Không commit/push. Không sửa ISUP Worker.

Nguồn hướng dẫn hiện hành: [báo cáo và phương án chuyển đổi](ARCHITECTURE_SIMPLIFICATION.md), [danh sách file loại bỏ/chuyển vị trí](ARCHITECTURE_REMOVED_FILES.md), [Development](DEVELOPMENT_WORKFLOW.md), [Production](SOFTWARE_RELEASE_RUNBOOK.md). Các tài liệu Phase cũ có nhãn lịch sử; không khôi phục chữ ký, hash release, receipt/journal admission hoặc readiness thủ công.

## Hành vi hiện tại

- Khởi động chỉ kiểm tra kết nối và pending migration bằng EF Core; không tự migrate, seed hoặc đồng bộ quyền. MVC trả thông báo 503 rõ ràng khi database chưa sẵn sàng; cập nhật database rồi khởi động lại.
- Workspace Phase 1–8 hoạt động sau migration và khi người dùng có quyền phù hợp. Authorization V2, endpoint mapping, quyền/scope/ownership, CSRF, concurrency và audit được giữ lại.
- Giữ ApprovalWorkflow.Enabled và đường xử lý dữ liệu cũ/mới. Giữ cấu hình Worker cần thiết; Development không chạy Worker định kỳ, nhắc hạn hoặc publisher. Không thay thế bằng framework kích hoạt mới.
- Giữ nguyên migration lịch sử, entity/mapping lưu trữ và dữ liệu audit/phát hành cũ. Không có migration mới do tái cấu trúc; model/snapshot khớp.

## Kiểm chứng

Build toàn solution và Release: 0 lỗi, 0 cảnh báo. Offline: Workspace 1779, Authorization 130, Scheduling 83, Attendance 51, Notification 34, Startup 7; tổng 2084 PASS. Browser: 8 fixture, 96 PASS bằng JavaScript thật và HTML giả lập, chặn network. Các fixture SQL/HTTP nghiệp vụ được bảo toàn và build, chưa chạy. Chưa nghiệm thu Razor/SQL transaction/concurrency/quyền HTTP thực tế, live push hoặc phục hồi backup.

Artifacts nằm tại artifacts/architecture-simplification. Chạy lại kiểm thử bằng tools/architecture-simplification/Invoke-OfflineChecks.ps1 và check_browser.py. Không khởi động fixture có ghi dữ liệu lên HRM_DB.

## Database và bước tiếp theo cần xác nhận

Preflight chỉ đọc ngày 05/12/2026: HRM_DB có 58 hàng lịch sử, 9 migration Workspace còn thiếu, catalog có 148 quyền và chưa có quyền 149–174. Có một migration lịch sử trong DB không có trong checkout: 20261130014814_AddWorkPolicies; bảo toàn hàng lịch sử này. Danh sách 9 migration và kết quả kiểm tra dữ liệu nằm trong báo cáo chuyển đổi.

Production cài đặt 2026.12.04.2 còn kiểm tra schema/catalog theo release cũ, không tương thích với việc chỉ nâng schema rồi giữ binary cũ. Cần bảo trì phối hợp: publish bản mới → dừng website/Development phù hợp → sao lưu HRM_DB → VERIFYONLY → kiểm tra lại preflight → EF update tới 20261205072202_AddWorkspaceReports → chuyển website sang mã mới → khởi động và smoke test. Giữ secret, dữ liệu/file và cấu hình nghiệp vụ; không sửa/dừng ISUP Worker. Không cấp hàng loạt quyền mới.

tools/database/Backup-HrmDb.sql chỉ là phương án chưa chạy. VERIFYONLY không phải phục hồi kiểm thử; không tạo database phục hồi theo yêu cầu. Không cần gỡ trigger để chạy bản mới. Không rollback mù bằng Down, binary cũ hoặc restore đè dữ liệu phát sinh.

**Dừng chờ người dùng xác nhận phương án cập nhật đồng thời trước mọi thay đổi HRM_DB hoặc Production.**

