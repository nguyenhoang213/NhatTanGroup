# Tiến độ module Quy trình duyệt — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Mốc cuối: release đã nghiệm thu, chờ production apply

Xem [SOFTWARE_RELEASE_ACCEPTANCE_20261204.md](SOFTWARE_RELEASE_ACCEPTANCE_20261204.md) và [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md). Thiết kế release đã được phê duyệt và triển khai; không còn chỉ là đề xuất. Dùng journal/audit V2 hiện có, không chạy cleanup lại.

- 40 release, 13 package publish, 274 workflow, 22 Edge, 612 Phase9, 130 V2 unit, 29 V2 SQL, 51 Attendance, 83 Scheduling, 34 Notification, 9 startup, 16 ISUP History PASS. Build toàn solution/Worker 0 lỗi/0 cảnh báo. Số chi tiết và artifact trong báo cáo; các mốc cũ dưới đây là lịch sử.
- Đã kiểm HRM_DB bằng SELECT history/schema: 56 IDs, thiếu chính hai migration workflow, fingerprint khớp baseline copy. Áp dụng trên copy, 83 bảng giữ nguyên data hashes; đã backup/restore/restart/rollback test và package thật. HRM_DB chưa được thay đổi, không bật flags.
- Giữ ANY và ưu tiên Nhân viên → Phòng ban → Chi nhánh. Workflow không viết lại. Sửa duy nhất thêm lỗi Subscribe V2 theo recipient, 3 test nhận/chặn push ở cấp quyền, chưa thay nghiệm thu delivery thật.
- SKIP PWA cài thật/push thiết bị thật/IIS thật; Kestrel và Development đã chạy. Không sửa hoặc tác động Worker, không xóa dữ liệu/database, không commit/push/deploy production.
- Còn bước được người dùng phê duyệt: production signing/trust/hosting/secrets, fresh preflight/backup/restore/apply, smoke, SchemaReady + reviewer config + Enabled từng loại. Runbook có lệnh cụ thể, rollback và hướng dẫn giao diện. Package hiện dùng khóa test, không cài khóa test làm trust production.

---

## Sau chuẩn hóa hồi quy V2 và thiết kế release

- Ba bộ test từng FAIL đã chạy hết sau chuyển contract V2: Attendance 51 PASS, Scheduling 83 PASS, WorkRequestNotification 31 PASS; 0 FAIL/0 SKIP. Giữ mục tiêu nghiệp vụ và thêm kiểm fail-closed/phạm vi phòng ban trong chi nhánh. V2 core 130 PASS; solution gồm Worker build 0 lỗi/0 cảnh báo.
- Chỉ sửa test và tài liệu, không triển khai lại workflow. Không truy cập HRM_DB, sửa Worker, journal/hash hay deployment gate.
- [Bàn giao hồi quy](REGRESSION_AUTHORIZATION_V2_20261204.md) ghi mapping assertions, lệnh và log thực chạy. Những dòng “3 bộ FAIL” bên dưới là lịch sử đã được xử lý.
- [Thiết kế release sau Phase9](AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md) **chờ người dùng phê duyệt trước triển khai**. Chưa thêm release writer, ledger, CLI, migration hoặc sửa startup. Vẫn cần approval riêng trước production.

---

## Nghiệm thu tiếp tục — mã cuối ngày 04/12/2026

Đọc [báo cáo nghiệm thu cuối](APPROVAL_WORKFLOW_ACCEPTANCE_20261204.md) trước các mục lịch sử bên dưới.

- Hoàn thiện hộp thư: phân trang SQL 25 đơn, bỏ giới hạn 200; tìm tên/mã nhân viên, lọc loại đơn/chi nhánh/khoảng ngày Việt Nam; giữ điều kiện quyền và phân công. Test 206 đơn đến trang 9, giữ bộ lọc và chặn người ngoài.
- Sửa lỗi timeout khóa hồ sơ có thể trả 500 trước khối catch: Approve/Reject trả 409, không thay dữ liệu. Giữ **ANY theo yêu cầu rõ ràng của người dùng**.
- **274 workflow SQL/HTTP/migration PASS**, **22 Edge desktop/mobile PASS**, **612 Phase9 regression PASS** (375 business, 46 auth, 14 accounts, 5 notifications, 109 sidebar, 63 admin), **130 V2 unit PASS**, **29 V2 SQL PASS**, **9 Release startup gate PASS**, **2 binary gate PASS**, **16 ISUP History unit PASS**. Không cộng lại các lượt cũ. Browser kiểm POST lưu cấu hình + reload, quyền hạn chế, 0 lỗi JavaScript.
- **3 bộ test cũ FAIL**: AttendanceTests không build do API V1 đã gỡ; SchedulingTests và WorkRequestNotificationTests dừng ở assertion scope V1. Đã ghi log và giới hạn trong báo cáo; không tuyên bố toàn kho xanh hoặc dùng lại 160 PASS cũ.
- Hai migration đã Down/Up thật theo thứ tự trên DB test, kiểm constraint/index bằng SQL, dữ liệu inactive/ba nguồn, downgrade bị chặn khi có audit hệ thống. Chưa thay thế rehearsal trên backup có schema/history production.
- Build cuối `artifacts/approval-workflow/final-review`: toàn solution gồm Worker **0 lỗi/0 cảnh báo**. Không sửa Worker hay chạy Worker. `dotnet test` thoát 0 nhưng không được tính thêm PASS cho console runner.
- Gate startup thật trên clone test hậu cleanup từ chối binary mới đúng lỗi AssemblyHash, registry khớp, journal/audit không đổi. **Chưa thể triển khai bằng activation cũ**; cần quy trình phát hành sau cleanup được review riêng. Không sửa hash journal, không tái chạy cleanup, không bỏ gate.
- **SKIP 2 nhóm thủ công**: cài PWA thực và push thiết bị thật; có checklist nghiệm thu. Các runner triển khai/cleanup/backfill lịch sử không chạy lại. Không truy cập HRM_DB, không bật flag production, không commit/push/deploy.

Bằng chứng cuối: `artifacts/approval-workflow/acceptance.json`, `final-review-run.txt`, `visual-results.json`, `regression-final-run.txt`, `gate-review.json`, `v2-unit.txt`, `v2-sql.txt`, `f5-release.txt`, `isup-regression.txt`, `final-build.txt`. Trạng thái go-live vẫn **chưa sẵn sàng** do gate/activation và điều kiện production nêu trong báo cáo.

---

Các phần dưới đây là mốc lưu trước lượt nghiệm thu cuối, không dùng các số đếm cũ thay cho kết quả trên.

## Trạng thái tiếp tục

Người dùng yêu cầu lưu tiến độ khi gần hết limit. **Chưa hoàn tất nghiệm thu production; không được báo hoàn thành toàn bộ module chỉ từ build.**

- Đã chạy **229 kiểm tra SQL/HTTP PASS** trên `HRM_AuthorizationV2Test_20261204_379d9952`; **17 kiểm tra trình duyệt PASS** trên cùng fixture.
- Build cuối: `dotnet build NhatTanHRM.slnx -c Release --artifacts-path artifacts/approval-workflow/verified -p:NuGetAudit=false --verbosity quiet` — **0 lỗi, 0 cảnh báo**, gồm website và Worker. Chỉ tắt audit NuGet ở lệnh build vì môi trường không truy cập NuGet; không đổi cấu hình audit của dự án.
- Có các thay đổi sau kết quả 229/17: bổ sung conflict/lock timeout và khóa cấu hình; thêm timeline phía người gửi hồ sơ; thêm assertions snapshot không đổi và race approve/reject, approve/reassign. **Cần chạy lại nghiệm thu trên binary verified** trước khi cập nhật số PASS.
- Không truy cập/cập nhật/migrate HRM_DB trong công việc workflow này. Không khởi động/dừng/sửa ISUP Worker. Các diff Worker đang có là từ nhiệm vụ ISUP trước và phải giữ nguyên.
- Không bật SchemaReady/Enabled thật, không sửa migration lịch sử, không bỏ gate V2, không commit/push/deploy.
- Quy tắc hiện tại giữ nguyên **ANY: một người trong cấp duyệt là đủ; một người từ chối kết thúc đơn**. Đã hỏi người dùng để xác nhận nhưng chưa có trả lời; không tự chuyển sang ALL.

## Kiểm kê và thay đổi

| Chức năng | Kết quả |
|---|---|
| Snapshot hai cấp và bốn loại đơn | Mã có sẵn đã tích hợp nhiều hơn tài liệu cũ; giữ lại, không viết lại nghiệp vụ |
| Cấu hình chi nhánh/nhân viên | Giữ; bổ sung phòng ban theo cặp chi nhánh–phòng ban; ưu tiên nhân viên → phòng ban → cơ sở |
| Nhiều người/cấp, cấp 2 tùy chọn | Giữ nguyên quy tắc ANY, chặn tự duyệt và người lặp giữa cấp |
| Multi-type/bulk | Thêm chọn nhiều loại yêu cầu trong cùng transaction; reset nhân viên/phòng ban về kế thừa; khóa theo chi nhánh |
| Quy trình thực tế từng nhân viên | Thêm nguồn phòng ban, loại chính người gửi khỏi danh sách hiệu lực, cảnh báo người duyệt thiếu quyền/không hợp lệ |
| Nghỉ/tăng ca/giải trình/hồ sơ | Kết quả nghiệp vụ chỉ áp dụng cấp cuối; HTTP thật đã kiểm, gồm legacy no-snapshot và snapshot không bypass khi tắt Enabled |
| Hộp thư | Giữ Chờ tôi duyệt/Tôi đã xử lý; thêm Đã duyệt, Đã từ chối và feedback TempData |
| Chuyển người duyệt | Dùng đúng `ApprovalWorkflows.Reassign` ở resolver/controller/UI/service; khóa cùng request, kiểm scope instance, audit, thông báo người mới/cũ |
| SuperAdmin không gắn nhân viên | ActorEmployeeId nullable trong audit, giữ ActorUserId thật; không tạo employee giả |
| Người được phân công xem đơn/evidence | V2 exact-assignment theo snapshot, giữ chặn người ngoài. Eligibility yêu cầu View + Approve/Reject + Download nếu module có Download, không tự cấp quyền |
| Timeline | Trạng thái tiếng Việt, giờ Việt Nam, lý do/thời gian đổi người; bổ sung timeline phía người gửi hồ sơ `MyProfile/RequestDetails` |
| Desktop/Mobile | Sửa thiếu jQuery trước validation ở Branch; refresh mobile table sau AJAX; search lỗi có feedback, chặn submit khi không chọn loại yêu cầu/nhân viên |
| PWA/thông báo | Giữ manifest/layout/hệ thống thông báo. Đã kiểm metadata và không trùng notification user/event; chưa test cài PWA thực/push thiết bị thật |

Các action ghi Approved đã rà: WorkRequests.Decide, AttendanceExplanation.Decide, EmployeeChangeRequests.Approve. Đơn có snapshot đi qua workflow; các nhánh cũ chỉ xử lý đơn không snapshot. Enabled chỉ ảnh hưởng đơn mới; sau triển khai phải giữ SchemaReady=true khi có snapshot.

## Tệp chính

- `Services/ApprovalWorkflowService.cs`: ưu tiên phòng ban, eligibility V2, khóa config/request, giới hạn ý kiến, reassignment tài khoản hệ thống.
- `Models/ApprovalWorkflow.cs`, `Data/ApplicationDbContext.ApprovalWorkflow.cs`, snapshot EF.
- Controllers: Branch, ApprovalInbox, AttendanceExplanation, WorkRequests, MyProfile.
- Views: Branch/Edit, `_WorkflowPanel`, `_WorkflowRequestTypes`, ApprovalInbox/Index, `_ApprovalTimeline`, MyProfile/RequestDetails.
- Scripts: `branch-workflow.js`, `mobile-lists.js`.
- `tests/NhatTanHRM.AuthorizationV2.Phase9Tests/WorkflowAcceptance.cs`, `WorkflowLifecycleAcceptance.cs`, `BusinessHost.cs`, Program entry `--workflow-acceptance`.
- `tests/NhatTanHRM.Tests/ApprovalWorkflow` trước đây dùng entity V1 đã gỡ nên không build; chuyển thành entry chạy bộ nghiệm thu V2 dùng fixture Phase9. Không cộng lại 40 PASS cũ. Đã thêm test project này và Worker vào solution.
- `tools/approval-workflow/visual_check.py`: Edge headless/Playwright, chỉ host loopback và database test.

## Bằng chứng đã thực chạy

`artifacts/approval-workflow/acceptance.json`, `acceptance-final-log.txt`: **229 PASS**.

- Runner đổi InitialCatalog sang tên test allowlist **trước khi mở kết nối**; không mở HRM_DB rồi đổi database. EnsureCreated từ model V2, không tái tạo quyền V1; interceptor chặn query bảng retired.
- HTTP/Kestrel/controller Razor thật, fixture auth riêng, anti-forgery thật. Hai handler đồng thời dùng DbContext riêng; hai kết nối SQL được kiểm.
- Bốn loại đơn hai cấp; một cấp nghỉ/tăng ca/giải trình; ANY nhiều người/cấp; kế thừa/reset employee/department/branch; bulk đúng cơ sở và multi-type transaction.
- Self/out-of-step/outsider/CSRF/revocation/old reviewer sau chuyển bị chặn; liên cơ sở xem đúng evidence và file pending.
- Duyệt cùng cấp đồng thời nghỉ/hồ sơ chuyển cấp một lần; replay cấp cuối không nhân tác động.
- LeaveQuantity/ApprovedMinutes/approved check-in-out chỉ xuất hiện khi hoàn tất cấp cuối.
- Hồ sơ gửi multipart thật: giữ file pending qua cấp 1; cấp cuối move + tạo document; replay không trùng. Lỗi sau move file: rollback transaction và đưa file về pending, vẫn chờ cấp 2.
- Reassignment lý do/audit; SuperAdmin không employee; notification không trùng user/event.
- Migration phòng ban Down/Up thật trong transaction database test, kiểm filtered index và dữ liệu nhân viên/chấm công không đổi; model/snapshot khớp. Chưa phải rehearsal migration history đầy đủ trên production backup.

`visual-results.json`, `visual-log.txt`, `browser-errors.json` và PNG: **17 PASS**, 0 lỗi JavaScript; desktop 1440/mobile 390, ba tab, search/filter, modal, optional level2, timeline/inbox, không tràn ngang, manifest standalone/scope và metadata. **ActualInstalledPwaTested=false**, không thử offline approval/push thật.

## Migration và điều kiện triển khai

Hai migration mới, **chưa áp dụng HRM_DB**:

1. `20261204075608_AddDepartmentApprovalWorkflows`: DepartmentId/FK Restrict, unique index có filter cho ba nguồn cấu hình, constraint không cho employee và department cùng một target.
2. `20261204081048_AllowSystemWorkflowReassignment`: ActorEmployeeId nullable. Down chặn nếu đã có audit tài khoản hệ thống; không tự điền 0/employee giả.

Không sửa `20261203130000_AddApprovalWorkflows` hoặc migration V2 lịch sử. Phải đối chiếu migration history thật khi triển khai để biết workflow nền còn thiếu hay không; tài liệu cũ 03/12 không còn là bằng chứng trạng thái schema hiện hành.

`docs/AUTHORIZATION_V2_PHASE9_PRODUCTION_RESULT.md` của nhiệm vụ trước báo cleanup đã triển khai. Lượt này không kiểm HRM_DB và không bỏ gate dựa vào tài liệu. Binary mới đổi AssemblyHash; production vẫn cần bằng chứng activation/deployment tương thích. **Không sửa journal hash, không chạy lại cleanup/backfill cũ.**

Go-live cần: nghiệm thu mã cuối; rehearsal migration mới trên bản sao có cùng schema/history production; backup/restore và review phát hành V2 binary mới; kiểm cấu hình/người duyệt/quyền View+Approve/Reject+Download; SchemaReady chỉ bật sau schema sẵn sàng và Enabled từng loại đã nghiệm thu; xác nhận quy tắc ANY nếu chưa thống nhất; nghiệm thu tài khoản thật/PWA/push theo quyền được cấp. Không tạo đơn giả trên production để thử.

## Tiếp tục tại đây

Binary mã cuối đã build, từ repository root chạy:

```powershell
dotnet artifacts/approval-workflow/verified/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite approval --serve-workflow *> artifacts/approval-workflow/acceptance-verified-log.txt
```

Tự tạo database test mới; chờ `WORKFLOW_ACCEPTANCE_PASS=...` và `WORKFLOW_PREVIEW_READY=...`, rồi ở terminal khác:

```powershell
python tools/approval-workflow/visual_check.py *> artifacts/approval-workflow/visual-log.txt
```

Script dùng dependency tại `artifacts/authorization-v2-phase9/python-deps`, Edge có sẵn và icon cache. SQL/Python/browser có thể cần chạy ngoài sandbox; không nhầm lỗi sandbox với sản phẩm.

Preview cũ lúc lưu:

- `http://127.0.0.1:57927/` — DB `HRM_AuthorizationV2Test_20261204_379d9952`, session tool 74958.
- `http://127.0.0.1:52787/` — DB `HRM_AuthorizationV2Test_20261204_1ab32792`, session 95176.
- Chỉ dừng đúng process fixture nếu cần, không dừng web/Worker của người dùng. Không DROP test databases/xóa working tree hàng loạt; giữ bằng chứng.

## Việc còn lại sau chạy lại mã cuối

1. Bổ sung assertion độc lập một cấp hồ sơ/từ chối hồ sơ nếu ma trận một/hai cấp × bốn loại cần phủ tuyệt đối; hai cấp/file/race/rollback hồ sơ đã có kiểm thật.
2. Browser submit cấu hình (HTTP POST đã kiểm, browser hiện mới search/filter/modal), read-only UI theo quyền hẹp, PWA cài thực.
3. Hộp thư còn giới hạn 200 đơn chưa có pager; đánh giá tải và bổ sung nếu cần trước production lớn.
4. Chạy lại conflict/lock failure/notification theo mã cuối, ghi tổng PASS thực mới; kiểm migration Actor nullable Down/Up riêng nếu cần đủ hai migration.
5. Không dùng giới hạn HTTP/PWA/production gate để tuyên bố go-live sẵn sàng khi chưa đủ bằng chứng.

Working tree ban đầu có F5 startup, TagHelper form thiết bị, Worker History/checkpoint, tài liệu Phase9 và nhiều test chưa commit. Có subscription BrowserPush thay đổi trong lúc web người dùng đang chạy; **không tự sửa/khôi phục file đó**. Không lưu secret vào docs/artifact; giữ nguyên mọi thay đổi ngoài workflow.
