# Gộp project kiểm thử — 14/12/2026

Solution `NhatTanHRM.slnx` có đúng ba project: `NhatTanHRM`, `NhatTanHRM.ISUP.Worker`, `tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj`. Mã ứng dụng, ISUP Worker và database không thay đổi trong việc gộp này.

Đã chuyển đủ 147 file từ 15 project kiểm thử trong `tests`, fixture scope dùng chung và project phụ trợ `PortableKeyFixture` dưới `tools`. Giữ các ca kiểm thử C#, browser Python và các chế độ chạy chuyên biệt. Các project cũ được xóa sau khi build và hồi quy thành công; dọn 41 thư mục project/output cũ cùng các thư mục project lịch sử rỗng. Output Debug/Release mới dùng để kiểm tra vẫn là đầu ra build có thể tái tạo.

Namespace tách theo nhóm để tránh trùng `MemoryStore`, helper và entry point. Nhóm duyệt dùng namespace `NhatTanHRM.Tests.Approvals` để tránh trùng entity `ApprovalWorkflow`. Mỗi entry point cũ chuyển thành `Suite.RunAsync`; runner duy nhất chọn nhóm và chạy từng nhóm trong tiến trình riêng. Bốn fixture SQL/HTTP cùng fixture scope V2 chỉ được biên dịch một lần trong `Shared`, không còn liên kết file xuyên project. Giữ bộ kiểm thử console hiện có, không thêm framework kiểm thử.

Dependency là hợp các dependency cũ: .NET 10, `Microsoft.AspNetCore.App`, tham chiếu ứng dụng/Worker và EF InMemory `10.0.16`, cùng phiên bản EF của ứng dụng. Không có ProjectReference đến project kiểm thử cũ. Đã cập nhật solution, lệnh trong tài liệu, script browser, publish/run kiểm thử Linux, probe systemd, tiến trình con kiểm lease và fixture chuyển khóa. `browser-performance.py` đã cập nhật đường dẫn gốc do tăng một cấp thư mục.

Rà fixture HTTP phát hiện thiếu đăng ký `AttendancePunchEditor` và kho tài liệu chịu cấu hình bên ngoài từ host mặc định. Bộ cũ tái hiện lỗi upload/đọc bản ghi chưa tạo. Chỉ sửa fixture: đăng ký service, buộc `Documents:StoragePath` vào thư mục tổng hợp riêng và kiểm đích redirect upload để không tính AccessDenied là lưu thành công.

Kết quả:

| Kiểm tra | Kết quả |
| --- | --- |
| Build solution Debug và Release | Đạt, 0 lỗi, 0 warning |
| Hồi quy console/MVC RAM Debug | 14 nhóm đạt, 0 nhóm lỗi |
| Hồi quy console/MVC RAM Release | 14 nhóm đạt, 0 nhóm lỗi |
| HTTP toàn hệ thống trong mỗi cấu hình | 832 đạt, 0 lỗi; 2 ca giới hạn EF InMemory |
| Browser Workspace offline | 10/10 script đạt |
| Fixture DPAPI Windows tổng hợp | Đạt khi chạy bằng Windows identity ngoài sandbox; sandbox chặn API DPAPI |
| Cú pháp Python và script PowerShell đã sửa | Đạt |
| Fixture SQL, browser cần SQL/session, Linux/native/systemd | Giữ mã và biên dịch; không chạy trong đợt này |

Hai giới hạn InMemory là trang chấm công cá nhân và tạo công việc cá nhân cần thao tác provider quan hệ; không tính chúng là PASS nghiệp vụ. Không tạo database để vượt các giới hạn này. Các mode SQL/native cần chỉ đạo và môi trường tương ứng; không chạy Worker Production hoặc thiết bị để kiểm chứng việc gộp project.

Log, danh sách file chuyển và danh sách output đã dọn ở `artifacts/test-consolidation/` (đầu ra cục bộ, không commit). Hướng dẫn dùng runner và module tại [README kiểm thử](../tests/NhatTanHRM.Tests/README.md). NhatTanWebsite giữ project duy nhất đã có `NhatTanWebsite/tests/NhatTanWebsite.Tests.csproj`; quy tắc không tạo thêm project kiểm thử theo module được ghi trong AGENTS.md của cả hai dự án.
