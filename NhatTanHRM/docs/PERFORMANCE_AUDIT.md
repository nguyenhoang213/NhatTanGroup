# Kiểm tra nhanh hiệu năng NhatTanHRM

Ngày kiểm tra: 05/12/2026. Phạm vi: mã nguồn MVC, Identity, Authorization V2, Razor/layout, controller/service nghiệp vụ, tài nguyên frontend và metadata SQL Server HRM_DB. Không sửa mã ứng dụng, dữ liệu, index, migration, cấu hình Production hoặc Worker; không cài thư viện, commit hay push.

## 1. Kết luận và giới hạn

Ưu tiên xử lý chi phí chung của mọi trang: N+1 trong header thông báo và những lần tải trạng thái phân quyền bỏ qua cache request đã tồn tại. Sau đó đo và tối ưu truy vấn chấm công, số lần Count trên MyWork và truy vấn chi tiết công việc nhiều collection. Chưa có bằng chứng để xếp P0 hoặc khẳng định database là nguyên nhân duy nhất.

Đã thực hiện đọc trực tiếp metadata HRM_DB bằng sqlcmd/Windows Authentication: số dòng từ sys.partitions, index từ sys.indexes/sys.index_columns, missing-index DMV và trạng thái Query Store. Không đọc/xuất nội dung hồ sơ cá nhân. Lần kết nối sandbox lỗi bảo mật mạng; lần chạy được cấp quyền đã thành công. Đây là bằng chứng cấu trúc và workload lịch sử, không phải benchmark ứng dụng.

Không thấy process NhatTanHRM/dotnet và listener trên các cổng localhost 5058, 7189, 5000, 5001 tại thời điểm kiểm tra. Điều này không loại trừ ứng dụng Production ở địa chỉ/cổng khác. Chưa có phiên HTTP xác thực dành cho kiểm tra. Không khởi động host/fixture hoặc đăng nhập thử để tránh ghi dữ liệu thật và chạy nền ngoài phạm vi audit. Không chạy build/test nghiệp vụ vì không sửa ứng dụng và fixture có thể ghi HRM_DB. Không có benchmark Release trong lần kiểm tra này.

| Chỉ số | Kết quả trong đợt kiểm tra |
| --- | --- |
| HTTP tổng, authentication, authorization | Chưa đo trực tiếp |
| SQL count/tổng thời gian trên từng HTTP request | Chưa đo trực tiếp; chỉ phân tích đường gọi và số truy vấn lý thuyết |
| Controller, Razor, cold/hot, p50/p95 | Chưa đo trực tiếp |
| Execution plan, logical reads của SQL do EF phát ra | Chưa thu thập; không khẳng định scan thực tế |
| SQL metadata và gợi ý index lịch sử | Đã đọc trực tiếp, kết quả ở mục 4 |
| DOM/layout, modal, cache headers, tải CDN ngoài mạng | Phân tích tĩnh; chưa có HAR hoặc browser trace độc lập |

Các dòng mã dưới đây ứng với checkout lúc kiểm tra; đường dẫn tương đối tính từ gốc repository. Báo cáo chỉ đề xuất; mọi thay đổi cần được người dùng phê duyệt.

## 2. Diễn giải số liệu Chrome được cung cấp

WorkRequests: tổng 725,50 ms, Waiting/TTFB 440,01 ms, Proxy negotiation 275,25 ms, download 1,23 ms. Các số này do người dùng cung cấp, chưa được tái lập.

Proxy negotiation chiếm khoảng 37,94% tổng request. Đây là chi phí thiết lập đường qua proxy, không được gộp vào SQL/controller. Waiting/TTFB còn chứa độ trễ gửi request/nhận byte đầu, proxy/upstream, chờ xử lý và thời gian server chuẩn bị phản hồi. Không thể coi 440,01 ms là thời gian backend hay lấy tổng trừ proxy để suy ra chính xác thời gian xử lý ứng dụng. Download nhỏ cho thấy truyền body của request mẫu ít tốn thời gian; không chứng minh các tài nguyên trang khác đều nhỏ.

Thời gian tải hoàn chỉnh 1,6–3,5 giây có thể gồm CSS/JS/font CDN, ảnh có bảo vệ, request nền, JavaScript, render trình duyệt và cold start. Cần HAR có Preserve log và trace server cùng thời điểm để tách các thành phần. Kiểm tra proxy/PAC/VPN bằng phép so sánh đường localhost được phép và đường truy cập thường dùng; không tự vô hiệu hóa chính sách mạng.

## 3. Mười vấn đề ưu tiên

P0: nghiêm trọng, đã có bằng chứng gây nghẽn/gián đoạn lớn. P1: nên tối ưu sớm. P2: cải thiện tiếp theo hoặc phụ thuộc tăng dữ liệu. P3: lợi ích thấp hiện tại. Chưa xác nhận P0. Thứ tự dưới đây cân nhắc phạm vi ảnh hưởng, dữ liệu hiện có và độ chắc chắn, không phải bảng xếp hạng thời gian đã đo.

| Thứ tự | Mức | Vấn đề và bằng chứng file:dòng | Nguyên nhân/ảnh hưởng | Phương án sau phê duyệt | Rủi ro và cải thiện dự kiến |
| --- | --- | --- | --- | --- | --- |
| 1 | P1 | Header thông báo N+1: `Services/NotificationInbox.cs:22–38,47–56`; `Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.cs:157–186`; `Views/Shared/_Layout.cshtml:83` (đều dưới src/NhatTanHRM.Web/) | Lấy mọi ID chưa xóa, resolve từng thông báo và tài nguyên đích rồi mới Count/Take(10). Chi phí tăng theo toàn bộ lịch sử thông báo người dùng trên mọi trang có header. | Đưa điều kiện sở hữu/visibility vào truy vấn hoặc kiểm tra theo batch; tách count và danh sách. Bảo toàn quy tắc mở tài nguyên và thông báo bị thu hồi quyền. | Cao về privacy. Hiện N ID gây ít nhất N truy vấn lookup notification, có thể thêm truy vấn đích. Mục tiêu giảm O(N) round-trip về số batch nhỏ; chưa có số ms hoặc % HTTP. |
| 2 | P1 | Bỏ qua cache request: `Services/AuthorizationV2/AuthorizationEnforcementFilterV2.cs:30`; `SidebarServiceV2.cs:70–72`; so với `RequestAuthorizationStoreV2.cs:6–14`, `AuthorizationIdentityFilterV2.cs:25` | Identity filter dùng store scoped, enforcement và sidebar tự tạo Ef store, tải lại trạng thái trong Serializable. Nhiều SQL lặp cho user/role/catalog/scope. Sidebar đã dùng SnapshotStore trong vòng lặp, KHÔNG phải một lượt SQL đầy đủ trên mỗi menu. | Tái sử dụng snapshot request theo user qua các đường đọc phù hợp, vẫn giữ scope metadata và kiểm tài nguyên. Xác định rõ invalidation nếu có mutation trong request. | Cao về quyền. Một load thường khoảng 9 SQL đọc, SuperAdmin hợp lệ thêm tối đa 2; có thể tránh khoảng 18–22 SQL cho hai lượt dư trên đường render phù hợp. Đây là suy luận mã, không đo runtime. |
| 3 | P1 | Index chấm công chưa khớp truy vấn: `Services/PersonalAttendanceReport.cs:39–43`; `Controllers/ManagedAttendanceController.cs:50–55`; `Controllers/WorkRequestsController.cs:527–532`; `Data/ApplicationDbContext.cs:378–381` | Bảng lớn nhất 52.327 dòng; lọc EmployeeId/Kind/Status/OccurredAt, nhưng index hiện có chủ yếu ReceivedAt, Status+ReceivedAt, EmployeeId đơn. Có DMV hỗ trợ vấn đề index (mục 4). | Lấy SQL EF và actual plan/logical reads; thử thiết kế index ghép EmployeeId/Kind/OccurredAt và cân nhắc Status/INCLUDE theo plan. Phân tích riêng workload DeviceId/Status. Chỉ tạo index sau phê duyệt. | Tăng dung lượng/chi phí ghi intake, không sửa Worker. Có khả năng giảm reads/sort đáng kể; chưa thể quy đổi % hoặc ms. |
| 4 | P1 | MyWork nhiều Count tuần tự: `Controllers/MyWorkController.cs:137–138,168–170,179,203` | 6 Count cho tab, 6 Count cho counters, một Count total và một Count ungrouped: ít nhất 14 aggregate command ở nhánh Index thông thường, chưa kể truy vấn khác. Lặp lại biểu thức quyền/membership phức tạp. | Gộp aggregate có cùng nguồn bằng conditional/group aggregation, tái sử dụng total chỉ khi predicate giống nhau; cân nhắc chỉ tải counters cần hiển thị. | Trung bình: tab và calendar có phạm vi khác nhau. Mục tiêu giảm 14 lệnh xuống vài lệnh; không cam kết giảm tương ứng thời gian toàn trang. Không chạy song song trên cùng DbContext. |
| 5 | P1 | Chi tiết công việc JOIN nhiều collection: `Controllers/MyWorkController.cs:388–393` | Include Checklists, Comments, History, Reviews, Attachments, Participants cùng lúc. Không thấy AsSplitQuery hoặc cấu hình split toàn cục. Có nguy cơ tích số dòng giữa các collection, payload lớn dù chỉ một task. | Projection theo tab; phân trang lịch sử/comment; cân nhắc AsSplitQuery sau so sánh plan và tính nhất quán. | Trung bình: split tăng round-trip và có thể thấy dữ liệu khác phiên bản; phải giữ RowVersion/quyền. Số dòng JOIN có thể giảm mạnh với task nhiều con; dữ liệu hiện chỉ 8 task nên chưa chứng minh tác động lớn ngay lúc này. |
| 6 | P2 | Cây công việc đọc/ghi theo tầng: `Controllers/MyWorkController.cs:218–224,397–405,20–43` | Ancestor list tải tối đa 8 tầng, details duyệt hết frontier; cập nhật ancestor tải parent và children mỗi tầng, lọc child sau materialization. Round-trip tăng theo độ sâu, details chưa phân trang descendants. | Batch theo tập ID, projection nhỏ, lọc SQL trước ToList; giới hạn/lazy load descendants theo UX được duyệt. Đánh giá CTE chỉ khi dữ liệu và plan chứng minh cần. | Cao với quyền từng node và tính tiến độ; không tự chuyển kiến trúc cây. List có tối đa 8 round-trip ancestor, ghi khoảng 2 lượt đọc mỗi tầng; đây là độ phức tạp mã. |
| 7 | P2 | Danh sách nhân viên/hợp đồng/tài khoản không phân trang: `Controllers/EmployeeController.cs:26–44`; `EmployeeContractController.cs:39`; `EmployeeContractController.Read.cs:13`; `AccountManagementController.cs:35–45` | Employee tải toàn bộ nhân viên phù hợp active và quan hệ trước lọc tìm kiếm/chi nhánh phía browser. Hợp đồng và tài khoản cũng materialize danh sách không giới hạn. | SQL filtering/paging và projection theo cột; giữ export riêng, đồng nhất bộ lọc và scope. | Trung bình về hành vi lọc/export. Hiện chỉ 5 nhân viên/5 tài khoản nên lợi ích tức thời thấp; dữ liệu truyền/render từ O(toàn bộ) về O(page). Các đường đọc này đã có AsNoTracking. |
| 8 | P2 | Grid lịch tải rộng, lọc JSON sau SQL: `Controllers/WorkScheduleController.cs:27–85` | Có thể chọn tới 365 ngày và toàn bộ nhân viên; điều kiện Configuration.Contains DispatchJson có thể kéo lịch quá khứ ngoài lookback rồi lọc Intersects/ShiftRules ở memory. Không phân trang nhân viên. | Giới hạn/virtualize vùng hiển thị, batch nhân viên; xem xét projection và predicate thời gian tương đương trước materialization. | Cao với ca qua đêm/điều động và quyền chi nhánh. Giảm số dòng nạp theo viewport; hiện 376 lịch nên chưa có số đo tác động. Không tự thay schema JSON. |
| 9 | P2 | Bootstrap JS blocking trong head và CSS chức năng toàn cục: `Views/Shared/_Layout.cshtml:27–40,159–163` | bootstrap.bundle CDN không defer/async ở head, có thể chặn parser; CSS work-management 22.613 byte chưa nén được tải mọi trang. CDN còn có CSS Bootstrap/icons và font icon. | Đo waterfall; cân nhắc defer cùng thứ tự dependency/section scripts, CSS theo trang, tài nguyên local khi có căn cứ mạng. | Trung bình: chuyển defer mà không đổi thứ tự section script có thể làm bootstrap chưa tồn tại. Chưa có waterfall để quy ra ms; 22.613 byte chỉ là kích thước file đĩa. |
| 10 | P2 | Sau mutation vẫn nạp lại cả trang: `wwwroot/js/work-task-editing.js:41,57`; `workspaces.js:96,117`; `workspace-customization.js:52`; `personal-attendance.js:106` | Một số thao tác AJAX rồi reload/navigation, trả lại chi phí authorization/layout/header/counters. Header còn polling 20 giây (`header-notifications.js:123`). | Sau khi giảm chi phí server, cân nhắc partial update từng phần được duyệt và điều phối polling theo visibility/focus/backoff. | Cao nếu UI giữ RowVersion/counter/quyền cũ; cần refresh dữ liệu có thẩm quyền từ server. Có thể tránh một GET đầy đủ mỗi thao tác phù hợp; chưa có ms đo. |

## 4. SQL Server: bằng chứng trực tiếp

Số dòng từ sys.partitions là metadata tại thời điểm đọc, không phải kiểm đếm transactionally consistent và không đo kích thước byte.

| Bảng | Số dòng |
| --- | ---: |
| AttendanceEvents | 52.327 |
| Wards | 3.321 |
| AttendanceEventResolutions | 1.820 |
| AuditLogs | 450 |
| WorkSchedules | 376 |
| AuthV2RoleGrants / AuthV2Permissions / AuthV2UserOverrides | 285 / 174 / 100 |
| Notifications | 69 |
| WorkRequestHistory / WorkTaskHistories | 34 / 40 |
| WorkRequests / WorkTasks / WorkWorkspaces | 14 / 8 / 0 |
| Employees / AspNetUsers | 5 / 5 |
| __EFMigrationsHistory | 67 |

Index đã xác nhận trong database:

- AttendanceEvents: PK Id; unique DeviceId+DeduplicationKey; BranchId+ReceivedAt+Id; Status+ReceivedAt+Id; ReceivedAt+Id; EmployeeId đơn. Chưa có index ghép EmployeeId+OccurredAt.
- WorkRequests: EmployeeId+StartsAt+EndsAt; BranchId+Status+Kind+Id; LeaveTypeId; PK Id.
- WorkSchedules: EmployeeId+WorkDate; BranchId+WorkDate; SeriesId+WorkDate; WorkShiftId; PK Id.
- WorkTasks: AssignedToEmployeeId+Status+DueAt; ParentTaskId+CreatedAtUtc; WorkspaceId+IsArchived+Status+DueAt; Visibility+BranchId+DepartmentId+DueAt; WorkProjectId+Status; các FK CreatedBy/Reviewer/Group và Code unique.
- Notifications: UserId+EventKey unique; UserId+DeletedAtUtc+IsPinned+SentAtUtc+Id; UserId+DeletedAtUtc+ReadAtUtc+Category. Header sort SentAtUtc/Id không cố định IsPinned nên chưa chắc tận dụng đầy đủ thứ tự index đầu; không ưu tiên thêm index với 69 dòng trước khi sửa N+1.
- AuthV2RoleGrants PK RoleId+PermissionId; AuthV2UserOverrides PK UserId+PermissionId; AuthV2UserScopes PK UserId. Các lookup theo tài khoản/vai trò có prefix phù hợp; tải lại cả catalog là vấn đề số lần gọi hơn là thiếu index.

Missing-index DMV trả về các gợi ý cho AttendanceEvents:

| Equality / inequality | user_seeks lịch sử | avg_user_impact của optimizer |
| --- | ---: | ---: |
| DeviceId / Status | 69 | 95,61% |
| Không có / Status, INCLUDE DeviceId | 30 | 89,55% |
| Status / Id, OccurredAt, INCLUDE DeviceEmployeeCode | 19 | 97,49% |
| Status / DeviceEmployeeCode | 9 | 91,91% |
| Kind / EmployeeId, OccurredAt, Status | 3 | 74,72% |
| EmployeeId, Kind / OccurredAt, Status | 2 | 98,40% |

Đây là ước lượng optimizer cho truy vấn lịch sử, KHÔNG phải % tăng tốc đã đo, không phải số request và không phải khuyến nghị tạo tất cả index. DMV có thể reset khi SQL khởi động, trùng lặp hoặc chỉ phản ánh mẫu nhỏ. Query Store hiện READ_WRITE; chưa đọc query text/plan hay số liệu latency từ Query Store. Không chạy DBCC, clear plan/buffer cache, cập nhật statistics hay thay cấu hình.

Nguy cơ scan/sort cần xác nhận bằng plan:

- Contains(keyword), ghép họ tên rồi Contains trong MyWork/Employee/schedule: thường không seek hiệu quả bằng B-tree với tìm giữa chuỗi. Không đề xuất full text hoặc đổi nghiệp vụ tìm kiếm trong audit này.
- WorkRequests Accessible dùng Union, nhiều OR theo scope và EXISTS workflow (`WorkRequestsController.cs:589–638,71–126`). Union có thể thêm distinct/sort/hash; phải giữ nguyên quyền và tính duy nhất. Personal list đã SQL paging PageSize+1, không tải tất cả rồi phân trang.
- WorkWorkspaceAccess và EF global scope kết hợp membership/participants/EXISTS; correlated Count trong projection không tự động là N+1: có thể là một SQL với subquery. Cần lấy SQL EF thật trước khi đổi JOIN hoặc thêm index.
- Paging OFFSET sâu phải đọc/bỏ nhiều dòng; list thông thường ít dữ liệu nên chưa ưu tiên keyset. Một số sort MyWork như name/progress chưa có tie-breaker Id; khi sửa cần bảo đảm thứ tự ổn định.
- Attendance/ManagedAttendance đã giới hạn trang; ManagedAttendance lấy punch/schedule/leave theo tập nhân viên của trang, không gọi riêng từng nhân viên. Không có bằng chứng N+1 tại luồng này.

Connection string trong appsettings được phân tích mà không xuất chuỗi bí mật: localhost, HRM_DB, Integrated Security, Pooling=True. SqlClient connection pooling được bật mặc định; không thấy chủ động tắt pool. AddDbContext (không phải AddDbContextPool) không đồng nghĩa thiếu connection pooling. Chưa đo wait pool/connection open/concurrent load nên không có cơ sở tăng Max Pool Size hoặc chuyển pooling DbContext.

## 5. Authentication, middleware và cache

- `Program.cs:103–106`: SecurityStamp ValidationInterval=Zero kiểm Identity mỗi request xác thực, có thể thêm user/role/claim SQL và tái tạo principal. Đây là yêu cầu bảo mật hiện hành, không đề xuất tăng interval đơn thuần. Đo trước; tối ưu truy vấn/cache request mà giữ thu hồi tài khoản/quyền kịp thời. P2 về hiệu năng, rủi ro bảo mật cao.
- `Program.cs:151–166`: authentication và authorization trước static assets; request asset có cookie có thể vẫn chịu chi phí xác thực. Chưa đo request assets/short-circuit nên không khẳng định mọi asset đều chạm SQL. Upload boundary phải luôn giữ kiểm quyền và `private,no-store` (`AuthorizationUploadBoundaryV2.cs:13–44`). Không áp cache công khai hoặc short-circuit chung cho /uploads.
- `DatabaseStartupMiddleware.cs:6–17`: đọc singleton status, không truy vấn pending migrations mỗi request. Kiểm database ở startup ảnh hưởng cold start, không phải vòng SQL lặp trên mỗi trang. Không có cơ sở bỏ kiểm startup.
- PermissionService nhiều Allows/GetScope không có nghĩa mỗi lần gọi đều đọc SQL: DI đăng ký `RequestAuthorizationStoreV2` scoped (`AuthorizationV2ServiceCollectionExtensions.cs:12`), dictionary theo user giữ Task snapshot. Identity/header/PermissionService có thể dùng chung cache; các `new EfAuthorizationStoreV2` trực tiếp là ngoại lệ cần rà soát. Không tuyên bố hệ thống chưa có cache.
- `ScopeSnapshotV2.Allows` (`AuthorizationEngineV2.cs:76`) Compile expression mỗi lần kiểm resource: chi phí CPU có thể tránh bằng logic tương đương hoặc delegate phù hợp sau profile; P3 hiện tại, không đáng ưu tiên trước N+1. Không bỏ kiểm scope.
- Ef store dùng Serializable để không lắp trạng thái từ nhiều phiên bản quyền (`EfAuthorizationStoreV2.cs:12`). Sidebar giữ transaction quanh cả quá trình build. Có nguy cơ giữ shared/range locks lâu khi cạnh tranh ghi; chưa có blocking/deadlock trace. Không tự đổi isolation hay bật snapshot DB.

Đánh giá cache đề xuất:

| Loại | Đánh giá và điều kiện an toàn |
| --- | --- |
| HTTP request | Ưu tiên cao; mở rộng tái sử dụng cơ chế scoped hiện có, theo userId, không dùng singleton chứa dữ liệu tài khoản. Xem lại scope suspension và trạng thái sau mutation cùng request. Không cache resource-allow chỉ theo permission code. |
| IMemoryCache danh mục | Có thể dùng cho catalog/cơ cấu ít đổi nếu đo thấy đáng kể. Cache projection nhỏ; invalidation sau transaction commit cho mọi đường sửa, gồm trạng thái active. Không cache tập dữ liệu đã lọc theo tài khoản dưới key chung. |
| Phân quyền xuyên request | Chưa khuyến nghị triển khai trong bước đầu. PolicyVersion tồn tại nhưng chưa chứng minh bao phủ employee active, liên kết tài khoản, role active, lockout, security stamp và mọi thay đổi liên quan. TTL đơn thuần không bảo đảm thu hồi quyền ngay. |
| Sidebar | Hiện snapshot trong một Build, nhưng Build chạy lại khi đổi trang. Trước hết dùng chung snapshot request. Cache xuyên request phải theo user/version/trạng thái cần thiết, và menu approval-inbox còn phụ thuộc assignment/pending queue thay đổi độc lập; không được dùng menu cache để quyết định quyền server. |
| Thông báo/riêng tư | Request cache visibleIds đã có, không giải quyết chi phí N+1 giữa request/polling. Không share IDs/count giữa user, không cache kết quả mở tài nguyên lâu khi quyền/ownership đổi. |
| Redis | Không có bằng chứng cần distributed cache; không đề xuất. |

## 6. Frontend, Razor và tác vụ nền

Layout được rà soát: Bootstrap 5.3.3, Icons 1.11.3 từ CDN, notifications/app-layout/sidebar/mobile/work-management CSS; mobile-lists và sidebar/date-range có defer; header-notifications ở cuối body; script trang qua RenderSectionAsync. Không thấy Bootstrap bundle bị nạp trùng ngay trong layout. Không thể kết luận thư viện không sử dụng trên toàn hệ thống chỉ từ layout; jQuery validation ở form có chức năng riêng, không nên xóa dựa trên tên file.

CSS local dùng asp-append-version là cache busting, không chứng minh Cache-Control của phản hồi thực tế. `MapStaticAssets` có cơ chế static assets của framework; không thấy AddResponseCompression/UseResponseCompression trong Program. Chưa kiểm output publish hoặc reverse proxy, nên chưa kết luận static không nén/không cache: proxy hoặc asset pipeline có thể làm việc này. Đo Accept-Encoding, Content-Encoding, ETag, Cache-Control và 304 trên bản Release trước. Giữ no-store cho dữ liệu riêng tư, không response-cache HTML cá nhân dùng chung.

`header-notifications-worker.js` phục vụ push/click, không có fetch handler hay Cache Storage; không phải service worker offline-cache trang. Có manifest không đồng nghĩa đã có PWA cache HTML. Không có bằng chứng stale PWA cache gây chậm. Worker push báo các tab để refresh; polling chỉ chạy khi tab hiển thị và có cờ chống refresh chồng trong một tab. Nhiều tab hiển thị vẫn có thể cùng poll. Mỗi tab nhìn thấy tạo khoảng 3 lượt count/phút, ngoài refresh khi mở dropdown/focus/push. Không tự tắt thông báo.

Razor layout đợi Sidebar Build ở dòng 8 và Header ViewComponent ở dòng 83; SQL các service này nằm trong thời gian thực thi ViewResult. Không nên gán toàn bộ ResultMs cho CPU Razor. Chưa có browser trace để xác nhận JS long task, layout thrashing, modal chậm do DOM hoặc script; các modal lookup dùng fetch nên còn chịu HTTP/authentication. Một số save redirect/reload có bằng chứng ở bảng top 10; không phải mọi thao tác đều reload (work-schedule có luồng load vùng dữ liệu).

Dashboard thực tế dùng `DashboardService.cs`, có aggregate/group/count, schedule và recent audit, không còn chỉ bộ đếm cố định như mô tả lịch sử. Dịch vụ dùng AsNoTracking cho nhiều query và PermissionService cached; có user profile lookup riêng (`DashboardService.cs:49`) có thể tái sử dụng projection request nếu tương đương. Không có số đo để xếp dashboard là nghẽn chính.

Các đường SQL chính được kiểm tra dùng async; không tìm thấy bằng chứng Thread.Sleep/.Wait()/GetAwaiter().GetResult() gây blocking trong các luồng ưu tiên. `.Result` của MVC context hoặc field kết quả công việc không phải Task.Result. BrowserPushStore có File.ReadAllBytes/WriteAllBytes đồng bộ (`BrowserPushStore.cs:105,137`), nhưng chưa chứng minh nằm trên critical path mọi lần chuyển trang. Export ClosedXML là CPU/bộ nhớ đồng bộ có chủ đích; chưa có dấu hiệu cần đổi trong đợt này.

Đa số query đọc ưu tiên đã AsNoTracking hoặc scalar/DTO projection (scalar/DTO không chứa entity vốn không cần tracking). Không thêm AsNoTracking đại trà cho entity cần sửa/audit. Details Include nhiều collection dù AsNoTracking vẫn có thể tốn JOIN. Count/Any không bị coi là thừa nếu phục vụ quyền/counter; chỉ gộp khi giữ nguyên ý nghĩa.

## 7. Kế hoạch đo tiếp theo, dùng công cụ hiện có

Repository đã có `Services/RequestPerformanceDiagnostics.cs` và công tắc `PerformanceDiagnostics:Enabled` trong Program; không cần tạo framework mới. Chỉ bật trên phiên Development localhost cấu hình Release được phép, kiểm bảo đảm không đăng ký writer Production. Không chạy host Production để benchmark vì có hosted service ghi dữ liệu. Tránh GET có side effect; không dùng đăng nhập/POST benchmark lên dữ liệu thật khi chưa xác định phạm vi an toàn.

1. Ghi commit/checkout, Release, môi trường, URL, role/scope và quy mô dữ liệu tổng hợp. Đo cùng một user đã xác thực, cùng filter/page cho WorkRequests Leave/Overtime personal/review, MyWork list/details/calendar, Employee, WorkSchedule Grid, Managed/PersonalAttendance, Home. Không ghi cookie/token/SQL parameter nhân sự vào báo cáo.
2. Lấy một lượt đầu process và ít nhất 20 lượt tuần tự sau warm-up; báo n/p50/p95/max. FirstForRoute chỉ là lần đầu gặp controller.action trong process, không chứng minh SQL/browser cache lạnh. Không xóa SQL cache hoặc restart Production để tạo cold run. Tách browser cache lạnh/nóng khỏi app/EF/SQL cache.
3. Dùng RequestPerf có sẵn lấy TotalMs/ActionMs/ResultMs/SqlCount/SqlMs; ghép request với route/thời điểm, chạy tuần tự để tránh lẫn log. Không coi TotalMs là client TTFB.
4. Giới hạn công cụ hiện có: TotalMs bắt đầu sau routing/startup middleware; Action filter không tách riêng cookie auth, authorization filter hay mọi filter khác. ResultMs gồm Razor, layout, ViewComponent, serialization/write response. SQL interceptor ghi thời gian thực thi command, chưa bao trùm đọc hết reader/materialization, mở connection, transaction begin/rollback, SQL từ connection ngoài DbContext hoặc lệnh lỗi. Không cộng ActionMs+ResultMs+SqlMs vì SQL là phần nằm trong các khoảng đó.
5. Chưa có timer riêng authentication/authorization/Razor thuần. Có thể dùng logging/tracing sẵn có trên phiên được phép; nếu cần thêm điểm đo tối thiểu thì trình duyệt phê duyệt trước sửa mã. Không suy ra auth bằng cách lấy Total trừ Action/Result rồi đặt tên chính xác.
6. Lấy SQL EF thực tế và Query Store/actual plan cho query chấm công và scope đắt nhất, kiểm rows/read/sort/seek/scan/waits. Không dùng DMV missing-index như kết quả thử index. Chỉ thử index hoặc thay query sau phê duyệt và có đường kiểm tra dữ liệu/quyền.
7. Thu HAR với cache bật/tắt và trace browser: document TTFB, proxy, DNS/TLS, CDN/font, images/uploads, waterfall nền, DOMContentLoaded/load và long tasks. So sánh cache nóng với cold trong cùng điều kiện mạng. Không lưu HAR chứa cookie/thông tin nhân sự chưa được làm sạch.

Sau mỗi tối ưu được duyệt, kiểm lại SuperAdmin/Admin/Employee, deny/dependency, OwnDepartment/OwnBranch/CustomBranches/Self, tài khoản vô hiệu hóa, thay đổi quyền, ownership, CSRF và RowVersion. Tiêu chí trước mắt là giảm query count được chứng minh mà không đổi tập bản ghi được phép; mục tiêu latency tuyệt đối chỉ đặt sau baseline. Không cộng các ước lượng ở bảng top 10 thành một tỷ lệ tăng tốc tổng.

## 8. Thứ tự triển khai đề nghị

Đợt đầu: baseline Release an toàn → batch/visibility thông báo và tái sử dụng snapshot request → đo lại. Đợt tiếp: plan/index chấm công và gộp MyWork counters → chi tiết task nhiều collection. Đợt sau: cây task, paging danh sách/grid, waterfall CDN, partial update và cache danh mục khi có nhu cầu dữ liệu thực tế. Index/migration, thay đổi cách tải giao diện hoặc cache xuyên request đều là đề xuất cần phê duyệt riêng theo phạm vi.

Không có thay đổi tối ưu nào được triển khai trong đợt audit này.
