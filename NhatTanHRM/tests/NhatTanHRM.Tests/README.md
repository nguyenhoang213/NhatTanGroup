# NhatTanHRM.Tests

Project kiểm thử duy nhất của NhatTanHRM, dùng .NET 10 và bộ kiểm thử console hiện có. Không tạo thêm project theo module. NhatTanHRM và ISUP Worker chỉ được tham chiếu để kiểm thử; runner không khởi động Program của hai ứng dụng.

Từ thư mục kho mã:

```powershell
dotnet build NhatTanHRM.slnx -c Debug
dotnet run --project tests/NhatTanHRM.Tests -c Debug --no-build -- --all
dotnet build NhatTanHRM.slnx -c Release
dotnet run --project tests/NhatTanHRM.Tests -c Release --no-build -- --all
dotnet run --project tests/NhatTanHRM.Tests -- --list
dotnet run --project tests/NhatTanHRM.Tests -- --suite attendance
dotnet run --project tests/NhatTanHRM.Tests -- --suite authorization --shift-copy-checks
```

Đây là các chương trình console đã được gộp, chưa chuyển sang xUnit/MSTest/NUnit. Dùng lệnh `dotnet run` ở trên để thực thi assertions; `dotnet test` không chạy các ca console này. Runner trả exit code khác 0 nếu có nhóm thất bại, tiếp tục các nhóm còn lại và in rõ PASS/FAIL/SKIP. Không truyền tham số cũng chạy như `--all`. Mỗi nhóm được chạy trong tiến trình riêng để tránh dùng chung static state, biến môi trường và tuổi thọ fixture. Có thể chạy qua DLL hoặc apphost.

| Thư mục | `--suite` | Nội dung |
| --- | --- | --- |
| AuthorizationV2 | authorization | Quyền, scope, bảo mật và hồi quy các endpoint nghiệp vụ |
| Attendance | attendance | Chấm công, khóa công, đối soát và SDK giả |
| Biometric | biometric | Sinh trắc học với transport, thiết bị và dữ liệu giả |
| Payroll | payroll | Công thức, thiết lập lương, phiếu lương PDF |
| Scheduling | scheduling | Lịch và phạm vi phân quyền |
| Workspace | workspace | Không gian làm việc, công việc, báo cáo và JavaScript |
| WorkRequestNotification | notifications | Đơn từ và thông báo |
| F5Startup | startup | Quy tắc startup, không kết nối SQL |
| Login | login | Identity giả và tùy chọn ghi nhớ đăng nhập |
| IsupHistory | history | Phân tích lịch sử chấm công offline |
| AdministrativeAddress | address | Danh mục, chuyển đổi địa chỉ; giữ cờ SQL/HTTP riêng |
| EmployeeRelative | relatives | Validation người thân; giữ chế độ preview RAM `--serve` |
| ApprovalWorkflow | approval | Nghiệm thu SQL/HTTP theo fixture hiện có |
| WorkAcceptance | work-acceptance | Nghiệm thu công việc SQL/browser theo fixture hiện có |
| Linux | linux | Native SDK, ABI, named pipe, lease và probe hệ điều hành |
| PortableKeys | portable-keys | Fixture khóa Windows DPAPI tổng hợp, nhận một đường dẫn mới |
| Shared | — | BusinessHost, BusinessFixture, IntegrationDatabase, SQL guard và fixture scope V2 |

`--all` chạy 12 nhóm offline cùng `http` và `schedule-http` dùng MVC/Razor/Identity thật với dữ liệu EF InMemory. Hai chế độ HTTP nằm trong AuthorizationV2. Không cấp quyền hoặc tạo dữ liệu trên HRM_DB để làm kiểm thử đạt. `LIMITED` của HTTP là giới hạn provider đã có trong bộ cũ, không được tính là PASS cho nghiệp vụ tương ứng.

Các cờ cũ giữ nguyên sau `--suite NAME`: ví dụ `--suite workspace --read-only-work-analytics`. Các ca SQL, các trang browser cần host có sẵn, Linux/native và fixture chuyển khóa vẫn giữ toàn bộ mã nhưng cần môi trường riêng. `--all` in điều kiện và bỏ qua bốn nhóm có fixture bên ngoài. Chỉ chạy fixture SQL khi có chỉ đạo cho phép riêng; không tạo/phục hồi database, không dùng HRM_DB làm fixture, không chạy lại công cụ activation/cleanup/backfill lịch sử.

Các script browser nằm trong thư mục module. Mười script `Workspace/browser-*.py` (trừ `browser-ui-standardization.py`) chạy với HTML/fetch giả, không cần host. Ví dụ:

```powershell
$env:PYTHONPATH = (Resolve-Path artifacts/tools/python-playwright).Path
# Nếu bản Playwright cục bộ thiếu Node, đặt PLAYWRIGHT_NODEJS_PATH tới node.exe có sẵn.
python tests/NhatTanHRM.Tests/Workspace/browser-task-workflow.py
```

`browser-ui-standardization.py`, các script mobile và WorkAcceptance cần host/session tương ứng, không tự động chạy với host thật. Script tổng hợp tại `tools/architecture-simplification/Invoke-OfflineChecks.ps1` dùng project chung. Linux chỉ publish một lần bằng `deployment/ubuntu/Publish-OfflineChecks.ps1`; chọn nhóm khi chạy `deployment/ubuntu/run-offline-tests.py`.

Dự án NhatTanWebsite độc lập chỉ dùng `NhatTanWebsite/tests/NhatTanWebsite.Tests.csproj`; không thêm tham chiếu giữa hai ứng dụng.
