# Nghiệm thu Công việc trên SQL Server

**Lưu ý hiện hành 14/12/2026:** các mô tả cấp phép/tạo database bên dưới là lịch sử ngày 05/12, không phải quyền chạy lại. Theo AGENTS.md hiện hành, không dùng `--prepare`, tạo/phục hồi database hoặc chạy migration trong đợt gộp project. Bộ này được giữ để bảo toàn kiểm thử hồi quy SQL; chỉ chạy trên fixture phù hợp khi có chỉ đạo riêng. Điểm vào mới: `dotnet run --project tests/NhatTanHRM.Tests -- --suite work-acceptance`.

Host test chạy MVC, Identity cookie, Authorization V2, CSRF, transaction và Razor thật; không chạy Program/Worker Production. Dữ liệu hoàn toàn tổng hợp. Chỉ chấp nhận database có tên test theo guard hiện hữu, không nhận HRM_DB.

Người dùng đã cho phép database test riêng trong yêu cầu nghiệm thu ngày 05/12/2026. Lệnh dưới đây **tạo database mới** trên SQL Server localhost, không sao chép hoặc restore Production:

```powershell
$env:PYTHONPATH=(Resolve-Path artifacts/tools/python-playwright).Path
$env:PYTHONIOENCODING='utf-8'
dotnet run --project tests/NhatTanHRM.Tests -c Release -- --suite work-acceptance --prepare
```

Cần .NET 10, SQL Server localhost với Windows authentication được phép tạo DB, Microsoft Edge và Playwright Python. Thư mục `artifacts/tools/python-playwright` là thư viện Playwright cục bộ đã dùng trong lần nghiệm thu này; nếu dùng cài đặt Python khác, trỏ PYTHONPATH tương ứng.

Database mới dùng `EnsureCreated` từ model EF hiện tại. Không chạy lại các migration lịch sử có cơ chế activation/cleanup đã nghỉ dùng. Vì vậy phép thử này xác minh nghiệp vụ SQL hiện hành, không chứng minh khả năng dựng database mới bằng toàn bộ chuỗi migration lịch sử. HRM_DB chỉ được đọc migration history/pending/model compatibility, không bị ghi fixture hoặc cập nhật schema.

Chạy lại trên đúng database đã tạo:

```powershell
$env:QUANLYNHANSU_INTEGRATION_CONNECTION=Get-Content artifacts/work-acceptance/connection.local.txt -Raw
dotnet run --project tests/NhatTanHRM.Tests -c Release -- --suite work-acceptance
# Chỉ chạy lại các luồng giao diện vừa sửa:
dotnet run --project tests/NhatTanHRM.Tests -c Release -- --suite work-acceptance --browser-only
# Chỉ kiểm tra modal Cài đặt (không chạy lại suite Công việc):
dotnet run --project tests/NhatTanHRM.Tests -c Release -- --suite work-acceptance --settings-only
```

Kết quả tại `artifacts/work-acceptance`: `results.json` (SQL/HTTP), `migration-status.json`, `browser-final.json`, ảnh desktop/mobile. Mật khẩu fixture ngẫu nhiên chỉ truyền trong môi trường tiến trình, không ghi log. Database test được giữ để đối chiếu; không dùng cho vận hành.

Rollback được thử bằng interceptor chỉ đăng ký trong test host: xác nhận công việc con đã được ghi trong cùng transaction, sau đó gây SQL error 51991 tại audit chuyển đổi. Kiểm tra checklist, RowVersion, công việc con và audit sau rollback, rồi retry cùng request. Không đặt trigger hoặc fault injection trong runtime ứng dụng.
