# Nghiệm thu Quy trình duyệt — 04/12/2026

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Trạng thái mới nhất: cơ chế release sau Phase9 đã được triển khai và nghiệm thu trên database test/package thật; xem [nghiệm thu release](SOFTWARE_RELEASE_ACCEPTANCE_20261204.md) và [runbook/kích hoạt](SOFTWARE_RELEASE_RUNBOOK.md). HRM_DB chỉ đọc history/schema, chưa apply hoặc bật workflow production. Các đoạn “thiết kế chờ duyệt/binary chưa có cơ chế phát hành” phía dưới là lịch sử. Lỗi Subscribe theo requester đã được sửa, Notification suite hiện 34 PASS; ANY không đổi.

> Cập nhật tiếp theo: ba bộ test V1 từng FAIL đã được chuyển sang V2 và chạy hết **51/83/31 PASS, 0 FAIL, 0 SKIP**. Xem [bàn giao chuẩn hóa hồi quy](REGRESSION_AUTHORIZATION_V2_20261204.md). Các số FAIL phía dưới là lịch sử của lượt nghiệm thu workflow, không còn là trạng thái hiện tại của ba bộ test. Không triển khai lại workflow. [Thiết kế phát hành sau Phase9](AUTHORIZATION_V2_POST_PHASE9_RELEASE_DESIGN.md) đang chờ người dùng duyệt, chưa triển khai.

## Phạm vi và kết luận

Giữ quy tắc **ANY**: một người trong cấp duyệt xử lý là đủ; một người từ chối kết thúc đơn. Không viết lại chức năng đã hoàn thành. Lượt này bổ sung hộp thư có phân trang và bộ lọc; sửa phản hồi khi hết thời gian khóa hồ sơ; bổ sung và chạy kiểm thử trên mã cuối.

**Chưa đủ điều kiện go-live production.** Binary mới bị gate Authorization V2 Phase 9 từ chối vì khác AssemblyHash đã activation. Ba bộ test cũ ngoài solution còn lỗi do dùng API/giả định phân quyền V1; không được dùng kết quả cũ 160 PASS để thay cho lần chạy này.

Không kết nối/cập nhật HRM_DB, không chạy ứng dụng production/seeder, không áp dụng migration production. Không sửa ISUP Worker, không chạy Worker, không chạy lại cleanup/backfill Authorization V2, không sửa hash/journal, không commit/push/deploy. Gate review chỉ đọc bản sao kiểm thử hậu cleanup đã có sẵn.

## Thay đổi cuối

- `ApprovalInbox/Index`: bỏ `Take(200)`, đếm tổng bằng SQL, phân trang 25 đơn, thứ tự `CreatedAt DESC, Id DESC`, giới hạn số trang hợp lệ trước khi tính Skip. Tìm tên/mã nhân viên, lọc loại đơn, chi nhánh và khoảng ngày gửi. Khoảng ngày dùng giờ Việt Nam. Bộ lọc áp dụng sau điều kiện quyền và phân công hiện có; lựa chọn chi nhánh cũng lấy từ tập đơn được phép xem. Pager giữ các bộ lọc.
- Form GET có nhãn và trạng thái tổng/trang; giữ hành vi của bốn tab. Giá trị ngày/loại đơn/chi nhánh sai trả 400.
- `EmployeeChangeRequestsController`: bắt timeout/deadlock lúc lấy khóa trước phần xử lý ở cả workflow và nhánh legacy Approve/Reject; trả 409 tiếng Việt, không trả 500 hoặc ghi thay đổi.
- Bộ test mới: `WorkflowInboxAcceptance`, `WorkflowMigrationAcceptance`, `WorkflowGateAcceptance`, `WorkflowRegressionAcceptance`; bổ sung hồ sơ một cấp, từ chối hồ sơ, khóa hồ sơ trong `WorkflowAcceptance`. Runner hồi quy chỉ tạo database test mới trước khi kết nối.
- Edge/Playwright thực hiện POST cấu hình có antiforgery, reload kiểm dữ liệu lưu, form lọc hộp thư, điều hướng bằng tài khoản hạn chế. Khi HTTP 403 có body rỗng, Chromium có thể hiện trang lỗi riêng; script xác nhận response 403 rồi mở trang mới để kiểm UI hồ sơ được phép xem.

## Kết quả mã cuối

Build: `dotnet build NhatTanHRM.slnx -c Release --artifacts-path artifacts/approval-workflow/final-review -p:NuGetAudit=false --verbosity quiet` — **0 lỗi, 0 cảnh báo**, gồm website, Worker và các project trong solution. Tắt NuGet audit chỉ trên lệnh build, không đổi cấu hình dự án. `dotnet test` thoát 0 nhưng các project là console runner nên không coi đây là có thêm test PASS. `git diff --check` đạt.

| Bộ kiểm tra | PASS | FAIL | SKIP | Bằng chứng |
|---|---:|---:|---:|---|
| Workflow SQL/HTTP + migration + hộp thư | 274 | 0 | 0 | `artifacts/approval-workflow/acceptance.json`, `final-review-run.txt` |
| Edge desktop/mobile, cấu hình, quyền hạn chế | 22 | 0 | 0 | `visual-results.json`, `visual-log.txt`, PNG, `browser-errors.json` |
| Phase 9 Business | 375 | 0 | 0 | `regression-final-run.txt` |
| Phase 9 Authentication | 46 | 0 | 0 | `regression-final-run.txt` |
| Phase 9 Accounts | 14 | 0 | 0 | `regression-final-run.txt` |
| Phase 9 Notifications | 5 | 0 | 0 | `regression-final-run.txt` |
| Phase 9 Sidebar | 109 | 0 | 0 | `regression-final-run.txt` |
| Phase 9 Administration | 63 | 0 | 0 | `regression-final-run.txt`, `regression-final/suites.json` |
| Authorization V2 unit | 130 | 0 | 0 | `v2-unit.txt` |
| Authorization V2 SQL | 29 | 0 | 0 | `v2-sql.txt` |
| Release startup gate | 9 | 0 | 0 | `f5-release.txt` |
| Binary mới / gate Phase 9 trên clone hậu cleanup | 2 | 0 | 0 | `gate-review.json`, `gate-review.txt` |
| ISUP History unit, chỉ chạy parser/rules | 16 | 0 | 0 | `isup-regression.txt`; không khởi động Worker |

Số trong bảng là assertions thực chạy ở từng bộ, có các tình huống hồi quy chồng lặp; không phải số tình huống duy nhất. Không cộng các lượt 229/247/263/265/268 trước đó vào mã cuối. Bằng chứng dưới `artifacts/approval-workflow/`, trừ khi ghi khác.

Tổng các bộ hiện hành: **1.094 assertions PASS**, **0 FAIL trong các bộ hiện hành**, ngoài ra **3 bộ lịch sử FAIL** như bảng dưới; không diễn giải thành toàn kho không có FAIL. `artifacts/approval-workflow/final-evidence.json` đối chiếu số đếm, cùng database giữa SQL/HTTP và browser, cùng AssemblyHash trong ba bản DLL và gate review. Preview fixture đã dừng sau nghiệm thu; giữ nguyên database, dữ liệu fixture và artifact để đối chiếu, không DROP.

### Các bộ test cũ đã chạy nhưng FAIL

| Bộ | Kết quả thực tế | Giới hạn |
|---|---|---|
| `NhatTanHRM.AttendanceTests` | **FAIL build** | Tham chiếu API đã gỡ: `PermissionModuleAttribute`, `PersonalPermissionCatalog`, `PermissionMatrixGroups`, `PermissionService.MergedParentCode`. Log `regression-Attendance.txt`. |
| `NhatTanHRM.SchedulingTests` | **FAIL assertion**, dừng sau ca bảo vệ SuperAdmin PASS | Tạo `PermissionScopeSnapshot` theo giả định V1; ca “Phạm vi phân quyền khớp chi nhánh, bản thân và mặc định từ chối” không còn đúng. Log `regression-Scheduling.txt`. |
| `NhatTanHRM.WorkRequestNotificationTests` | **FAIL assertion**, dừng sau kiểm mã quyền Leave PASS | Ca “Duyệt theo quyền vai trò hoặc quyền riêng Leave” dùng giả định scope V1. Log `regression-WorkRequestNotification.txt`. |

Đây là **3 bộ FAIL**, không phải 3 lỗi chức năng workflow đã được tái hiện. Không sửa hay vô hiệu hóa assertions V1 để làm đẹp số PASS; cần chuyển các bộ này sang contract V2 trong nhiệm vụ hồi quy được duyệt trước khi tuyên bố toàn kho xanh. Hồi quy SQL/HTTP hiện hành Phase 9 kiểm nghiệp vụ, thông báo, lịch và quyền thực tế theo V2 đã PASS.

Các runner lịch sử Phase4/5/6/7, baseline, backfill và migration cleanup không chạy lại trong lượt này: đã được thay bằng hồi quy Phase9 hiện hành và có nhánh phục vụ quy trình triển khai/cleanup cũ. Không coi chúng là PASS mới. **SKIP thủ công: 2 nhóm**, PWA cài thật và push trên thiết bị thật; checklist phía dưới.

## Ma trận nghiệp vụ và Approved

| Loại | Đường workflow | Hiệu ứng chỉ ở cấp cuối | Nhánh không snapshot |
|---|---|---|---|
| Nghỉ | `WorkRequests.Decide` → `AdvanceAsync` → `WorkRequestFinalApprovalService.ApproveAsync` | LeaveQuantity, phút nghỉ theo lịch và dữ liệu phép theo rule hiện có | Rule legacy riêng; không dùng để bypass snapshot |
| Tăng ca | Cùng `WorkRequests.Decide`, phân biệt Kind | ApprovedStart/End/Minutes qua rule tăng ca; replay không nhân tác động | Giữ điều kiện Pending và quyền review; adjust chỉ khi đã Approved |
| Giải trình | `AttendanceExplanation.Decide` → `AdvanceAsync` → `AttendanceExplanationFinalApprovalService.ApplyAsync` | ApprovedCheckIn/Out, thông tin duyệt; cấp 1 vẫn Pending | `ApplyAsync` chỉ sau kiểm trạng thái/quyền và khóa đơn |
| Hồ sơ | `EmployeeChangeRequests.Approve` → `DecideWorkflow` → `AdvanceAsync` → `EmployeeChangeRequestFinalApprovalService.ApplyAsync` | Áp dụng trường/collection và chuyển file; lỗi hoàn tác DB và đưa file về pending | Khóa transaction Serializable, kiểm Pending, dùng cùng service cuối |

Đã tìm lại các phép gán Approved trong ba controller và đối chiếu final service. Bốn loại đơn hai cấp; một cấp và từ chối; tự duyệt/vượt cấp/người ngoài/CSRF; quyền tải minh chứng; replay; hồi quy legacy; tắt Enabled không bỏ qua snapshot đều có kiểm thử SQL/HTTP. Snapshot hai cấp không đổi khi sửa cấu hình nguồn. Race sử dụng HTTP đồng thời và DbContext/kết nối SQL riêng: approve/approve, approve/reject, approve/reassign; chỉ có một hành động thắng ở cấp đang chờ. Timeout giữ nguyên snapshot, trạng thái và hiệu ứng nghiệp vụ; Approve/Reject hồ sơ trả 409.

Không thay đổi ANY, không tự cấp quyền, không mở rộng phạm vi dữ liệu. SchemaReady cần giữ true sau khi đã có snapshot; Enabled chỉ điều khiển tạo snapshot cho đơn mới.

## Hai migration mới

1. `20261204075608_AddDepartmentApprovalWorkflows`: chạy Down rồi Up thật bằng SQL EF sinh ra, sau khi hạ migration mới hơn; kiểm DepartmentId, filtered unique index, check target, FK Restrict. SQL trực tiếp chứng minh chặn trùng default cơ sở, phòng ban và override nhân viên; chặn target vừa employee vừa department; chặn FK phòng ban không tồn tại; cho phép ba nguồn cùng tồn tại và lịch sử inactive. Dữ liệu probe rollback.
2. `20261204081048_AllowSystemWorkflowReassignment`: Down/Up thật cả trong chuỗi hai migration và riêng lẻ; kiểm nullability. Có audit người hệ thống thật thì Down bị chặn với SQL 51031, bản ghi audit giữ nguyên, không thay ActorEmployeeId bằng 0/nhân viên giả.

DB workflow tạo mới bằng EnsureCreated từ model V2, sau đó hạ hai migration và nâng lại theo đúng thứ tự, thực thi DDL thật trong transaction. Không chạy lại lịch sử cleanup, không coi đây là rehearsal migration history trên backup production. **Trước production vẫn phải rehearsal hai migration trên bản sao có cùng schema/history với production**, kiểm dữ liệu và backup/restore. Không dùng `dotnet ef database update` chung để vô tình chạy cleanup hoặc migration chưa review.

## Binary và deployment gate

`gate-review.json` ghi CurrentAssemblyHash/ActivatedAssemblyHash, source hash, registry hash và lý do startup từ chối. Hash DLL website trong ba đầu ra website/workflow runner/Phase9 runner đã đối chiếu bằng nhau. Registry hiện tại vẫn khớp registry activation đã lưu, nhưng binary khác hash nên **không tương thích activation đang có**.

Gọi gate startup thật `RestoreRehearsalAsync` trên clone test hậu cleanup `HRM_AuthorizationV2Test_20261204_bea66217`: bị từ chối đúng lỗi “DLL đang chạy khác bản activation”; audit/journal giữ nguyên. Release startup tests kiểm 9 tổ hợp environment/flag và không mở ngoại lệ Debug trong Release. Không sửa receipt, không tái bind journal, không tạo activation giả, không chạy lại cleanup.

Đây là PASS của việc bảo vệ gate, **không phải PASS cho triển khai binary mới**. Cần quy trình phát hành binary sau cleanup được review riêng, giữ nguyên chuỗi journal và bằng chứng quyền/schema, backup/restore, rollback và admission/drain. Nếu chưa có quy trình hỗ trợ binary sau cleanup thì dừng triển khai; không sửa hash cũ hoặc dùng lệnh cleanup cũ để vượt gate. Lệnh `--production-gates` cũ dành cho bước cleanup, không dùng làm lệnh phát hành module workflow mới.

## Checklist nghiệm thu thủ công và điều kiện production

- [x] Chuyển ba bộ test hồi quy lỗi thời sang V2; thực chạy 165 assertions PASS và 130 V2 unit PASS bổ sung. Không suy diễn mọi runner lịch sử trong kho đã được chạy lại.
- [ ] Rehearsal hai migration trên backup có đúng schema/history production; kiểm số dòng/băm dữ liệu, constraint/index, downgrade có system audit phải bị chặn; backup/restore đã xác minh.
- [ ] Review phát hành và activation cho đúng source/binary mới qua gate Phase9 sau cleanup, không sửa journal; xác minh restart/rollback. Chưa đủ bằng chứng thì không deploy.
- [ ] Đối chiếu từng chi nhánh/phòng ban/nhân viên và quyền View + Approve/Reject + Download; reviewer hoạt động, không tự duyệt, không lặp giữa hai cấp. Kiểm tài khoản thật theo phạm vi được cấp, không tạo đơn giả production.
- [ ] Chỉ bật SchemaReady sau schema sẵn sàng; bật Enabled từng loại sau nghiệm thu. Giữ ANY như người dùng yêu cầu.
- [ ] **PWA cài thật**: Android/Chrome và iOS/Safari trên HTTPS, cài từ trình duyệt, mở standalone đúng scope, kiểm đăng nhập/đăng xuất, timeline/hộp thư sau cập nhật; offline không báo duyệt thành công khi server chưa nhận; reconnect và thao tác lại không tạo duyệt trùng. Ghi thiết bị/OS/browser/build, thời điểm, kết quả và ảnh.
- [ ] **Push thật**: xin quyền theo thao tác người dùng, subscribe trên thiết bị thật; nhận đúng người/cấp hiện hành, một thông báo mỗi user/event; chuyển cấp, từ chối, hủy và chuyển người đóng thông báo cũ; người thay thế nhận đúng thông báo; người bị thu hồi quyền/người ngoài không xem được đơn/file khi bấm push; kiểm foreground/background, thu hồi quyền và unsubscribe. Ghi test case, người nghiệm thu và kết quả.

Các ca cài PWA/push thiết bị thật **chưa thực hiện**, không thay bằng kiểm manifest/metadata hay Edge headless. Không tuyên bố hoàn tất go-live chỉ từ build hoặc các số PASS.
