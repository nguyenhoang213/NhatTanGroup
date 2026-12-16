# Giai đoạn 4 — quy trình xử lý công việc

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Trạng thái hiện hành đã tới GĐ8 ở mức nguồn/offline; tài liệu này giữ thiết kế giai đoạn lịch sử. Xem [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md) và [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Không tự kích hoạt hoặc áp migration.

## Thiết kế đã chốt và hiện thực trong nguồn — 05/12/2026

Người dùng đã trả lời **“chọn cả 3 đề xuất”**: một reviewer, không tự nghiệm thu, đánh giá 1–5 sao; việc chung do creator/owner/manager đủ quyền quyết định nhưng không tự duyệt yêu cầu; việc cá nhân do người tạo tự quản. Tiếp nhận/review mặc định tắt, checklist/con/kết quả và lý do hủy/mở lại mặc định bắt buộc. **Đã hiện thực nguồn, chưa apply migration/SQL/HTTP/UI thật; dừng GĐ4.** Các ghi chép “đang chờ D04/D05” phía dưới là lịch sử trước câu trả lời này.

### Mô hình thực tế

- Tái sử dụng WorkTask/Review/History/Participant/Notification; không dùng ApprovalInstance của đơn từ. Enum WorkTaskStatus cũ giữ nguyên. Chờ tiếp nhận = Todo + AcceptanceState.Pending; Accepted/Declined lưu riêng.
- WorkTask thêm WorkflowRulesJson nullable (snapshot Version1), AcceptanceState, CompletedDueAt nullable. Task cũ NULL snapshot dùng legacy rules: không tự bật acceptance/checklist/result mới, vẫn giữ điều kiện child/review đã có; no-self-review và bảo vệ chuyển trạng thái được kiểm trên thao tác mới.
- WorkWorkspaceSettings thêm 9 defaults: acceptance/review off; completed checklist/children/result/cancel reason/reopen on; deadline/description off. Settings chỉ lấy khi tạo task mới; snapshot hiện hành không bị diễn giải lại.
- Một bảng WorkTaskOperationalRequests dùng Kind Extension/Transfer/Reopen; Pending/Approved/Rejected/Withdrawn. Lưu lý do, deadline/assignee/status gốc, đề xuất, actor/time/note và RowVersion. Unique filtered index một yêu cầu Pending/task; FK Task và 4 Employee đều Restrict; checks kind/status/payload/decision.
- WorkTaskReview giữ một lượt mở, Rating 1–5 khi chấp nhận; trả lại bắt buộc nhận xét. Không tự tạo/bỏ qua lượt khi lịch sử mở bị thiếu/trùng. CompletedDueAt ghi deadline lúc hoàn thành; mở lại giữ facts cũ trong history rồi xóa facts completion hiện hành.

### Quy trình và quyền

- Tất cả status commands dùng WorkTaskWorkflowPolicy; không còn bảng transition cũ riêng trong resolver. Progress/SubmitResult không xử lý trước acceptance. Kanban/URL/POST không mở lại trực tiếp; 100% không tự Completed.
- Hoàn thành/gửi nghiệm thu kiểm checklist/con/kết quả theo snapshot và không còn operational request mở. Legacy review vẫn yêu cầu kết quả. Hủy/mở lại và từ chối đều kiểm lý do theo quy tắc. Canceled child được coi đã kết thúc; child archived không trở thành đường bỏ qua completion rule mới.
- Gia hạn do assignee gửi; chuyển giao do assignee hoặc người tổ chức đủ quyền gửi (hỗ trợ assignee nghỉ việc); mở lại do creator/assignee/người tổ chức đủ quyền gửi. Việc chung vẫn cần người quyết định khác requester. Nếu không có approver active, đủ V2 và Private ACL, request bị từ chối trước khi tạo, không tự cấp quyền đọc.
- Cá nhân: creator được tự quyết yêu cầu của task mình tạo, kể cả đang giao cho người khác; **không được tự nghiệm thu nếu đồng thời là assignee**. Shared creator/owner/manager không có ngoại lệ self-approval hoặc Private.
- Chỉ duyệt mới đổi DueAt/Assignee/Status. Quyết định kiểm lại current task + request versions, actor role/source ACL, deadline/assignee gốc, state hiện hành, target active/member/module access, Assign scope/capability. Tiến độ bình thường có thể tiếp tục khi request đang chờ; tiến độ mới không bị ghi đè. Task kết thúc/chờ nghiệm thu hoặc dữ liệu assignment/deadline đổi khiến proposal không hợp lệ.
- Transfer giữ ID/progress/result/checklist/file/comment/history, không tự thêm thành viên/đổi reviewer; không giao cho chính reviewer. Nếu snapshot yêu cầu acceptance, người mới nhận ở Todo/Pending; nếu không, giữ active state. Không transfer khi PendingReview.
- Resend acceptance có Edit/organizer guard. Reviewer reassignment có Edit AND Review, organizer/source edit capability, Assign target scope, reason, version, active/member/module checks; chỉ đổi designation, giữ submission/review history. Khi explicit reassign, kết thúc các participant Reviewer cũ khác người mới của đúng task, lưu IDs trước/sau trong history; không cleanup/backfill DB. Không self-review, không thay review đã kết thúc.
- Không sửa checklist/thêm child ở PendingReview/Completed/Cancelled; cần trả lại/mở lại trước. Chặn archive/move tổ chức có request mở; membership removal vẫn kiểm assignee/reviewer trách nhiệm chưa xong. Lưu trữ cả cây bằng bulk giữ lịch sử, không tự quyết pending requests.

### Tích hợp và kiểm chứng

Catalog workspace-4, registry endpoint-workspace-4.0, 240 declaration. Append 7 permissions163–169, explicit only; ReassignReviewer dùng Edit AND Review hiện có. Giữ engine, release verifier/keys, F5 DefaultConnection/localhost, Production và Worker.

Service sử dụng transaction Serializable/module application lock hiện có. Workflow request mutation được đưa vào cơ chế bump parent task version, kể cả reject/withdraw không đổi business fields. Notification cùng transaction, message generic, event keys theo task version/request ID; recheck recipient view/module/membership trước khi enqueue. Gửi acceptance/decline, pending review/rework/completed, yêu cầu/quyết định và reviewer mới; preference/reminder/background nâng cao vẫn GĐ7.

**873 PASS** thuần/offline (Workspace575 + Auth130 + Scheduling83 + Attendance51 + Notification34), **40 PASS** browser component mock (Workflow11 + Edit14 + Create7 + Customization8); build cuối 0 lỗi/0 cảnh báo. ApprovalWorkflow chỉ build, SQL suite không chạy. SQL/server transaction/HTTP/Razor thật vẫn NOT RUN. Migration `20261205033303_AddWorkTaskOperationalRequests` chưa áp; cả 4 readiness flags false. Source catalog migration vẫn bị release guard chặn chờ review cơ chế extension có ký.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

Trạng thái ngày 05/12/2026: đã bắt đầu rà mã và chuẩn bị thiết kế. **D04/D05 đang chờ người dùng trả lời; chưa chọn chính sách nghiệm thu hoặc người duyệt thay người dùng.** Tài liệu này là đề xuất để chốt triển khai, không phải báo cáo đã hoàn thành.

## Phạm vi và giới hạn

Tiếp nhận, nghiệm thu/trả lại, gia hạn, chuyển giao, mở lại và điều kiện hoàn thành. Tận dụng WorkTask, WorkTaskReview, WorkTaskHistory, RowVersion, source ACL, module transaction/application lock và hệ thống thông báo hiện có. Giữ một WorkTaskId giữa Cá nhân và nguồn chung. Không dùng ApprovalInstance của đơn từ, không đổi numeric enum WorkTaskStatus, không viết lại Authorization V2, không thêm hosted service hoặc thay ISUP Worker.

Giữ nguyên toàn bộ thay đổi GĐ3 đang có trong working tree; không commit/reset/ghi đè. Mọi migration GĐ4 chỉ tạo trong nguồn sau khi chốt cấu trúc; không apply, không tạo DB test hoặc ghi fixture HRM_DB.

## Quyết định đang chờ

| Mã | Cần xác nhận | Phương án đề xuất, chưa được chọn |
| --- | --- | --- |
| D04 | Một/nhiều reviewer, ANY/ALL/thứ tự, tự nghiệm thu, đánh giá | Một reviewer, không assignee tự nghiệm thu, đánh giá 1–5 sao; nhận xét bắt buộc khi yêu cầu làm lại |
| D05-A | Duyệt gia hạn/chuyển giao/mở lại | Việc chung: creator hoặc owner/manager có quyền, không tự duyệt yêu cầu của mình; việc cá nhân tự tạo được tự quản. Mọi trường hợp vẫn qua V2 và Private ACL |
| D05-B | Tiếp nhận/nghiệm thu và điều kiện hoàn thành | Mặc định tiếp nhận/nghiệm thu tắt, chỉ áp mặc định mới cho việc tạo sau; checklist/con phải xong, yêu cầu kết quả, lý do hủy và lý do mở lại theo cấu hình đã chốt |

Không suy việc người dùng yêu cầu sang GĐ4 thành việc đã chọn một phương án cụ thể trong bảng. Không viết transition phụ thuộc các lựa chọn này trước khi nhận câu trả lời.

## Hiện trạng đã kiểm tra trong mã

- ChangeStatus hiện hỗ trợ Todo → InProgress → PendingReview → Completed và trả lại InProgress, dùng ReviewerEmployeeId và một WorkTaskReview mỗi lần gửi; chưa có tiếp nhận, gia hạn, chuyển giao.
- UpdateProgress có thể bắt đầu từ Todo khi tiến độ lớn hơn 0; đây là đường cần đặt guard tiếp nhận, không chỉ sửa nút Bắt đầu.
- ChangeStatus kiểm child chưa xong trước Completed, nhưng chưa có snapshot rule checklist/result ở cấp task.
- WorkTaskReview đã có Rating nullable; chưa có điều phối nhiều reviewer. Không tạo bảng trùng chức năng nếu chọn giữ một reviewer.
- Edit GĐ3 chỉ đổi assignee/reviewer trước khi bắt đầu; chuyển giao đang xử lý phải là command riêng, giữ dữ liệu con/checklist/file/comment/progress.
- WorkTaskRollup không đổi Status, bỏ qua parent đang nghiệm thu/đã xong; phải giữ nguyên nguyên tắc 100% không tự Completed.
- Bulk GĐ3 không có status operation; Kanban và mọi form trạng thái đều cần đi qua cùng policy GĐ4 phía server.
- Private/membership/revoke là guard trước quyền xử lý; vai trò owner/manager không tự có quyền duyệt việc riêng tư.

## Kiến trúc đề xuất

1. Một lớp policy thuần cho điều kiện chuyển trạng thái, hoàn thành, tiếp nhận, nghiệm thu và quyết định yêu cầu. Controller và endpoint resolver dùng cùng policy, tránh hai bảng transition lệch nhau.
2. Một service command dùng DbContext/PermissionService và transaction hiện có: load task từ nguồn được phép, kiểm quyền thao tác/quan hệ, kiểm version trong lock, kiểm policy, cập nhật task + lịch sử + yêu cầu + notification cùng transaction.
3. Snapshot quy tắc vận hành trên từng task khi tạo. Cấu hình workspace là mặc định, không được âm thầm thay đổi các task đang xử lý. Task cũ chưa có snapshot cần quy tắc tương thích tường minh, không backfill tự động.
4. Trạng thái tiếp nhận tách khỏi enum WorkTaskStatus hiện có; Chờ tiếp nhận ánh xạ vào Todo cho lưu trữ trạng thái chuẩn, kèm thuộc tính operational riêng. Bắt đầu/tiến độ/gửi nghiệm thu/hoàn thành đều phải kiểm tiếp nhận.
5. Lưu các yêu cầu gia hạn/chuyển giao riêng, có task ID, requester, thời gian, lý do, trước/sau đề xuất, trạng thái quyết định, người/thời điểm/nhận xét quyết định và token đồng thời. Không đổi DueAt/Assignee khi mới gửi.
6. Gia hạn lưu deadline gốc và deadline được duyệt; chuyển giao lưu assignee gốc/đích, kiểm lại membership/account/scope trước khi duyệt. Yêu cầu bị cũ khi dữ liệu nguồn thay đổi phải bị từ chối hoặc yêu cầu gửi lại, không ghi đè.
7. Khi chuyển giao được duyệt, quy trình tiếp nhận của người mới phải theo snapshot đã chốt; không xóa tiến độ/kết quả/checklist/tài liệu/bình luận. Trường hợp đang chờ nghiệm thu cần quy tắc rõ trước khi mở đường chuyển giao.
8. Nếu chọn một reviewer, tiếp tục dùng WorkTaskReview. Nếu chọn nhiều reviewer, thiết kế snapshot reviewer/ordering/decision bổ sung trước khi tạo migration; không dùng participant Reviewer như quyền duyệt ANY ngầm.
9. Quyền V2 mới append-only, DefaultEligible=false, không auto-grant. Danh mục mã cụ thể chỉ chốt khi biết quyền hành động và người duyệt. UI giữ panel/layout, chỉ hiện command thực sự được server cho phép.
10. Mở lại là command có lý do, giữ review/CompletedAt cũ trong history, ghi chu kỳ mới theo chính sách đã duyệt; không để Edit/Kanban/POST status bỏ qua điều kiện mở lại.

## Cổng kiểm tra bắt buộc

| Đường vào | Kiểm tra cần bổ sung |
| --- | --- |
| Create/Edit | Snapshot, reviewer hợp lệ, không sửa rule để bỏ tiếp nhận/nghiệm thu đang có; không đổi assignee bằng Edit sau khi bắt đầu |
| ChangeStatus/Kanban | Cùng transition policy, quyền/quan hệ hiện hành, tiếp nhận, yêu cầu còn mở, lý do, version |
| UpdateProgress | Không bắt đầu ngầm khi chưa tiếp nhận; không hoàn thành chỉ vì 100% |
| SubmitResult/Review | Đúng assignee/reviewer theo quyết định D04; có kết quả, checklist/con và rule snapshot; replay/concurrency |
| Extension/Transfer/Reopen | Đúng người gửi/người quyết định; self-approval theo D05; source/target hiện hành và quyền Private; không cập nhật trước khi quyết định |
| Membership removal/move/archive | Trách nhiệm chưa kết thúc và yêu cầu đang mở; không để đổi nguồn hoặc archive lách điều kiện |
| Notifications | Người nhận còn quyền xem; generic message nếu cần, event key chống trùng; không dùng notification để cấp quyền |

## Kiểm thử và dữ liệu

- SELECT lúc `2026-12-05 03:12:37 UTC`: HRM_DB vẫn 58 migrations, 5 task archived/private, 3 nhóm cá nhân, 1 link và 19 lịch sử; WorkTaskReview/attachments/comments/checklists/participants = 0. Bằng chứng: `artifacts/workspace-phase4-inventory-before.txt`. Đây là kiểm đếm, không là checksum toàn DB.
- Lập cross-product test cho actor/permission/membership/privacy/state/rules, test các đường status/progress/Kanban/bulk không đi vòng, reviewer replay, request stale và đua hai quyết định.
- Chạy policy/unit, model/snapshot, registry discovery, migration SQL offline và browser fixture không mạng/DB. SQL apply/rollback/transaction/HTTP/UI thật phải ghi NOT RUN nếu chưa được phê duyệt môi trường.
- Giữ release guard với AuthV2Permissions, package verification/keys và các readiness flags. Không bật cờ để né schema thiếu, không khởi động Production, không apply migration hoặc cấp quyền thật.

## Tiếp theo

Nhận ba câu trả lời D04/D05 → chốt ma trận transition và schema → triển khai từng lát cắt tiếp nhận/nghiệm thu/yêu cầu/mở lại → build/test an toàn mỗi lát cắt → cập nhật đủ năm tài liệu workspace và báo cáo. Không sang GĐ5.
