# Quy tắc phát triển NhatTanHRM

## Bố trí kho mã

- `Directory.Build.props` đặt đầu ra mặc định dưới `artifacts/build/bin/<project>/<configuration>/` và `artifacts/build/obj/`. Có thể chọn thư mục khác bằng `--artifacts-path`; giữ đầu ra trong artifacts.

- Mã Web ở `src/NhatTanHRM.Web/`, giữ project `NhatTanHRM.csproj`, namespace/AssemblyName `NhatTanHRM` và DLL `NhatTanHRM.dll`. Worker ở `src/NhatTanHRM.ISUP.Worker/`, giữ nguyên tên project, namespace, DLL và định danh ứng dụng. Không tách thêm project.
- `tests/` chứa kiểm thử, `docs/` chứa tài liệu, `tools/` chứa tiện ích nghiệp vụ, `scripts/` chứa script chạy, `deployment/ubuntu/` chứa cấu hình và công cụ triển khai. Kết quả build/publish ở `artifacts/`, nhật ký cục bộ ở `logs/`; cả hai được bỏ qua Git.
- Các đường dẫn Controllers, Views, Models, Data, Services, wwwroot bên dưới là tương đối với `src/NhatTanHRM.Web/`. Giữ nguyên App_Data, PrivateUploads, wwwroot/uploads, SDK/native DLL và cấu hình bí mật cục bộ. SDK Hikvision được nạp native qua Isup:SdkPath, không phải gói NuGet.
- Đường dẫn dữ liệu ngoài kho mã, key ring, tên service và thư mục Production/VPS Ubuntu không thay đổi theo vị trí mã nguồn. Không dừng dịch vụ, tự triển khai VPS, commit hoặc push nếu chưa được yêu cầu. Kiểm tra Git status và bảo toàn thay đổi đang làm trước khi sửa.

## Cấu trúc project kiểm thử

- Solution chỉ gồm `NhatTanHRM`, `NhatTanHRM.ISUP.Worker` và `tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj`. Toàn bộ kiểm thử dùng một project; chia nhóm bằng thư mục nghiệp vụ, dùng chung fixture trong `Shared/`. Không tạo project Test theo từng module.
- Chạy hồi quy offline/RAM bằng `dotnet run --project tests/NhatTanHRM.Tests -- --all`; xem nhóm và điều kiện fixture bằng `--list`. Giữ các bộ SQL/browser/Linux có điều kiện; không tự chạy fixture ghi database hoặc Worker Production. Hướng dẫn tại `tests/NhatTanHRM.Tests/README.md`.
- Đối với dự án NhatTanWebsite mới, chỉ dùng một project `NhatTanWebsite.Tests` cho toàn bộ kiểm thử, chia thư mục theo module; không tạo thêm project Test riêng.

## Kiến trúc hiện hành sau tái cấu trúc 05/12/2026

- Dùng ASP.NET Core MVC/Identity, EF Core và duy nhất HRM_DB cho Development/Production. Quy trình: viết chức năng → build → tạo/cập nhật migration nếu cần → F5 → kiểm tra. Hướng dẫn tại docs/DEVELOPMENT_WORKFLOW.md và docs/SOFTWARE_RELEASE_RUNBOOK.md.
- Không tự bổ sung chữ ký, hash package/assembly/schema, release gate/manifest/receipt, phase readiness hoặc framework xác minh mới. Các cơ chế lịch sử này đã được loại khỏi runtime; không chạy lại công cụ activation/cleanup/backfill cũ.
- Startup chỉ kiểm kết nối và EF pending migrations, không seed/migrate/grant. Authorization V2, endpoint mapping, scope, ownership/privacy, CSRF, RowVersion và audit nghiệp vụ được giữ nguyên. Không sửa migration đã áp hoặc xóa bảng/audit vì không còn dùng.
- Development chỉ chạy localhost và không chạy Worker Production. Giữ ApprovalWorkflow.Enabled vì là lựa chọn nghiệp vụ; không có SchemaReady từng Phase. Không sửa ISUP Worker.
- Bảo toàn dữ liệu HRM_DB và kiểm tương thích mã Production dùng chung. Theo chỉ đạo ngày 05/12/2026, không tự sao lưu database, mã nguồn hoặc Production; không tạo database mới/phục hồi kiểm thử. Đã áp đủ 9 migration Workspace và triển khai bằng Publish thông thường; không giữ build/package cũ, không xóa tệp nghiệp vụ hoặc runtime ISUP Worker.

Áp dụng cho toàn bộ kho mã. Các mô tả bên dưới dựa trên mã nguồn và lịch sử migration trong kho. Ngày 05/12/2026 đã kiểm HRM_DB có 67 migration history, không còn pending và giữ nguyên grants Authorization V2.

## Cấu trúc và khởi động

- Solution `NhatTanHRM.slnx` chứa ứng dụng ASP.NET Core MVC `src/NhatTanHRM.Web/NhatTanHRM.csproj`. Ứng dụng dùng .NET 10, Razor Views, EF Core 10 với SQL Server, ASP.NET Core Identity và ClosedXML để xuất Excel.
- `Controllers/` chứa các MVC controller; `Views/` chứa Razor theo controller và view dùng chung. `Models/` và `Models/ViewModels/` chứa entity, validation và biểu mẫu nghiệp vụ.
- `Data/ApplicationDbContext.cs` quản lý EF, Identity và audit. Authorization V2 quản lý quyền/role/scope bằng service có kiểm SuperAdmin và audit, không seeder lúc startup. `Services/EmployeeChangeFieldMap.cs` định nghĩa trường được phép đề nghị thay đổi. `Migrations/` giữ lịch sử và snapshot; migration nguồn cuối hiện là `20261205072202_AddWorkspaceReports`, đã áp lên HRM_DB ngày 05/12/2026.
- `wwwroot/` chứa JavaScript, CSS, tài nguyên thương hiệu, thư viện và tệp công khai. `PrivateUploads/` chứa tệp hợp đồng phục vụ qua controller. `bin/`, `obj/` và `.vs/` là đầu ra hoặc dữ liệu cục bộ của công cụ.
- `Program.cs` cấu hình `DefaultConnection`, Identity, cookie chuyển về `/Account/Login` hoặc `/Account/AccessDenied`, xác thực trước phân quyền, static assets và route mặc định `Home/Index`. Mật khẩu Identity yêu cầu tối thiểu 8 ký tự, chữ thường, chữ hoa và chữ số. Security stamp được kiểm tra mỗi lần xác thực cookie.
- Khởi động không gọi seeder hoặc cập nhật migration. Giữ chuỗi kết nối thật và thông tin đăng nhập trong nguồn bí mật. Khi chỉ kiểm thử offline, không chạy host hoặc fixture có ghi HRM_DB; không chạy seeder thủ công.

## Chức năng và phân quyền hiện tại

| Chức năng | Vai trò và hành vi |
| --- | --- |
| Đăng nhập, đăng xuất, từ chối truy cập | `AccountController` xử lý đăng nhập Identity, kiểm tra trạng thái hoạt động của tài khoản và đăng xuất qua POST. |
| Tổng quan | `HomeController` yêu cầu đăng nhập. Các bộ đếm trên trang hiện hiển thị giá trị cố định. |
| Quản trị hệ thống | `AdminController` chỉ cho `SuperAdmin`. Hiện có trang quản trị cơ bản. |
| Quản lý tài khoản | `SuperAdmin` và `Admin` xem, tạo, sửa, đổi vai trò hoặc trạng thái và xóa theo kiểm tra phía máy chủ. Giữ các điều kiện bảo vệ tài khoản SuperAdmin và ngăn người dùng tự xóa hoặc tự vô hiệu hóa. Tài khoản thường liên kết với một nhân viên. |
| Nhân viên | `SuperAdmin` và `Admin` có danh sách, tìm theo từ khóa, lọc chi nhánh trên giao diện, xuất Excel theo từ khóa, thêm, sửa, xóa. Biểu mẫu gồm thông tin công việc, hồ sơ cá nhân, địa chỉ, ảnh, học vấn, liên hệ khẩn cấp, ngân hàng và tài liệu. Có controller riêng để quản lý học vấn. |
| Danh mục nhân sự | `SuperAdmin` và `Admin` quản lý chi nhánh, phòng ban, chức vụ và loại hợp đồng, gồm trạng thái hoạt động. |
| Hợp đồng lao động | `SuperAdmin` và `Admin` xem danh sách, lọc, xem chi tiết, tạo, sửa, tải tệp, xóa hoặc hủy theo quy tắc trạng thái trong controller. |
| Hồ sơ cá nhân | `Employee` và `Admin` xem hồ sơ của mình, gửi yêu cầu thay đổi, xem danh sách và chi tiết yêu cầu của mình. Lấy nhân viên từ tài khoản hiện tại. |
| Duyệt thay đổi hồ sơ | Chỉ `Admin` xem và xử lý yêu cầu. Luồng chuyển từ `Pending` sang `Approved` hoặc `Rejected`, lưu người duyệt, thời điểm và ghi chú. Khi duyệt, áp dụng chi tiết thay đổi trong transaction. |
| Chấm công và tiền lương | Hai mục đang hiển thị dưới dạng menu vô hiệu hóa. |

Đặt quyền ở controller hoặc action, đồng bộ quyền hiển thị trên menu và các nút thao tác. Kiểm tra quyền sở hữu bản ghi ở phía máy chủ đối với hồ sơ, chi tiết yêu cầu và các tài nguyên theo nhân viên. Giữ POST và anti-forgery cho thao tác thay đổi dữ liệu, kể cả form tạo từ JavaScript.

## Cơ sở dữ liệu

`ApplicationDbContext` kế thừa `IdentityDbContext<ApplicationUser>`, có 16 DbSet nghiệp vụ cùng các bảng Identity.

| Bảng | Dữ liệu và quan hệ chính |
| --- | --- |
| `Employees` | Mã, họ tên, thông tin liên hệ, ngày vào làm, trạng thái. FK chi nhánh, phòng ban, chức vụ đều tùy chọn. |
| `Branches`, `Departments`, `Positions` | Danh mục tổ chức có mã, tên, trạng thái. Mỗi mục có thể có nhiều nhân viên. |
| `AspNetUsers` và các bảng Identity | Người dùng, vai trò, liên kết người dùng–vai trò, claims, login và token. `ApplicationUser.EmployeeID` là FK 1–1 tùy chọn và có chỉ mục duy nhất cho giá trị khác null. |
| `EmployeeProfiles` | Quan hệ 1–1 với nhân viên theo FK duy nhất. Lưu giấy tờ cá nhân, thông tin nhân thân, địa chỉ thường trú/tạm trú và đường dẫn ảnh. |
| `EmployeeEducations`, `EmployeeEmergencyContacts`, `EmployeeBankAccounts`, `EmployeeDocuments` | Quan hệ 1–n theo `EmployeeID`. Tài liệu lưu metadata và đường dẫn tệp. Profile cùng bốn bảng này được cấu hình xóa dây chuyền từ nhân viên. |
| `Provinces`, `Wards` | Khóa chuỗi `ProvinceCode` và `WardCode`. Một tỉnh có nhiều xã/phường. Hồ sơ tham chiếu tỉnh và xã/phường riêng cho từng địa chỉ, dùng `Restrict`. |
| `EmployeeChangeRequests`, `EmployeeChangeRequestDetails` | Yêu cầu tham chiếu nhân viên với `Restrict`. Chi tiết tham chiếu yêu cầu với `Cascade`, lưu `FieldKey` và giá trị trước/sau dưới dạng chuỗi JSON theo luồng xử lý. |
| `ContractTypes`, `EmployeeContracts` | Hợp đồng tham chiếu nhân viên và loại hợp đồng với `Restrict`. Mã hợp đồng và mã loại có chỉ mục duy nhất riêng. `BasicSalary` là `decimal(18,2)`. Enum trạng thái gồm `Draft`, `Pending`, `Active`, `Expired`, `Terminated`, `Cancelled`. |
| `AuditLogs` | Lưu đối tượng, hành động, người thực hiện, thời điểm và JSON trước/sau. `SaveChanges` và `SaveChangesAsync` ghi audit cho Employee, Profile, Education, EmergencyContact, BankAccount và Document dựa trên ChangeTracker. |

## Quy tắc khi sửa nghiệp vụ

- Giữ luồng MVC hiện có. Dùng ViewModel cho form nhiều phần và upload. Kiểm tra `ModelState`, nạp lại danh sách lựa chọn khi trả về form bị lỗi và chỉ cập nhật các trường được phép. Giữ nhất quán tên trường Razor và model binding.
- Với đề nghị thay đổi, giữ `FieldKey` tương thích với các yêu cầu đã lưu. Kiểm tra đồng thời phần tạo yêu cầu, ánh xạ trong `EmployeeChangeFieldMap`, xử lý các danh sách con khi duyệt và view chi tiết.
- Với danh mục, kiểm tra cả bản ghi đang được sử dụng và lựa chọn đã lưu từng bị vô hiệu hóa. Với hợp đồng, giữ quy tắc trạng thái, ràng buộc ngày, tính duy nhất của mã và tính nhất quán giữa bản ghi với tệp khi lưu hoặc xóa lỗi.
- Giữ tệp hợp đồng trong `PrivateUploads` và tải qua action có phân quyền. Kiểm tra phần mở rộng, kích thước và đường dẫn ở máy chủ. Ảnh và tài liệu nhân viên hiện có luồng lưu dưới `wwwroot`. Kiểm tra quyền truy cập và tác động đến đường dẫn cũ khi thay đổi các luồng này.
- Dùng luồng lưu EF hiện có để giữ audit của sáu entity. Giữ dữ liệu audit và giá trị trước/sau trong phạm vi quyền truy cập phù hợp vì có thể chứa thông tin nhân sự.
- Đối chiếu Models, Fluent API và snapshot khi sửa lược đồ. Chỉ tạo hoặc áp dụng migration trong phạm vi được người dùng yêu cầu. Giữ thay đổi tập trung vào chức năng được giao.

## Quy chuẩn Razor, giao diện và JavaScript

- Dùng tiếng Việt cho nhãn, thông báo, lỗi xác thực và xác nhận. Giữ `ViewData["Title"]`, Tag Helpers `asp-controller`, `asp-action`, `asp-for`, `asp-validation-for` và thông báo `TempData["Success"]` / `TempData["Error"]` theo trang tương ứng.
- Giao diện chính dùng `Views/Shared/_Layout.cshtml`, thương hiệu HN Nhật Tân, Bootstrap 5.3.3 và Bootstrap Icons 1.11.3. CSS khung nằm trong layout, dùng Arial, đỏ chủ đạo `#dc2626`, nền `#f5f7fb`, sidebar trắng rộng 250px, topbar và menu thu gọn ở 768px. Đăng nhập và trang 403 dùng bố cục riêng.
- Tái sử dụng kiểu card, bảng responsive, badge trạng thái, nút có biểu tượng và các tab hồ sơ đã có. Với hành động xóa hoặc hủy, giữ bước xác nhận và phản hồi rõ ràng. Giữ focus, nhãn và thuộc tính trợ năng khi chỉnh các điều khiển hiện có.
- Đặt script theo tính năng ở `wwwroot/js/`, nạp qua `@section Scripts` với `asp-append-version="true"`. Giữ tương thích giữa ID, thuộc tính `data-*`, mẫu dòng và chỉ số collection khi thêm/xóa mục động. Với form upload, giữ `multipart/form-data`.

| JavaScript | Vai trò |
| --- | --- |
| `employee-list.js` | Tìm kiếm, lọc chi nhánh và truyền từ khóa cho nút xuất Excel. |
| `employee-address.js` | Tải xã/phường theo tỉnh cho địa chỉ thường trú và tạm trú. |
| `employee-education.js`, `employee-emergency-contact.js`, `employee-bank-account.js`, `employee-document.js` | Quản lý các dòng biểu mẫu động dùng trong hồ sơ và đề nghị thay đổi. |
| `employee-document-delete.js` | Xác nhận và gửi POST xóa tài liệu kèm token. |
| `employee-contract.js`, `employee-contract-form.js` | Lọc danh sách hợp đồng, hỗ trợ ngày kết thúc, hiển thị lương và kiểm tra tệp ở trình duyệt. |
| `contract-type.js`, `site.js` | Script lọc riêng cho loại hợp đồng và tệp mẫu JavaScript chung. |

## Điểm cần kiểm tra khi sửa các luồng liên quan

- `MyProfile/RequestChange` dùng chung `employee-address.js`, nhưng endpoint `Employee/GetWards` kế thừa quyền `SuperAdmin,Admin`. Kiểm tra trải nghiệm đổi tỉnh khi chạy với tài khoản chỉ có vai trò `Employee`.
- `Views/ContractType/Index.cshtml` đang nạp `employee-contract.js`. Đối chiếu các ID và bộ lọc của trang nếu sửa tìm kiếm loại hợp đồng.
- Bộ lọc chi nhánh ở danh sách nhân viên chạy phía trình duyệt, còn `ExportToExcel` nhận `keyword`. Kiểm tra phạm vi kết quả nếu thay đổi hành vi xuất danh sách.
