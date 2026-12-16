# Bàn giao tối ưu hiệu năng NhatTanHRM

Ngày: 05/12/2026. Dừng thực hiện theo yêu cầu người dùng do giới hạn sử dụng còn 2%. Tài liệu ghi trạng thái đã làm và kết quả đã thu được; không coi phần chưa kiểm thử là đã nghiệm thu.

## 1. Trạng thái chung

Đã sửa mã cho cả 10 nhóm vấn đề trong PERFORMANCE_AUDIT.md. Không commit, push hoặc publish Production. Không sửa ISUP Worker, cơ chế intake, mật khẩu, grants hoặc dữ liệu nghiệp vụ. Không tạo database, sao lưu hoặc cài thêm thư viện mới.

Đã áp một migration index lên HRM_DB trong phạm vi tối ưu database được giao. Các phép kiểm tra dữ liệu còn lại là truy vấn chỉ đọc. Host Release kiểm tra riêng ở localhost:5068 đã được dừng; giữ nguyên phiên Debug của người dùng ở 5058/7190.

`NhatTanHRM.csproj` đã có thay đổi gói System.Security.Cryptography.Pkcs 10.0.13 trước khi bắt đầu triển khai; thay đổi đó được giữ nguyên, không phải thư viện được bổ sung trong đợt tối ưu.

## 2. Kết quả xử lý 10 vấn đề

| # | Vấn đề | Đã triển khai | Trạng thái kiểm tra |
| --- | --- | --- | --- |
| 1 | Thông báo N+1 | Thay resolve từng thông báo bằng truy vấn theo tập hợp. Giữ các đường owner, workflow participant, scope quản lý, quyền đích, tùy chọn thông báo và tính hợp lệ của reminder. Chỉ đọc metadata reminder cần thiết; lấy count và 10 thông báo mới nhất sau visibility. | Đối chiếu thuật toán cũ/mới trên 5 tài khoản và các biến thể quyền; không còn SQL riêng cho từng thông báo. |
| 2 | Phân quyền tải lặp | Enforcement, sidebar và upload boundary dùng IAuthorizationStoreV2 scoped đã có. Sidebar giữ snapshot cho các menu, bỏ transaction bao quanh toàn bộ render sidebar. | Bộ Authorization V2 đạt; probe xác nhận gọi lại store cùng tài khoản không phát SQL mới. Không thêm cache xuyên request/tài khoản. |
| 3 | Index chấm công | Thêm index lọc EmployeeId/Kind/OccurredAt, INCLUDE Status/BranchId; giữ index EmployeeId và các index thiết bị/chi nhánh hiện có. | Migration đã áp; actual plan dùng index mới, phép đo ở mục 3. |
| 4 | MyWork aggregate | Gộp 6 tab count thành một query, 6 counter thành một query; dùng lại total khi cùng phạm vi. Ungrouped vẫn riêng; calendar giữ total theo khoảng ngày riêng. Bỏ truy vấn metadata khi tập workspace/ID rỗng. | Đối chiếu count trực tiếp SQL; nhánh list thông thường từ 14 aggregate command xuống 3 theo đường mã. Không tải toàn bộ task để đếm. |
| 5 | Chi tiết công việc | AsSplitQuery cho nhiều collection, giữ AsNoTracking và nguồn Readable tại bước tải task. | Probe controller đã materialize Details trên dữ liệu được phép; tránh tích số dòng JOIN giữa các collection. |
| 6 | Cây công việc | Mở rộng metadata ID theo tối đa 8 cấp bằng một câu SQL, dựng cây/path bằng lookup/dictionary. Tải entity/title qua nguồn có ACL; dựng đường đi dừng tại parent không được xem. Batch các đường cập nhật tiến độ, rollup, kiểm tra cha, chuyển cây và lập mẫu. | Unit test cây 8 cấp, gap quyền, cycle và SQL translation đạt; có kiểm tra SQL thực tế. Không tự sửa dữ liệu cây bất thường. |
| 7 | Phân trang | Nhân viên, hợp đồng, tài khoản: mặc định 25, lựa chọn 25/50/100; filter/scope/order trước Skip/Take. Nhân viên dùng chung filter với export; export không bị giới hạn trang. | Controller probe kiểm tra paging/bounds; Razor build đạt. Lọc và paging dùng partial, giữ focus và nhãn mobile. |
| 8 | Grid lịch | Đẩy kiểm tra giao khoảng từ JSON sang SQL OPENJSON; giữ bộ lọc người/chi nhánh/scope, ca qua đêm, điều động dài và lookback của báo cáo cá nhân. | So sánh tập ID lịch cũ/mới và báo cáo tháng trên dữ liệu thật, chỉ đọc. |
| 9 | CSS/JS | Bootstrap chuyển xuống cuối body trước script phụ thuộc. Work CSS chỉ tải cho module cần dùng và trang chấm công dùng chung kiểu. Cache/nén giới hạn tài nguyên công khai css/js/lib. | Toàn bộ JS syntax đạt; Bootstrap dropdown thật được kiểm ở desktop/mobile; HTTP xác nhận cache và gzip. Không đổi worker PWA. |
| 10 | AJAX/polling | Bulk, chuyển nhóm, chi tiết task, tab pin/order, lịch chấm công và các danh sách cập nhật tại chỗ. Lấy lại RowVersion từ server. Polling 60 giây, dừng khi tab ẩn/offline, refresh khi trở lại, chống request chồng. | 8 browser suite đạt, gồm 22 kiểm tra hiệu năng frontend mới. Giữ reload trong thao tác đổi cấu hình/thành viên toàn Workspace và Collaboration có nhiều biểu mẫu nháp. |

Không thêm IgnoreQueryFilters hoặc đường tắt bỏ ACL để tăng tốc. Các phạm vi đọc metadata đã tồn tại trong hệ thống được giữ lại; các truy vấn trả dữ liệu vẫn kiểm quyền và ownership. CSRF, RowVersion, trạng thái nghiệp vụ và audit được bảo toàn trong mã sửa.

## 3. Số liệu đã đo

### Thông báo — Release, so sánh hai thuật toán trên cùng dữ liệu

Probe giữ thuật toán cũ trong mã kiểm thử để đối chiếu với thuật toán mới. Mỗi phiên bản 20 mẫu/tài khoản, 5 tài khoản, tổng 100 mẫu/phiên bản. Không phải phép đo HTTP hoặc Razor.

| Chỉ số | Cũ | Mới |
| --- | ---: | ---: |
| Số SQL của luồng probe header | 13–72 | 14–16 |
| Median tổng luồng service | 74,60 ms | 24,38 ms |
| P95 tổng luồng service | 121,09 ms | 74,32 ms |
| Median SQL | 29,85 ms | 8,72 ms |
| Median sau bỏ mẫu đầu mỗi tài khoản, n=95 | 73,42 ms | 23,98 ms |
| P95 sau bỏ mẫu đầu mỗi tài khoản, n=95 | 117,55 ms | 56,45 ms |

Mẫu đầu mỗi tài khoản nằm trong khoảng 30,08–1.118,16 ms với thuật toán cũ và 34,39–620,55 ms với thuật toán mới. Đây là first-observed, không phải cold cache được kiểm soát. Không flush SQL cache hoặc restart Production. Với tài khoản rất ít thông báo, truy vấn theo tập hợp có thể thêm một vài lệnh cố định; lợi ích chính là loại bỏ tăng tuyến tính theo số thông báo.

Nguồn: `artifacts/performance/notification-readonly.txt`.

### Index chấm công

Migration: `20261205160000_OptimizeAttendanceReadIndex`.

```sql
CREATE INDEX IX_AttendanceEvents_EmployeeId_Kind_OccurredAt
ON AttendanceEvents (EmployeeId, Kind, OccurredAt)
INCLUDE (Status, BranchId)
WHERE EmployeeId IS NOT NULL AND OccurredAt IS NOT NULL;
```

Index có 2.830 dòng, reserved khoảng 616 KB. AttendanceEvents vẫn có 52.327 dòng sau áp dụng. EF migration history hiện có 69 dòng; trước migration tối ưu đã có AddWorkspaceMemberCapabilities trong checkout/database.

Phép đo đối chứng sau tạo index: ép dùng index EmployeeId cũ so với plan tự chọn index mới, cùng predicate tháng/nhân viên/Kind/Status, 20 mẫu mỗi phía, đều trả 7 sự kiện. Discovery nhân viên/tháng được thực hiện ngoài khoảng đo.

| Chỉ số | Ép index cũ | Plan tự chọn index mới |
| --- | ---: | ---: |
| Logical reads | 2.812–4.180 | 2 |
| Median | 6,20 ms | 4,40 ms |
| P95 | 12,69 ms | 5,87 ms |

Actual plan xác nhận dùng index mới. Đây là microbenchmark đọc, không phải mức tăng tốc toàn trang hoặc benchmark ghi intake. Không đo insert/update throughput để tránh ghi dữ liệu thật. Index lọc giới hạn phần ghi tăng thêm vào các dòng có EmployeeId và OccurredAt; khi ánh xạ nhân viên cũng có chi phí cập nhật index.

Nguồn: `artifacts/performance/attendance-index-controlled.txt`, `index-migration.txt`, `attendance-index.sql`. Các file attendance-index-before/after ban đầu là probe thăm dò có discovery trong batch, không dùng làm đối chứng cuối cùng.

### MyWork controller và HTTP

Probe controller đọc trực tiếp với V2 scope và tài khoản hiện có đã chạy đạt 17 kiểm tra. Index hiện ghi nhận 22–28 SQL gồm cả snapshot phân quyền, tùy tài khoản/dữ liệu. Mẫu đầu còn có compile/query chậm: khoảng 417–924 ms ở một số trường hợp; mẫu đã nóng ghi nhận khoảng 35–95 ms. Không đủ mẫu cùng một tài khoản để kết luận median/P95 toàn action. Lệnh SQL theo nhóm cá nhân còn có cold duration khoảng 223–267 ms; đây là điểm còn nên theo dõi.

Thời gian action không bao gồm lượt tải snapshot trước action, trong khi SqlMs của probe có bao gồm lượt đó. Không cộng/trừ các giá trị này để suy ra authentication hoặc Razor.

Host Release Development riêng localhost:5068, không proxy, không cookie; mỗi URL 20 GET:

| URL | Status | Median tới header | P95 tới header | Body |
| --- | ---: | ---: | ---: | ---: |
| /Account/Login | 200 | 4,60 ms | 24,83 ms | 2.981 byte |
| /Account/AccessDenied | 200 | 4,08 ms | 25,91 ms | 776 byte |
| /WorkRequests | 302 | 4,28 ms | 8,97 ms | 0 byte |
| /MyWork | 302 | 5,87 ms | 56,65 ms | 0 byte |

Hai dòng 302 chỉ xác nhận chặn truy cập ẩn danh, tuyệt đối không phải latency trang nghiệp vụ đã đăng nhập. Không dùng chúng để so sánh với TTFB WorkRequests 440,01 ms do người dùng cung cấp. Proxy negotiation 275,25 ms là thành phần mạng riêng, không được gộp vào backend/SQL.

CSS kiểm tra có Cache-Control public/max-age/immutable với URL version, Vary Accept-Encoding và Content-Encoding gzip. Mẫu app-layout.css gzip tải 8.863 byte, giải nén 8.830 byte trong môi trường Development/Release; chưa chứng minh lợi ích kích thước nén của bản publish Production. Không bật cache công khai/nén chung cho HTML, JSON cá nhân hoặc uploads.

Nguồn: `controller-checks.txt`, `http-anonymous.json`, `css-headers.txt` trong `artifacts/performance/`.

## 4. Build và kiểm thử

- Release đã build thành công, không warning/error. Các sửa cuối cũng đã được biên dịch khi chạy probe controller Release thành công.
- 7 bộ .NET đã chạy đạt trong đợt: WorkspaceTests (1.788 checks), AuthorizationV2Tests (134), AttendanceTests, SchedulingTests, WorkRequestNotificationTests, F5StartupTests (7), IsupHistoryTests.
- Kiểm tra SQL chỉ đọc: 139 phép đối chiếu/dịch SQL, gồm tab/counter, cây, lịch và lookback chấm công cá nhân, notification policy variants.
- Probe controller: 17 kiểm tra materialization/paging/cache request trên dữ liệu thật, không SaveChanges.
- 8 browser suite offline đã chạy đạt: task-workflow, task-editing, task-create, customization, task-metadata, task-repeating, collaboration, performance. Suite performance mới có 22 checks, gồm Bootstrap dropdown ở 1280/390 px, polling, offline, chống chồng request, bulk, RowVersion tab, tìm kiếm/phân trang tại chỗ và nhãn mobile.
- Đã sửa fixture cũ để phân biệt mặc định personal/workspace, giới hạn phép đếm 9 migration vào đúng giai đoạn lịch sử, và kiểm hành vi panel giữ URL danh sách hiện có. Không sửa mặc định nghiệp vụ của ứng dụng để làm test qua.

Giới hạn: chưa chạy lại toàn bộ 7 suite sau những nhánh bỏ SQL rỗng và tối ưu truy vấn metadata cây cuối cùng; các sửa cuối đã qua build/probe controller. Chưa có phiên đăng nhập HTTP dùng cho kiểm thử Release. Không đo được Razor thuần, TTFB nghiệp vụ đã đăng nhập, payload đầy đủ các trang cá nhân, hoặc cold/hot cache được kiểm soát. Không thực hiện POST nghiệp vụ, đăng nhập sai hoặc fixture ghi dữ liệu thật để lấy số đo.

ApprovalWorkflowTests yêu cầu database isolated có sẵn và ghi fixture; không chạy vì quy định kho mã không cho tạo database kiểm thử hoặc dùng HRM_DB cho fixture này. Các test browser dùng HTML tổng hợp và fetch mock, không thay thế nghiệm thu E2E Razor/SQL/HTTP thật.

## 5. File chính thay đổi

Các đường dẫn bên dưới tương đối với thư mục `src/NhatTanHRM.Web/`:

- `Program.cs`: cache/nén tài nguyên công khai.
- `Controllers/EmployeeController.cs`, `EmployeeContractController.cs`, `AccountManagementController.cs`: paging và partial list; employee dùng chung filter cho Excel.
- `Controllers/MyWorkController.cs`, `MyWorkController.Collaboration.cs`: aggregate, split query, cây, nhánh bỏ query rỗng và partial response.
- `Controllers/WorkspacesController.cs`: batch preference và trả RowVersion tab.
- `Controllers/WorkScheduleController.cs`, `PersonalAttendanceController.cs`, `ManagedAttendanceController.cs`: truy vấn lịch và partial attendance.
- `Services/AuthorizationV2/AuthorizationEnforcementFilterV2.cs`, `SidebarServiceV2.cs`, `AuthorizationUploadBoundaryV2.cs`: dùng chung store request.
- `Services/NotificationInbox.cs`, **mới** `NotificationVisibilityQuery.cs`: visibility theo tập hợp.
- **Mới** `Services/WorkTaskListQuery.cs`, `WorkTaskTreeQuery.cs`, `WorkScheduleRangeQuery.cs`.
- `Services/WorkTaskEditor.cs`, `WorkTaskBlueprintService.cs`, `WorkTaskRollup.cs`, `WorkTaskTreePolicy.cs`, `PersonalAttendanceReport.cs`.
- **Mới** `Models/ViewModels/PageInfo.cs`, `Views/Shared/_ServerPaging.cshtml`.
- `Views/Employee/Index.cshtml`, `EmployeeContract/Index.cshtml`, `AccountManagement/Index.cshtml`, `Shared/_Layout.cshtml`.
- **Mới** `wwwroot/js/server-list.js`; sửa `employee-list.js`, `header-notifications.js`, `personal-attendance.js`, `work-management.js`, `work-task-editing.js`, `workspace-customization.js`, `workspaces.js`.
- `Data/ApplicationDbContext.cs`, `Migrations/ApplicationDbContextModelSnapshot.cs`, **mới** hai file `.cs`/`.Designer.cs` của `20261205160000_OptimizeAttendanceReadIndex`.

Kiểm thử/công cụ ngoài thư mục ứng dụng:

- `tests/NhatTanHRM.Tests/Workspace/Suite.cs`, `ArchitectureChecks.cs`, `WorkTaskWorkflowChecks.cs`, `WorkTaskRepeatingChecks.cs`.
- **Mới** `PerformanceReadOnlyChecks.cs`, `PerformanceTreeChecks.cs`, `AttendanceIndexReadChecks.cs`, `browser-performance.py` trong cùng project test.
- Điều chỉnh fixture `browser-task-editing.py`, `browser-task-workflow.py` trong cùng project test.
- **Mới** `tools/performance/check_browser.py`, `measure_http.py`, `AttendanceReadProbe.sql` và tài liệu này.
- Log, SQL script và ảnh fixture nằm trong `artifacts/performance/`; không phải gói publish Production.

## 6. Việc còn lại khi có ngân sách chạy tiếp

1. Chạy lại toàn bộ suite trên checkout cuối cùng; không đổi sang fixture ghi HRM_DB.
2. Kiểm tra authenticated HTTP/Razor và desktop/mobile trên Release bằng tài khoản thử được phép, gồm login/logout, sidebar, form validation, Excel đầy đủ theo filter, modal và quy trình duyệt.
3. Theo dõi cold plan của query nhóm cá nhân/ungrouped trên MyWork; không suy từ ít mẫu rằng mọi request đã dưới một ngưỡng cố định. Có thể tránh aggregate nặng khi tổng tập lọc bằng 0, nhưng **chưa triển khai nhánh này**.
4. Đo lại CDN, proxy và static compression trên bản publish trong quy trình triển khai được cho phép; không tự publish để đo.
5. Nếu cần benchmark ghi index hoặc workflow E2E, xác định môi trường/dữ liệu được phép trước. Không chạy fixture hiện có lên HRM_DB.

Giữ hai reload còn lại cho thay đổi Workspace có thể làm đổi quyền/cấu hình toàn trang và Collaboration có nhiều biểu mẫu nháp. Chưa chuyển sang SignalR, Redis, cache quyền toàn cục hay kiến trúc SPA.

Trạng thái tại lần bàn giao ban đầu: đã dừng chạy theo yêu cầu. Người dùng đã yêu cầu tiếp tục ngày 05/12/2026; kết quả bổ sung ở mục 7. Chưa commit, push hoặc triển khai Production.

## 7. Tiếp tục sau bàn giao — 05/12/2026

Người dùng báo MyWork vẫn có TTFB khoảng 3,2 giây. Chưa xác định request đó thuộc localhost/F5 hay Production. Không coi các probe bên dưới là bằng chứng đã giải quyết TTFB thực tế.

Sửa bổ sung sau báo cáo: khi tổng tập lọc bằng 0, không chạy query projection task và thay aggregate nhóm cá nhân bằng projection metadata nhóm với count/progress bằng 0. Vẫn hiển thị các nhóm rỗng. Probe controller bản sửa đạt 29 checks; mẫu nóng rỗng cuối là 28,38 ms/23 SQL (gồm snapshot), mẫu có một task là 478,18 ms với query nhóm 218,33 ms. Đây là mẫu đơn, không phải median/P95 hoặc thời gian HTTP/Razor.

- Bổ sung nhánh rỗng trong `MyWorkController.Index`: dùng tab count đã có để bỏ query counter khi relation không có task; bỏ query ungrouped khi tổng tập lọc bằng 0; bỏ count lịch khi tập trước lọc ngày đã rỗng. Giữ riêng tổng lịch theo khoảng ngày khi có task, vẫn chạy kiểm tra quyền nhóm/bộ lọc trước khi áp dụng nhánh rỗng. Tab không hợp lệ giữ hành vi fallback hiện có.
- Build Release bản cuối thành công, 0 warning/error. Log: `artifacts/performance/resume-build.txt`.
- Chạy lại đủ 7 suite .NET trên bản cuối: WorkspaceTests (1.788 checks), AuthorizationV2Tests (134), AttendanceTests, SchedulingTests, WorkRequestNotificationTests, F5StartupTests (7), IsupHistoryTests đều đạt. Log: `artifacts/performance/resume-<Suite>.txt`. Các suite này không mở host hoặc ghi fixture vào HRM_DB; ApprovalWorkflowTests vẫn không chạy do yêu cầu database isolated và fixture ghi.
- Chạy lại 8 browser suite offline thành công; suite performance vẫn đạt 22 checks. Toàn bộ JavaScript qua syntax check. Log: `artifacts/performance/browser-*.txt`.
- Probe chỉ đọc bản cuối đạt 139 kiểm tra SQL/parity và 29 kiểm tra controller/materialization. Bổ sung kiểm tra lọc rỗng ở list/calendar và tab không hợp lệ cho các tài khoản có quyền hiện có. Log: `artifacts/performance/resume-query-checks.txt`, `resume-controller-checks.txt`.
- Probe SqlClient trong sandbox báo không hỗ trợ mã hóa; chạy lại ngoài sandbox sau khi được cho phép đã đạt. Không thay cấu hình mã hóa hay cấu hình database để khắc phục.
- Người dùng cho phép dùng phiên trình duyệt đã đăng nhập. Tuy nhiên phiên công cụ hiện tại thiếu `node_repl` mà skill computer-use yêu cầu, nên chưa điều khiển được phiên đó. **Chưa nghiệm thu authenticated HTTP/Razor, desktop/mobile thực tế, form validation, Excel qua HTTP hoặc luồng duyệt E2E.** Không lấy kết quả browser mock/controller probe thay cho các kiểm tra này.
- Chưa đo cold plan có kiểm soát, CDN/proxy/compression của bản publish hoặc throughput ghi index. Không flush cache, không tạo database/backup, không ghi fixture lên HRM_DB, không thay ISUP Worker, không publish Production.

## 8. Thiết kế lại module công việc sau tối ưu

Người dùng đã giao tiếp phần thiết kế lại giao diện và gộp Checklist/Công việc con, bổ sung phương thức tiến độ Checklist và thao tác chuyển đổi. Mã, phạm vi kiểm tra, số đo cây, ảnh desktop/mobile và giới hạn nghiệm thu được ghi riêng tại [WORK_UI_REDESIGN.md](WORK_UI_REDESIGN.md). Giữ các tối ưu đọc đã bàn giao; chưa commit, push, publish hoặc cập nhật database trong lần thiết kế này.
