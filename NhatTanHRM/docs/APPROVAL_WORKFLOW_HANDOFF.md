# Bàn giao quy trình duyệt nhiều cấp

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Cập nhật release sau Phase 9 và chuẩn bị sử dụng thực tế

[Báo cáo mới](SOFTWARE_RELEASE_ACCEPTANCE_20261204.md) và [runbook triển khai/kích hoạt/hướng dẫn giao diện](SOFTWARE_RELEASE_RUNBOOK.md) là trạng thái hiện hành.

- Đã hoàn thiện release dùng chung: package ký, trusted verifier ngoài candidate, preflight/plan ký, backup/restore, migration allowlist, journal append-only, startup/restart/rollback, status/health và Development/test DB. Tái sử dụng V2, không writer cleanup mới, không bảng/hệ quyền deploy mới.
- **40 release + 13 published package + 274 workflow + 22 Edge + 612 Phase9 + 130 V2 unit + 29 V2 SQL + 51 Attendance + 83 Scheduling + 34 WorkRequestNotification + 9 startup + 16 ISUP History PASS**; build solution gồm Worker 0 lỗi/0 cảnh báo. Không cộng lại lượt nghiệm thu cũ.
- Lỗi Subscribe kiểm nhầm requester đã được sửa theo recipient, vẫn kiểm View/Approve/Reject đúng đơn; 3 ca V2 mới cho Notification. Không đổi engine/catalog/quy tắc ANY, không viết lại workflow.
- HRM_DB **chỉ đọc**: 56 migrations, cùng schema fingerprint với bản sao; thiếu đúng hai migration workflow. Rehearsal áp dụng thật và kiểm hash 83 bảng không đổi. Chưa backup/apply/migrate/seed/cleanup/backfill HRM_DB; chưa bật flag hoặc triển khai production.
- Package test `artifacts/software-release/candidate-reviewed-09623151`, version 2026.12.04.1, ký bằng khóa **test-only** ngoài Git; phải review/cài trust/khóa và nghiệm thu artifact production trước apply. Không sửa hash journal để mở gate.
- SKIP 3 nhóm: PWA cài thật, push thiết bị thật, host IIS thật (máy không W3SVC). Kestrel/Program từ package thật, Development không manifest và CLI đã thực chạy. Không sửa/dừng/khởi động Worker, không xóa database/dữ liệu.

Dừng trước mọi production mutation, chờ phê duyệt package/plan/hosting/secrets/backup. Sau apply và smoke mới SchemaReady=true, cấu hình reviewer/quyền rồi bật Enabled từng loại. Không báo workflow đã chạy production khi bước này chưa thực hiện.

---

## Cập nhật sau chuẩn hóa test và thiết kế phát hành

Ba bộ từng lỗi đã được chuyển sang Authorization V2: Attendance **51 PASS**, Scheduling **83 PASS**, WorkRequestNotification **31 PASS**; thêm **130 V2 unit PASS**; tất cả 0 FAIL/0 SKIP. Build solution gồm Worker 0 lỗi/0 cảnh báo. Chỉ sửa test, không triển khai lại workflow hoặc sửa mã ứng dụng. Xem [bàn giao hồi quy](REGRESSION_AUTHORIZATION_V2_20261204.md).

[Thiết kế phát hành phần mềm sau Phase9](AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md) đã viết để người dùng phê duyệt: manifest ký, release ledger append-only neo vào journal hậu cleanup, coordinator maintenance, gate verifier, backup/restore, rollback và DB rehearsal riêng. **Chưa triển khai thiết kế, chưa sửa runtime/gate/schema, chưa được phép production apply.** Không sửa hash/journal, không cập nhật HRM_DB, không sửa Worker.

Các đoạn “3 bộ FAIL” bên dưới là mốc nghiệm thu cũ, đã được xử lý bằng lượt chuẩn hóa test này. Điều kiện activation production và checklist PWA/push vẫn giữ nguyên.

---

## Bàn giao sau nghiệm thu mã cuối — 04/12/2026

Xem [báo cáo nghiệm thu và điều kiện production](APPROVAL_WORKFLOW_ACCEPTANCE_20261204.md) và phần mới đầu [tiến độ](APPROVAL_WORKFLOW_PROGRESS_20261204.md). Các mốc bên dưới là lịch sử.

- Đã bổ sung phân trang/bộ lọc hộp thư, bỏ giới hạn 200; sửa timeout khóa hồ sơ trả 409; giữ ANY.
- Kết quả thực chạy: **274 workflow SQL/HTTP/migration PASS; 22 browser PASS; 612 Phase9 regression PASS; 130 V2 unit PASS; 29 V2 SQL PASS; 9 startup gate PASS; 2 binary gate PASS; 16 ISUP History unit PASS**. Build solution gồm Worker: **0 lỗi, 0 cảnh báo**.
- **3 bộ test lịch sử FAIL**, không che giấu hoặc tính lại kết quả cũ: AttendanceTests còn API V1 không build; SchedulingTests và WorkRequestNotificationTests còn assertion scope V1. Chi tiết/log trong báo cáo. Không đồng nghĩa toàn kho đã xanh.
- Hai migration mới đã kiểm Down/Up thật và các constraint SQL trên database test. Không áp dụng HRM_DB; vẫn cần rehearsal từ backup có cùng schema/history production trước phát hành.
- **Gate Phase9 đang chặn binary mới đúng thiết kế** do hash khác activation cũ. Chỉ đọc clone hậu cleanup để kiểm gate, không sửa journal/hash, không cleanup lại. Cần quy trình triển khai binary sau cleanup được review; chưa có thì không deploy.
- PWA cài thật và push thiết bị thật **SKIP 2 nhóm**, có checklist. Không coi metadata/Edge headless là nghiệm thu thiết bị thật.
- Không sửa/khởi động ISUP Worker, không chạy seeder/website production, không bật flag thật, không commit/push/deploy. Không thay đổi các diff ngoài nhiệm vụ.

Phần còn lại trước go-live: xử lý test cũ theo V2 trong phạm vi được duyệt; rehearsal backup/migration; review phát hành binary qua gate hiện hành; xác minh quyền/cấu hình tài khoản thật; nghiệm thu PWA/push thủ công. **Không tuyên bố production-ready từ các số PASS.**

---

## Cập nhật quan trọng ngày 04/12/2026 — lưu trước khi hết limit

**Đọc [APPROVAL_WORKFLOW_PROGRESS_20261204.md](APPROVAL_WORKFLOW_PROGRESS_20261204.md) trước khi tiếp tục. Các mục lịch sử phía dưới không còn mô tả đầy đủ mã hiện tại.**

- Đã bổ sung cấu hình phòng ban, multi-type, audit/chuyển người bằng Authorization V2, khóa đồng thời, quyền minh chứng và hoàn thiện UI/timeline.
- Đã thực chạy **229 kiểm tra SQL/HTTP PASS**, **17 kiểm tra Desktop/Mobile/PWA metadata PASS**. Chưa nghiệm thu PWA cài thật hoặc push tới thiết bị thật.
- Bản mã cuối tại `artifacts/approval-workflow/verified` đã **build toàn bộ solution, gồm Worker: 0 lỗi/0 cảnh báo**. Có thay đổi cuối và assertion mới sau lần 229 PASS, **phải chạy lại nghiệm thu**, không xem kết quả cũ là nghiệm thu mã cuối.
- Hai migration mới: `20261204075608_AddDepartmentApprovalWorkflows`, `20261204081048_AllowSystemWorkflowReassignment`. **Không áp dụng HRM_DB, không bật flag thật, không sửa Worker trong nhiệm vụ workflow, không bỏ gate V2.**
- Giữ nguyên quy tắc hiện có: một người xử lý mỗi cấp (ANY), một người từ chối kết thúc đơn. Câu hỏi xác nhận đã gửi nhưng chưa có trả lời; không tự chuyển sang ALL.
- Chưa hoàn tất mục tiêu production; xem file tiến độ cho phần còn thiếu, artifact, preview đang chạy và lệnh tiếp tục. Không commit/push/deploy.

---

## Lịch sử bàn giao trước lượt 04/12/2026

## Trạng thái hiện tại

- Chưa áp dụng migration `20261203130000_AddApprovalWorkflows` lên database thật. Không chạy ứng dụng hoặc lệnh cập nhật migration với chuỗi kết nối thật.
- Working tree có nhiều thay đổi chưa commit từ các giai đoạn trước, bao gồm các phần ngoài workflow. Giữ nguyên các thay đổi đó; kiểm tra `git status` trước khi sửa.
- Model, mapping EF, migration, service snapshot và ba tab Branch đã được tạo. Chưa xem là hoàn tất chức năng.
- `WorkRequestsController` đã tạo snapshot cho đơn nghỉ/tăng ca khi cờ `ApprovalWorkflow:Enabled:<type>` bật và đã bắt đầu điều phối duyệt. Cờ `SchemaReady` chặn truy vấn bảng workflow khi schema chưa sẵn sàng.
- `AttendanceExplanationFinalApprovalService` và `EmployeeChangeRequestFinalApprovalService` đã được tách để endpoint Legacy gọi. Hai loại đơn này chưa nối vào workflow.
- Trong lượt tiếp tục này, đơn giải trình đã bắt đầu tạo snapshot khi bật cờ, điều phối approve/reject/cancel qua `ApprovalWorkflowService`, chỉ gọi service áp dụng công ở cấp cuối và cho người được phân công mở chi tiết/minh chứng. Chưa hoàn thiện Review list, timeline và test tích hợp; chưa bật cờ.
- Đơn nghỉ/tăng ca đã bổ sung hủy snapshot đang chờ, đóng thông báo cấp và giữ nhánh Legacy riêng. Chưa hoàn thiện danh sách chờ/đã xử lý, timeline và test tích hợp.
- Đơn thay đổi hồ sơ đã tạo snapshot trong transaction khi bật cờ và đã điều phối Approve/Reject bằng `ApprovalWorkflowService`. Dữ liệu hồ sơ và file chỉ được áp dụng ở cấp cuối; nhánh Legacy vẫn còn. `PermissionModuleFilter` cho phép người được phân công vào đúng đơn liên cơ sở. Đã có thông báo và timeline, nhưng chưa có danh sách được giao và test file/concurrency; chưa bật cờ.
- Đã bổ sung thông báo theo cấp và kết quả cho đơn thay đổi hồ sơ; timeline chung đã gắn vào trang chi tiết nghỉ, tăng ca, giải trình và thay đổi hồ sơ. Danh sách `Review` của giải trình và `Index(review=true)` của nghỉ/tăng ca đã bắt đầu gộp các đơn được giao chính xác theo snapshot hiện tại. Chưa có danh sách "Tôi đã xử lý" riêng.
- Ba bộ console test hồi quy có kết quả: WorkRequestNotification 28 PASS, Scheduling 82 PASS, Attendance có PASS nhưng chưa đếm trong lần chạy này. Đây không phải test tích hợp workflow bốn loại đơn.
- Đã đếm lại Attendance: 50 PASS, tổng 160 PASS hồi quy. Build Release 0 lỗi/0 cảnh báo sau các thay đổi mới nhất. `dotnet test NhatTanHRM.slnx -c Release --no-restore` thoát 0 nhưng không báo test nào; các console test chạy riêng. Test tích hợp workflow vẫn phải viết và chạy.
- Branch đã có lọc tên/phòng ban/chức vụ/nguồn và endpoint thiết lập hàng loạt trong transaction. Chưa kiểm chứng UI tương tác thực tế hoặc test tự động.
- Database `HRM_ExplanationTest` ban đầu chưa có bảng `ApprovalInstances`; migration workflow đã được áp dụng riêng trên database kiểm thử này. Database thật chưa được cập nhật.
- Đã thêm `ApprovalInbox` dùng chung bốn loại đơn, gồm "Chờ tôi duyệt", "Tôi đã xử lý", badge chờ ở sidebar và form chuyển người duyệt. Endpoint chuyển yêu cầu quyền `ApprovalWorkflows.Edit` theo cơ sở, lý do bắt buộc, chỉ thay người ở cấp đang chờ, ghi `ApprovalActionLog` và `AuditLog`, chuyển thông báo. Chưa có test UI/SQL xác nhận các truy vấn này.
- Đã áp dụng migration `20261203130000_AddApprovalWorkflows` **chỉ trên HRM_ExplanationTest**, database được xác minh có 0 Employees và 0 WorkRequests trước đó. Database thật chưa được cập nhật. Bộ test SQL Server mới `NhatTanHRM.ApprovalWorkflowTests` chạy 18 PASS trên database này và rollback toàn bộ bản ghi test; kiểm tra bốn snapshot, một/hai cấp, nhiều người cùng cấp, ưu tiên cấu hình riêng, tự duyệt/vượt cấp, cấp cuối, từ chối, snapshot không đổi, chuyển người và RowVersion stale update. Chưa phải test HTTP/controller và chưa thử hai connection xử lý đồng thời.
- Panel Branch đã tính cảnh báo người duyệt không hợp lệ dựa trên tài khoản hoạt động và quyền nghiệp vụ hiện tại.
- Bộ test SQL Server hiện đạt **40 PASS** (bao gồm liên cơ sở, thiếu quyền, dữ liệu cuối cấp, không áp dụng hai lần, file, RowVersion); 160 PASS hồi quy trước đó. Người dùng yêu cầu bỏ qua các ca test bổ sung vì còn 25% limit. Build Release mới nhất 0 lỗi, 0 cảnh báo.
- Đã sửa service duyệt hồ sơ để áp dụng các `FieldKey` thực tế từ `MyProfile/RequestChange`: học vấn, liên hệ khẩn cấp, ngân hàng và các trường hồ sơ cá nhân/địa chỉ. Cập nhật bản ghi con theo ID để không tạo trùng. Endpoint Legacy Approve/Reject dùng transaction Serializable và khóa đơn; form chi tiết có anti-forgery và chỉ hiển thị nút theo quyền/snapshot.
- Các endpoint duyệt chặn thao tác khi cờ Enabled bật nhưng SchemaReady tắt. Sau khi dùng workflow trên database thật, giữ SchemaReady=true; Enabled chỉ điều khiển việc tạo snapshot cho đơn mới.
- Sửa lỗi hiển thị Branch/Edit: `CanViewWorkflow` không còn gộp với `SchemaReady`. Khi schema/flag chưa sẵn sàng, tab hiện đúng thông báo về migration và SchemaReady, không báo sai rằng SuperAdmin thiếu quyền. Build Release sau sửa 0 lỗi/0 cảnh báo.
- Danh sách Branch/Index: bấm cả hàng hoặc tên chi nhánh sẽ mở Edit; Enter/Space trên hàng cũng mở. Nút Edit/Delete giữ hành vi riêng. Script tìm kiếm và click đã chuyển sang `wwwroot/js/branch-list.js`. Build Release sau sửa 0 lỗi/0 cảnh báo.

## Chưa xác nhận / còn rủi ro

- Chưa có test HTTP thật cho Branch modal, thiết lập hàng loạt, `ApprovalInbox`, các controller và notification; chỉ có build và test service/SQL. Chưa kiểm chứng hai kết nối duyệt/từ chối đồng thời thực sự; test RowVersion là hai DbContext dùng chung transaction.
- Chưa kiểm tra trực quan trên điện thoại. Chưa rà toàn bộ quyền tải file pending hồ sơ và các đường truy cập Legacy ngoài những action đã sửa.
- Chưa bật bất kỳ `ApprovalWorkflow:Enabled:<type>` nào trong cấu hình; database thật chưa có migration nên không được bật. Không báo chức năng hoàn thành triển khai thực tế trước khi kiểm thử các điểm này.
- Build Release gần nhất thành công với 0 lỗi, 0 cảnh báo. Các test workflow bắt buộc chưa được viết và chạy đủ.

## Việc còn lại

1. Hoàn thiện vòng đời đơn nghỉ/tăng ca, đặc biệt hủy đơn workflow, quyền xem sau khi xử lý, danh sách chờ/đã xử lý, timeline, thông báo và chống gọi endpoint Legacy để bỏ qua cấp.
2. Nối giải trình chấm công và thay đổi hồ sơ vào `ApprovalWorkflowService`, bảo toàn transaction và file vật lý.
3. Hoàn thiện tab Branch: lọc, modal, thiết lập hàng loạt, cảnh báo cấu hình, cảnh báo thay đổi chưa lưu và giao diện di động.
4. Chuyển người duyệt tồn đọng có lý do và audit.
5. Rà migration, snapshot, flag; kiểm thử thực tế bốn loại đơn, concurrency, phân quyền liên cơ sở và hồi quy. Không bật flag cho loại chưa hoàn tất.

## Kiểm tra an toàn

- Chỉ dùng database kiểm thử đã xác minh nếu cần kiểm thử SQL Server; không cập nhật database thật.
- Không commit, push hoặc triển khai khi chưa được yêu cầu.

## Tạm dừng theo yêu cầu ngày 2026-12-03

- Người dùng yêu cầu tạm dừng phát triển workflow nhiều cấp. Giữ nguyên các phần workflow đã triển khai và không bật feature flag. `ApprovalWorkflow:SchemaReady` và các cờ `ApprovalWorkflow:Enabled:*` vẫn không được bật trong `appsettings.json`. Không áp dụng migration lên database thật.
- Chuyển sang sửa phân quyền: ma trận hiển thị Học vấn cùng Quản lý thông tin nhân viên và Loại hợp đồng cùng Quản lý hợp đồng. `PermissionService` chấp nhận quyền cha tương ứng cho quyền con cùng thao tác, nhưng vẫn giữ quyền con đã cấp riêng và tôn trọng quyền từ chối trực tiếp. Không chuyển đổi hoặc xóa bản ghi quyền cũ.
- Tổng quan cá nhân đã là mục mặc định cho tài khoản hoạt động qua `Home/Index` và `PersonalSpaceAccess`; Tổng quan quản lý vẫn yêu cầu `Dashboard.Manage` để bảo toàn phạm vi dữ liệu. Sidebar chỉ hiện các trang danh sách chưa lọc theo phạm vi khi có phạm vi toàn công ty; tài khoản được cấp mọi thao tác nhưng chỉ có phạm vi chi nhánh/phòng ban vẫn không thể mở các danh sách này. Cần bổ sung lọc dữ liệu phía controller trước khi mở rộng sidebar cho phạm vi đó.
- Cơ chế người duyệt đích danh trong `PermissionModuleFilter` và snapshot workflow không thay đổi.- Kiểm tra sau sửa quyền: Attendance console 51 PASS (bao gồm kiểm tra nhóm quyền mới); workflow SQL Server 40 PASS trên `HRM_ExplanationTest`, toàn bộ dữ liệu test rollback; build `dotnet build NhatTanHRM.slnx -c Release --no-restore` đạt 0 lỗi, 0 cảnh báo. Lần chạy Attendance có cảnh báo NU1900 khi NuGet kiểm tra lỗ hổng qua mạng, không phải lỗi build. Không chạy toàn bộ 200 ca test.
- Chưa thể coi lỗi sidebar theo phạm vi hẹp là đã giải quyết hoàn toàn: các trang danh sách như Employee/Index hiện truy vấn toàn bộ dữ liệu, nên `SidebarService` cố ý chỉ cho link mở khi phạm vi toàn công ty. Cần lọc truy vấn và kiểm tra phạm vi ở controller trước khi hiện link cho quyền chi nhánh/phòng ban. Không tự nâng phạm vi hiện có lên toàn công ty.
## Điều chỉnh phân quyền sau phản hồi

- Học vấn và Loại hợp đồng **không còn dòng/checkbox quyền riêng** trong ma trận vai trò, ma trận tài khoản và bản xem trước. Khi lưu, các quyền con cũ không nằm trong tập bị xóa nên bản ghi và phạm vi đã cấp được giữ nguyên. Endpoint quyền con chấp nhận quyền cùng thao tác của `Employees` hoặc `Contracts`; quyền từ chối trực tiếp trên quyền con vẫn có hiệu lực.
- `Dashboard.Manage` **không còn dòng quyền riêng**. Tổng quan quản lý mặc định mở cho tài khoản hoạt động có ít nhất một quyền quản lý hiệu lực và phạm vi quản lý toàn công ty/chi nhánh/phòng ban; DashboardService tiếp tục lọc số liệu theo phạm vi. Tổng quan cá nhân vẫn mặc định cho tài khoản hoạt động. Bản ghi quyền Dashboard cũ được giữ nguyên.
- Kiểm tra lại sau điều chỉnh: Attendance console 51 PASS, workflow SQL Server 40 PASS trên database test (rollback), build Release 0 lỗi/0 cảnh báo. Không áp dụng migration lên database thật, không bật workflow.
## Đính chính Tổng quan

- Phản hồi mới nhất: chỉ bỏ quyền `Dashboard.View` của **không gian cá nhân** khỏi ma trận; `Dashboard.Manage` của **không gian quản lý** phải giữ để cấp/thu hồi bình thường. Đã hoàn tác logic tự cấp Tổng quan quản lý và đưa `Dashboard.Manage` trở lại tập quyền quản lý chỉnh sửa được.
- Tổng quan cá nhân là chức năng mặc định cho tài khoản hoạt động. Thanh điều hướng di động hiện dựa vào trạng thái tài khoản thay vì `Dashboard.View`; sidebar desktop đã có hành vi mặc định. Bản ghi quyền cũ vẫn được giữ.
