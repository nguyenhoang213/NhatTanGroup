# Thiết kế nâng cấp không gian công việc

## Thiết kế hiện hành sau tái cấu trúc

Giữ toàn bộ Workspace Phase0–8 và kiến trúc một WorkTaskId, membership/privacy, workflow, metadata, templates/recurrence, documents/notice/trash/report. Chỉ tháo lớp phát hành/kích hoạt: không release manifest/hash/receipt startup và không cờ từng Phase. Sau EF migration và cấp quyền đúng, chức năng hoạt động bình thường; Development không chạy Worker nền. Engine V2 và registry/resource guards giữ nguyên. Xem [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md) và [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md). Các thiết kế Phase bên dưới là hồ sơ lịch sử; phần nghiệp vụ vẫn có giá trị, các cổng release/readiness đã nghỉ dùng.


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Hiện hành sau Giai đoạn 8

Đã hoàn tất nguồn và kiểm chứng offline GĐ8 theo yêu cầu: tổng quan/báo cáo/filter/drilldown/Excel, D06 đã được người dùng đồng ý. Chi tiết kiến trúc, công thức, quyền và giới hạn tại [WORKSPACE_PHASE8_DESIGN.md](WORKSPACE_PHASE8_DESIGN.md); tổng trạng thái GĐ0–8 tại [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Tận dụng GĐ0–7, giữ giao diện/V2; không KPI/thưởng/lương. Registry263/catalog workspace-8, permissions172–174 không tự grant;9 migrations nguồn pending theo bàn giao,8 flags false, hai worker false. Build toàn solution0/0, offline2079/browser96; chưa SQL/HTTP/Razor/live push thật hoặc phát hành. Các mục GĐ7 trở xuống là lịch sử. Dừng sau GĐ8, không tự kích hoạt.

## Hiện hành sau Giai đoạn 7

Thiết kế bổ sung hiện hành tại [WORKSPACE_PHASE7_DESIGN.md](WORKSPACE_PHASE7_DESIGN.md): trash/restore giữ dữ kiện và ACL, tài liệu workspace private, sáu preference/channel cùng notice tập trung và reminder opt-in. Catalog workspace-7, registry endpoint-workspace-7.0/262 declarations; permissions170–171 không tự grant. Hoàn tất kiểm chứng nguồn offline1986 + browser86, chưa nghiệm thu vận hành. Bảy readiness flags và hai worker vẫn false; không apply8 workspace migrations nguồn pending theo bàn giao. Phần GĐ6 bên dưới là lịch sử.


## Hiện hành sau Giai đoạn 6

GĐ6 đã hiện thực nguồn theo yêu cầu người dùng: sao chép cây, mẫu/version bất biến, lịch định kỳ, occurrence/idempotency, audit và worker Production opt-in. Kiến trúc/policies/giới hạn tại [WORKSPACE_PHASE6_DESIGN.md](WORKSPACE_PHASE6_DESIGN.md); kết quả kiểm chứng ở [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md).

Sáu bảng mới và hai source migrations GĐ6 chưa áp. Registry255/catalog workspace-4 IDs1–169 giữ nguyên. Source ACL hiện hành và snapshot audience ceiling áp cho từng node; tạo instance kiểm quyền đích/Assign và hợp nhất workflow không giảm bắt buộc. Sáu readiness flags false, WorkRecurring.Enabled=false; không SQL/HTTP/Razor thật hoặc release. GĐ7 chưa bắt đầu. Các mục GĐ5 trở xuống là lịch sử, kể cả câu “chưa GĐ6”.

---

## Hiện hành sau Giai đoạn 5

GĐ5 đã hiện thực nguồn theo yêu cầu người dùng; thiết kế và các giới hạn tại [WORKSPACE_PHASE5_DESIGN.md](WORKSPACE_PHASE5_DESIGN.md). Trạng thái tùy chỉnh ánh xạ enum chuẩn, priority display, nhãn, 11 kiểu trường typed/version/default/required snapshot, dependency/cycle và List/Kanban/Lịch dùng source ACL hiện có. Không bypass acceptance/reviewer/reopen GĐ4, không mở rộng quyền Private.

Migration AddWorkspaceTaskMetadata chỉ tạo nguồn và SQL offline; **năm readiness flags false, chưa apply/test SQL hoặc Razor HTTP thật, chưa phát hành**. Registry245/catalog workspace-4 IDs1–169 giữ nguyên. Báo cáo và kiểm chứng hiện hành ở [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md). Những mục GĐ4 trở xuống là lịch sử, kể cả các câu “chưa GĐ5”; GĐ6 chưa bắt đầu.

---

## Giai đoạn 4 — quy trình xử lý đã triển khai trong mã nguồn

**Người dùng đã chốt cả ba đề xuất D04/D05; GĐ4 đã triển khai nguồn, chưa nghiệm thu SQL/HTTP/UI thật, chưa apply/phát hành. Dừng trước GĐ5.** Thiết kế chi tiết và các điều kiện tại [WORKSPACE_PHASE4_DESIGN.md](WORKSPACE_PHASE4_DESIGN.md).

| Phần | Hành vi nguồn GĐ4 |
| --- | --- |
| Tiếp nhận | Workspace default off, task snapshot; assignee accept/decline kèm lý do; organizer gửi lại. Pending dùng Todo + operational state, không đổi enum |
| Nghiệm thu | Một reviewer khác assignee; gửi → PendingReview → accept Completed hoặc rework InProgress. Rating1–5 khi accept, nhận xét bắt buộc khi rework; giữ mọi lượt |
| Hoàn thành | Snapshot checklist/con/kết quả; kiểm lại ở submit và accept; không có request mở. 100%/Kanban/Edit không bypass; hủy theo reason rule |
| Gia hạn | Request giữ DueAt; quyết định hợp lệ mới đổi, lưu trước/sau |
| Chuyển giao | Request/decision kiểm current actor/target/member/scope/version; giữ toàn bộ nội dung/progress/ID, reset acceptance của người mới nếu cần |
| Mở lại | Request có reason, creator/owner/manager đủ quyền quyết định; shared không tự duyệt, personal creator tự quản. Bỏ direct status-reopen, giữ old completion facts trong history |
| Reviewer thay thế | Edit AND Review + organizer/Assign scope/reason/version; không cấp quyền private tự động, giữ pending submission/history, giải phóng trách nhiệm reviewer cũ qua command có audit |
| Guard liên quan | Freeze checklist/child structure khi pending/closed; không archive/move để bỏ request đang mở; CAS cả task/request; không copy WorkTask |

Mỗi task lưu WorkflowRulesJson nullable; defaults workspace không thay task cũ. Task legacy giữ acceptance off, checklist/result theo cũ; review vẫn cần kết quả. WorkTask thêm acceptance/completion due snapshot; một bảng operational requests, không tái tạo review engine/ApprovalInstance. Policy chung được dùng ở resolver và command; service dùng module transaction/lock hiện có, không hosted work/Worker.

Giữ UI/sidebar/layout/panel; thêm quy trình trong Tổng quan, quality selector, request/decision forms, lookup người nhận/reviewer theo quyền, pending acceptance badge/kanban readonly. Nguồn vẫn đóng khi thiếu WorkflowReady cùng ba schema flags trước. Migration mới/chạy SQL thật/release cần phê duyệt riêng; không cấp grant, seed hoặc backfill.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Bắt đầu Giai đoạn 4 — chờ quyết định nghiệp vụ

Người dùng yêu cầu sang GĐ4. Đề xuất đang chờ chốt D04/D05 tại [WORKSPACE_PHASE4_DESIGN.md](WORKSPACE_PHASE4_DESIGN.md). Chưa tự chọn số reviewer/ANY/ALL/thứ tự/self-review, người quyết định gia hạn/chuyển giao/mở lại hoặc default rules. Tận dụng code GĐ3; không renumber enum hoặc dùng ApprovalInstance của đơn từ. Chưa triển khai transition phụ thuộc các câu trả lời.

---

## Giai đoạn 3 — hoàn thiện thao tác công việc (05/12/2026)

**Đã triển khai mã nguồn, chưa nghiệm thu vận hành SQL/HTTP/Razor thật.** Người dùng yêu cầu tiếp tục GĐ3; không có chấp thuận apply migration hoặc DB test. Dừng trước GĐ4.

| Hạng mục | Hiện thực GĐ3 |
| --- | --- |
| Tạo nhanh | Tận dụng modal/inline Create; chọn không gian, nhóm, assignee, deadline, priority; nâng cao có mô tả, người phối hợp/theo dõi, một reviewer, phương pháp tiến độ/trọng số. Đổi nguồn giữ nội dung/deadline, chọn lại người/nhóm theo nguồn; không mất draft khi lỗi phiên đăng nhập |
| Chỉnh sửa | Form Edit trong panel và trang riêng; dùng WorkTaskEditModel, chỉ gán trường cho phép. Sửa title/description/date/priority/progress method/weight; tổ chức assignee/participants/reviewer/privacy/group có kiểm quyền riêng. Không bind Status/Progress/CreatedBy/WorkProject từ request |
| Quyền theo trường | Edit code + source capability + quan hệ creator/assignee/collaborator hoặc source manager, sau khi qua ACL đọc. Đổi người/participant/privacy/group cần creator hoặc source owner/manager; giao target còn cần Assign scope và membership/quyền module của target |
| Chuyển nhóm/nguồn | Nhóm nguồn dùng quyền MoveTask và workspace version. Chuyển không gian dùng quyền MoveSpace mới, Edit, quyền Create ở đích, hai aggregate versions và task version. Chỉ chuyển root/cả cây, không copy IDs. Mọi descendant phải cùng nguồn, active và đủ ACL; mọi người liên quan phải hợp lệ ở đích. Sang Cá nhân chỉ khi actor tạo toàn cây; giữ toàn bộ dữ liệu chi tiết và liên kết cá nhân |
| Panel | Giữ panel phải, fullscreen; 6 mục Tổng quan/Con/Checklist/Trao đổi/Tài liệu/Lịch sử; AJAX edit/POST/refresh, dirty warning, giữ draft khi conflict, chống response cũ thắng response mới. URL trực tiếp có form/trang riêng và script tương ứng |
| Checklist/tài liệu | Sửa/sắp xếp/lưu trữ checklist; gỡ tài liệu bằng IsArchived, giữ file và metadata. Download chặn file archived; controller/resolver/counters/Details cùng lọc cờ. Task RowVersion bảo vệ các ghi chi tiết |
| Trao đổi | Chỉnh sửa bình luận của mình, ẩn bình luận của mình hoặc do creator quản lý; giữ lịch sử, không hard delete. Nhắc tên tối đa 20 người, lookup và POST kiểm quyền xem của từng recipient; notification dùng hệ thống hiện có, generic message và event key theo comment ID |
| Công việc con | Tái sử dụng WorkTask.ParentTaskId, root/tree validator giới hạn 8 tầng/1.000 task khi chuyển cây, chống cycle/missing parent/source mismatch. Create child giữ nhóm/nguồn, có mặc định người liên quan từ parent trong modal |
| Tiến độ tổng hợp | Thủ công/trung bình/theo trọng số dùng enum cũ. Rollup trong request transaction, từ dưới lên; không cập nhật Status/CompletedAt, không tự hoàn thành ở 100%. Không tổng hợp child có audience hẹp hơn parent hoặc legacy Shared chưa mapping. Bỏ qua parent archived/đang nghiệm thu/đã kết thúc |
| Hàng loạt | Chọn trên trang danh sách, tối đa 100 ID duy nhất + RowVersion. Priority, archive hoặc nhóm cá nhân. Kiểm toàn bộ lựa chọn trước khi đổi business fields; thất bại rollback toàn bộ. Archive đòi creator và chọn đủ descendants còn hoạt động; không có bulk status để bỏ nghiệm thu |
| Danh sách/báo cáo | Thêm số bình luận/tài liệu bên tên; counter không join gây trùng task. Báo cáo cơ bản lọc authorized leaves trong scope/khoảng thời gian, tránh tính lại tiến độ derived parent. Báo cáo nâng cao vẫn thuộc GĐ8 |

WorkTaskEditor là lớp kiểm/ghi dùng DbContext, PermissionService và transaction hiện có; WorkTaskEditingPolicy/TreePolicy là quy tắc thuần được gọi từ code thực; WorkTaskRollup không là hosted service và không đụng Worker. Resolver registry nhận các endpoint mới, engine Authorization V2 giữ nguyên. Kiểm RowVersion được lặp **trong action sau khi lấy module lock** để tránh quyết định trước lock bị cũ; EF token và serializable transaction tiếp tục bảo vệ commit. Upload mới chỉ được dọn file vừa tạo của chính request nếu transaction rollback, không xóa file cũ.

Chỉ đổi assignee trực tiếp khi Todo và Progress=0. Chỉ đổi quy tắc/reviewer khi Todo, Progress=0 và chưa có review history. Giữ một reviewer và các participant Reviewer cũ; không định nghĩa ANY/ALL/thứ tự/self-review mới ở GĐ3. Nhãn/custom fields thuộc GĐ5, copy/template thuộc GĐ6; không có nút giả cho các phần này. Tiếp nhận, gia hạn, chuyển giao đang xử lý, mở lại/quy tắc nghiệm thu nâng cao thuộc GĐ4.

Privacy NULL của task cũ được giữ nghĩa cũ khi edit; thay DefaultPrivacy không mở dữ liệu cũ. Chuyển sang nguồn chung giữ mức privacy hiện có, sang Cá nhân luôn Private. Overlay cá nhân chỉ sửa WorkPersonalGroupTask, không source group/TaskId. Progress aggregate chỉ lưu nếu người đọc parent cũng được xem child theo privacy/relationship, không tiết lộ private child qua progress.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Giai đoạn 2 — tùy chỉnh không gian, 05/12/2026

**Đã triển khai trong mã nguồn; chưa nghiệm thu vận hành hoặc phát hành.** GĐ2 được người dùng yêu cầu tiếp tục. GĐ1 và GĐ2 đều chưa áp migration lên HRM_DB; không mở rộng sang GĐ3.

| Phần | Hiện thực được bổ sung |
| --- | --- |
| Thông tin chung | Tên/mô tả/màu/biểu tượng hiện có; hiển thị chủ sở hữu/ngày tạo; chế độ mặc định list/kanban/calendar |
| Thành viên | Tái sử dụng thêm/loại/chuyển vai trò/chuyển chủ; tìm tại chỗ theo tên/mã; số việc phụ trách/hoàn thành/nghiệm thu trong dữ liệu nhìn thấy, chỉ khi có quyền báo cáo và scope phù hợp |
| Quyền thành viên | 12 cờ cấu hình; 10 cờ được nối vào chức năng hiện có. Chỉnh sửa đầy đủ và xuất dữ liệu bị vô hiệu hóa và server từ chối bật vì nghiệp vụ thuộc giai đoạn sau |
| Quyền riêng tư | Enum mới WorkTaskPrivacy Public=1/Restricted=2/Private=3, không thay numeric enum cũ. Settings.DefaultPrivacy chỉ làm mặc định khi tạo mới |
| Nhóm chung | Đổi tên/màu/thứ tự/thu gọn; thống kê số việc được xem và tiến độ trung bình việc lá; lưu trữ/khôi phục, không đổi/xóa task khi lưu trữ nhóm |
| Chuyển nhóm | Kéo thả trong không gian chung, server kiểm V2/membership/capability/ACL nguồn và phiên bản; chuyển cả cây công việc cùng nguồn. Từ chối nếu có con không đủ quyền/archived, khác nguồn, vòng lặp hoặc vượt giới hạn 8 tầng/1.000 việc. Không kéo riêng công việc con |
| Nhóm cá nhân | Giữ WorkPersonalGroupTask; kéo thả chỉ sửa phân loại cá nhân, không WorkGroup/Workspace/WorkTaskId. Archive/restore giữ liên kết; việc của nhóm archived hiện ở Chưa phân nhóm rồi trở lại sau restore |
| Tùy chỉnh cá nhân | Cột hiển thị/thứ tự/độ rộng, bộ lọc, chế độ xem theo user và không gian; WorkUserPreference cho Cá nhân, WorkWorkspaceUserPreference cho nguồn chung. Chín ID cột cố định, title đầu và bắt buộc, actions cuối; JSON có allowlist/giới hạn kích thước |
| Nhật ký | Workspace config/group có actor/time/before/after, personal group dùng AuditLogs; chuyển nhóm ghi riêng từng task. Workspace history không chứa IDs/nội dung task riêng tư; bộ lọc cá nhân không ghi vào log chung |

Ba mức hiển thị đều yêu cầu membership hiệu lực, tài khoản/nhân viên hoạt động và quyền hệ thống. Public cho thành viên được phép; Restricted thêm chủ sở hữu/quản lý vào những người liên quan; Private chỉ người được chỉ định, **không có ngoại lệ owner/manager/SuperAdmin**. WorkTask.Privacy nullable: NULL dùng Visibility cũ, không dùng DefaultPrivacy của không gian để diễn giải lại dữ liệu đã có. Create cũ gửi IsPrivate=true vẫn được bảo vệ khi chưa gửi Privacy mới.

Capability không cấp V2: quyền thao tác là V2 AND capability vai trò/thành viên AND ACL/quy trình task. Owner/manager bỏ qua các cờ dành cho thành viên thường nhưng vẫn phải qua V2 và Private ACL. Không tự cấp Configure/MoveTask; quản lý muốn cấu hình cần quyền Configure riêng. Quyền report áp dụng cả báo cáo và thống kê từng thành viên, với scope hệ thống.

Schema gate yêu cầu **cả** Workspaces:SchemaReady và Workspaces:CustomizationReady. Mã nguồn giữ cả hai false để tránh truy cập cột chưa tồn tại. Không lấy sessionStorage URL cũ để điều hướng lại từ tab Cá nhân. Group/task/tab/user preferences tiếp tục dùng token phiên bản; mutation transaction/application lock hiện có được tái sử dụng.

Chưa thay enum trạng thái, tiếp nhận/nghiệm thu/đơn từ, fields/labels/templates/recurrence, Worker, release verifier hoặc module nhân sự khác. Chưa có thao tác chuyển không gian hoặc sửa đầy đủ công việc ở GĐ2.

---

### Hồ sơ giai đoạn trước (để đối chiếu, không là trạng thái mới nhất)

## Cập nhật Giai đoạn 1 — 05/12/2026

Giai đoạn 0 đã được người dùng duyệt. Giai đoạn 1 đã triển khai **mã nguồn và migration nguồn**, dừng để kiểm tra; **chưa áp dụng, chưa nghiệm thu SQL/HTTP/UI trên schema mới, chưa phát hành**. Người dùng chưa cho phép database test riêng; không tạo DB hoặc ghi fixture lên HRM_DB.

Các quyết định đã xác nhận: Private chỉ người liên quan được chỉ định và đủ quyền; owner/manager không tự có quyền xem. Mất membership thu hồi cả Cá nhân, URL, tìm kiếm, tài liệu, thông báo. Loại thành viên bị chặn khi còn việc chưa xong cần phụ trách hoặc nghiệm thu, kể cả trách nhiệm reviewer participant và việc archived chưa kết thúc. Tạo/quản trị workspace dùng quyền riêng, không copy grant cũ.

### Kiến trúc đã hiện thực

- Năm bảng: WorkWorkspaces, WorkWorkspaceMembers, WorkWorkspaceSettings, WorkWorkspaceHistories, WorkWorkspaceUserPreferences. OwnerEmployeeId là nguồn owner duy nhất; Role Owner hiệu lực được suy ra, membership lưu Manager/Member. Chuyển chủ làm soft deactivate dòng member của chủ mới và đưa chủ cũ về Manager, giữ lịch sử.
- WorkTask và WorkGroup có WorkspaceId nullable; WorkGroup thêm SortOrder/RowVersion, WorkPersonalGroup thêm RowVersion. Không thêm bảng task/cá nhân thứ hai. Enum công việc cũ giữ nguyên numeric value.
- WorkWorkspaceAccess cung cấp predicate nguồn và quan hệ cá nhân, được dùng tại MyWork, quản lý/báo cáo và resolver. Personal Index còn áp SharedView trước Count/projection: không thể thấy tiêu đề/counter nguồn chung qua Cá nhân khi quyền xem nguồn bị từ chối.
- Thao tác MyWork/Workspaces dùng transaction Serializable và application lock riêng `QuanLyNhanSu.Workspaces.Mutations`; đổi thành viên/giao việc không chạy đua. Đây là khóa toàn module ở giai đoạn nền tảng, có thể giới hạn throughput; chưa đo hiệu năng SQL.
- Workspace/tab/group/task dùng RowVersion khi thay đổi. Scalar POST thiếu phiên bản cũng bị từ chối. Chi tiết checklist/comment/file cập nhật version task cha; phân nhóm cá nhân chỉ sửa bảng nối.
- Create workspace có CreationKey unique theo creator; Create task dùng RequestId tạo Code unique, chống retry tạo trùng trong transaction. Không phát sinh bản sao task khi chuyển chế độ xem.
- Read trên workspace archived còn cho member, write task/group/space bị chặn ngoài Restore của owner. UI ẩn hành động sửa và không cho kéo Kanban ở nguồn archived; phân nhóm cá nhân vẫn được phép vì không sửa nguồn.
- Không còn tạo workspace từ Branch.WorkScope, không còn tab đơn vị/dự án/chấm công trong trang công việc. Bảng/project/cột cũ giữ nguyên. Source riêng không phụ thuộc việc nhân viên chuyển đơn vị.

### Giao diện và tích hợp hiện tại

Giữ trang `.wm-*`, sidebar/layout/màu/panel/ba chế độ xem. Có modal tạo workspace, xem thành viên/tùy chỉnh, edit thông tin, chọn nhiều member/manager qua lookup theo scope, role/ownership/archive/restore; tab động/cuộn/menu/ghim/kéo thả theo user. Tạo nhóm nằm cạnh chế độ xem, cuối nhóm có thêm nhóm. Có nguồn/filter/link, chờ tôi nghiệm thu; cây được dựng từ các task được phép trên trang, không lặp task, con không thấy cha vẫn xuất hiện độc lập. Tạo việc từ workspace và tạo con dùng đúng workspace/group nguồn. Không hiển thị các mục Tổng quan/Định kỳ/Tài liệu chung/Báo cáo riêng workspace chưa có backend.

GĐ1 dùng hai giá trị Visibility cũ: Private (mặc định, chỉ quan hệ trực tiếp) và Shared (các member có quyền xem). Không triển khai mức Restricted và màn hình tùy chỉnh privacy tổng quát của GĐ2. Hai cờ member tạo/giao task là cấu hình tối thiểu nền tảng, không phải hoàn thành nhóm phân quyền tùy chỉnh GĐ2. Workflow chuyển giao/gia hạn, tiếp nhận, mẫu/định kỳ và báo cáo nâng cao vẫn chưa triển khai.

### Điều kiện chạy và phát hành

`Workspaces:SchemaReady=false` trong cấu hình nguồn. Với schema cũ, module công việc trả 503 có thông báo chờ triển khai và sidebar không quảng bá đường chưa sẵn sàng; các module khác không bị chuyển sang schema mới. **Không bật cờ trên HRM_DB lúc này.** Không thể dùng F5 để nghiệm thu workspace mới trước khi migration được duyệt áp dụng. F5 DefaultConnection/localhost/cookie và cơ chế Production giữ nguyên.

Migration `20261204183420_AddExplicitWorkspaces` chỉ additive + metadata quyền, không có grant/backfill. Công cụ release hiện chặn thao tác trên AuthV2Permissions bởi ProtectedTables. Chưa sửa/bỏ guard này: trước phát hành cần review riêng cơ chế chấp nhận đúng 10 hàng metadata, rồi ký/preflight theo quy trình hiện có. Không được chạy SQL thủ công để né cơ chế.

---

## Hồ sơ Giai đoạn 0 — giữ để đối chiếu lịch sử

Ngày kiểm kê: 05/12/2026. Trạng thái: **đề xuất chờ duyệt, chỉ Giai đoạn 0**.

Tài liệu đi cùng: [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md), [phân quyền](WORKSPACE_PERMISSION_MATRIX.md), [chuyển đổi dữ liệu](WORKSPACE_DATA_MIGRATION_PLAN.md), [kiểm thử](WORKSPACE_TEST_PLAN.md). Đã tích hợp 10 yêu cầu bổ sung về Cá nhân. Chưa tạo entity, endpoint hay migration mới; chưa triển khai Giai đoạn 1.

## 1. Cơ sở kiểm kê và đối chiếu hướng dẫn

Nguồn chuẩn là mã hiện tại và kết quả SELECT trên HRM_DB, không phải các mốc triển khai lịch sử trong `WORK_MANAGEMENT_GUIDE.md`.

| Lớp | Tệp đã đối chiếu | Kết luận sử dụng lại |
| --- | --- | --- |
| Entity, enum | `Models/WorkManagement.cs`, `WorkTaskStatusText.cs` | Giữ WorkTask và 13 entity còn lại; không đổi số enum đã lưu |
| Form, projection | `Models/ViewModels/WorkManagementViewModels.cs`, `WorkReportViewModels.cs` | Mở rộng ViewModel; không bind entity trực tiếp |
| Controller | `MyWorkController`, `WorkManagementController`, `WorkReportsController` | Giữ MVC, URL công việc và modal/panel; tách logic dùng chung dần khỏi controller |
| Truy cập | `WorkTaskAccess`, `PersonalSpaceAccess`, `PermissionService` và `.V2` | Giữ engine V2; thay guard riêng của module bằng chính sách không gian thống nhất |
| EF | `ApplicationDbContext` và `.AuthorizationScopeV2`, snapshot | Giữ khóa, dữ liệu, RowVersion và các quan hệ lịch sử; thêm schema theo giai đoạn |
| Giao diện | Toàn bộ `Views/MyWork/*`, `Views/WorkManagement/*`, `Views/WorkReports/Index.cshtml` | Giữ `.wm-*`, sidebar/layout/thương hiệu, Danh sách/Kanban/Lịch và panel phải |
| Client | `work-management.js`, `work-create.js`, `work-employee-search.js`, `work-management.css` | Mở rộng thao tác có sẵn; chuẩn hóa làm mới từng vùng, không viết lại trang |
| Authorization V2 | Catalog, registry, resolver MyWork/Business/Notifications, filter, runtime policy, scope EF, sidebar/display | Bổ sung catalog/registry có version và guard; không xây engine mới |
| Thông báo | `Notification`, `NotificationsController`, `NotificationInbox`, `NotificationPublisher`, `BrowserPushWorker/Sender/Store` | Dùng Notifications/EventKey và kiểm quyền ở lúc đọc, mở, gửi |
| Lịch sử | Các migration WorkManagement/Reviews/Attachments/SharedWorkspaces và quyền, snapshot | Migration cũ giữ nguyên; có SQL cấp quyền V1 lịch sử, không chạy lại |
| Test | AuthorizationV2Tests, SchedulingTests, AttendanceTests, Phase4/5/7/9 và fixture/host liên quan | Có test quyền và HTTP tài liệu/nhóm; chưa có bộ nghiệm thu không gian độc lập |

Hướng dẫn có đoạn nói Kanban/lịch/upload/modal chưa triển khai, nhưng các phần cập nhật sau và mã hiện tại đã có. Có đoạn ghi migration chưa áp dụng: HRM_DB thực tế đã có 58 migrations, gồm bốn migration nghiệp vụ công việc và các thay đổi quyền. Hướng dẫn còn mô tả quyền V1; runtime hiện dùng `PersonalWorkTasks.*`, `PersonalWorkGroups.*`, `WorkTasks.Assign`, `WorkManagement.*`, `WorkReports.View`. Không lấy các grant mặc định V1 trong tài liệu làm chính sách mới.

## 2. Hiện trạng chức năng

| Hạng mục | Hiện có | Khoảng trống so với yêu cầu |
| --- | --- | --- |
| Cá nhân | Tổng hợp quan hệ người tạo/phụ trách/nghiệm thu/participant; nhóm cá nhân và bảng nối | Root-only làm mất việc con nếu không thấy cha; thiếu cột/lọc nguồn, tab chờ tôi nghiệm thu, quyền nguồn sau thu hồi |
| Không gian chung | `space=shared` lấy từ Branch.WorkScope và cơ cấu nhân viên | Chưa có workspace thật, membership, Owner/Manager/Member, thêm xuyên cơ sở, tab động |
| Nhóm | CRUD cá nhân, đổi màu/thứ tự/thu gọn; tạo nhóm chung | Nhóm chung chưa CRUD/archive/restore đầy đủ; nhóm cá nhân có hard-delete khi trống |
| Tạo/chỉnh sửa | Modal, thêm nhanh trong nhóm, tạo con, chọn một assignee và reviewer | Chưa có edit đầy đủ, participant editor, chuyển không gian, bulk, idempotency phía server |
| Chi tiết | Panel, toàn màn hình, cảnh báo chưa lưu, POST làm mới cục bộ; checklist nằm trong Tổng quan | Thiếu tab checklist riêng, mention, edit comment/checklist, copy; luồng link việc con trong panel chưa kiểm tra dirty giống link chính |
| Nghiệm thu | RequiresReview, Result, WorkTaskReviews, trả về InProgress | Một ReviewerEmployeeId; enum participant Reviewer chưa có điều phối nhiều người; Rating chưa có luồng nhập; không có tiếp nhận/gia hạn/chuyển giao |
| Tiến độ | Manual và log; enum có ChildrenAverage/WeightedChildren | Chưa thấy dịch vụ tính tiến độ cha; không hoàn tất tự động ở 100% |
| Kanban | Kéo thả gọi ChangeStatus, kiểm quyền server, không di chuyển DOM trước thành công | Chỉ 25 root của trang, thiếu nhóm theo assignee, thông báo lỗi cụ thể và chống gửi song song |
| Lịch | Ngày/tuần/tháng, giới hạn 500 việc theo DueAt | Không xét StartAt, mất bộ lọc khi điều hướng lịch, chưa báo rõ giới hạn/truncation |
| Thông báo | Khi tạo việc giao cho người khác, dùng WorkTaskId/EventKey | Chưa có các sự kiện workspace, comment, hạn, review, gia hạn, chuyển giao; nhiều SaveChanges rời nhau |
| Báo cáo | Theo nhân viên/phòng ban/chi nhánh/dự án, scope V2 | Chưa có workspace, Excel, đúng hạn, cycle time/rework; đếm cha và con cùng lúc, gom một số thực thể theo tên |
| Mẫu/định kỳ/tùy chỉnh | Chưa có backend tương ứng | Thiết kế mở rộng theo giai đoạn, không hiện tab hoạt động giả |

### Phát hiện cần xử lý khi triển khai, chưa sửa tại Giai đoạn 0

1. `work-management.css` còn `.wm-list-head::before {content:"Người giao"}` dù Razor đã có cột Người giao; nhiều grid-template và media query chồng nhau. Đây là nguyên nhân nguồn có thể gây trùng/lệch cột, cần kiểm chứng trình duyệt khi sửa.
2. `Views/MyWork/Details.cshtml` có hai nút tiếp tục OnHold và chuỗi literal `` `r`n ``. Header phân trang Index lặp `asp-route-space`.
3. `WorkTask.RowVersion` được cấu hình ở EF nhưng form POST không gửi phiên bản đã đọc; EF chỉ bắt thay đổi sau khi POST đã tải task, chưa bảo vệ đầy đủ việc người dùng gửi từ màn hình cũ. Checklist/comment/group/preference thiếu token riêng.
4. Điều kiện workspace nằm ở controller, resolver và truy vấn con riêng lẻ; CanWorkOnTask không tự lọc IsArchived. V2 resolver chặn nhiều luồng trước controller, vì vậy không coi phát hiện nguồn là bằng chứng đã khai thác được; cần test HTTP qua filter thật.
5. Create có nhiều SaveChanges cho task, nhóm, notification. Retry sau lỗi từng phần có thể tạo thêm task vì mã GUID không phải idempotency key của yêu cầu.
6. Root-only ở VisibleTasks và đếm children chưa lọc theo quyền có thể làm thiếu việc trực tiếp hoặc lộ số lượng con. Count nhóm dùng tất cả liên kết, không bảo đảm trùng tập đang xem.
7. SavePreference không nhận tab `all`, không được Index tải làm nguồn chính; client dùng sessionStorage với khóa chưa có UserId. PersonalGroupByTask dùng ToDictionary(taskId), giả định mỗi người chỉ có một nhóm/task nhưng schema hiện chưa bảo đảm điều này.
8. Báo cáo và WorkManagement có quy tắc scope/lọc khác MyWork. Khi thêm privacy phải thay mọi đường đọc, không chỉ Details; không dùng quyền quản lý hiện có như giấy phép xem tất cả việc riêng tư.
9. Reopen chưa xóa CompletedAt; lịch dùng DueAt cục bộ trong khi log UTC, cần thống nhất chuyển múi giờ Asia/Ho_Chi_Minh ở biên nhập/hiển thị.
10. Upload đã kiểm loại, 10 MB và tên GUID, tải qua controller; vẫn cần kiểm MIME/phục vụ nội dung chủ động, trạng thái task, thu hồi quyền, race metadata/file và quyền xem metadata tài liệu.

## 3. Kiến trúc mục tiêu

```mermaid
flowchart TD
    P["Cá nhân: chế độ xem theo quan hệ trực tiếp"] --> Q["Truy vấn WorkTask được phép xem"]
    W["Không gian chung: Owner + membership"] --> G["WorkGroup của không gian"]
    G --> T["WorkTask: một bản ghi, một Id"]
    T --> C["WorkTask con: cùng không gian"]
    T --> Q
    PG["WorkPersonalGroup của từng nhân viên"] --> L["WorkPersonalGroupTask"]
    L --> T
    A["Authorization V2 AND quyền không gian AND quyền công việc"] --> Q
```

**Cá nhân là không gian logic**, không tự chèn Workspaces cho mọi nhân viên khi đăng nhập. Luôn có tab Cá nhân với người đủ quyền; không có API rename/delete cho tab này. `WorkTask.WorkspaceId = null` biểu thị công việc nguồn cá nhân; công việc nguồn chung có WorkspaceId cụ thể. Nhân viên có thể giao việc cá nhân cho người khác theo WorkTasks.Assign hiện tại. Không tự sinh workspace theo chi nhánh/phòng ban, không dùng WorkProjects thay cho Workspaces.

`BranchId/DepartmentId` cũ giữ để tương thích, audit và scope quản lý, không là định danh hoặc danh sách thành viên workspace. Không gian chung là tập thành viên tường minh; V2 tiếp tục giới hạn thao tác quản lý và lựa chọn nhân viên. Cần duyệt cách áp scope cho việc xuyên cơ sở ở mục 9.

### Dịch vụ đề xuất, chỉ bổ sung logic riêng module

- `WorkWorkspaceAccess`: một chính sách member/role/capability/privacy, dùng từ resolver V2, controller, thông báo và báo cáo. Predicate truy vấn dịch được SQL; không tải hết dữ liệu rồi lọc trong bộ nhớ.
- `WorkTaskQuery`: tập AllowedTasks chung trước Count/Search/Projection/Include/Paging/Export; chọn tập cá nhân hoặc workspace rồi áp filter.
- `WorkTaskCommand`: giữ nghiệp vụ hiện có, chuyển dần state transition/assignment/review/archive và RowVersion về transaction chung; không thay engine duyệt đơn.
- `WorkWorkspaceService`: lifecycle, owner transfer, membership và settings; khóa/version cùng workspace khi thay thành viên để chặn race giao việc/loại bỏ.
- Notification adapter cho module công việc dùng EventKey, Inbox, push hiện tại; không mở rộng logic cấp quyền sang module khác.
- Worker định kỳ/nhắc hạn riêng, chưa đăng ký ở Giai đoạn 1; lease SQL phân tán và unique occurrence chống trùng, chỉ Production được chạy sau phê duyệt.

## 4. Hợp đồng Cá nhân tổng hợp — yêu cầu bổ sung P01–P10

| ID | Quy tắc bắt buộc | Điểm triển khai dự kiến |
| --- | --- | --- |
| P01 | Tổng hợp việc nguồn cá nhân và mọi không gian chung mà người dùng còn quyền và có liên quan trực tiếp | WorkTaskQuery.Personal |
| P02 | Tabs Tất cả/Được giao/Tôi giao/Phối hợp/Theo dõi/Chờ tôi nghiệm thu | Predicate OR bằng EmployeeId và participant role; pending review đúng người |
| P03 | Một WorkTaskId trên mọi chế độ xem; không sao chép task khi thêm vào Cá nhân | SELECT từ WorkTasks; EXISTS thay join nhân bản |
| P04 | Tiến độ, trạng thái, comment, checklist, file, Result đồng nhất | Cùng endpoint command/task Id và bảng chi tiết; refresh/invalidate các vùng liên quan sau POST |
| P05 | Cột Không gian nguồn và bộ lọc nguồn | WorkspaceId null hiển thị Cá nhân; danh sách lựa chọn nguồn cũng được lọc quyền |
| P06 | Nhấn tên nguồn chuyển tới tab khi còn quyền | Kiểm tra workspace phía server; không giữ tên/link sau khi bị thu hồi |
| P07 | Phân loại việc chung vào nhóm cá nhân không đổi nhóm nguồn | Chỉ sửa WorkPersonalGroupTask; không ghi WorkTask.WorkGroupId/WorkspaceId |
| P08 | Một task chỉ xuất hiện một lần dù nhiều quan hệ hoặc nhiều đường join | Distinct Id trước paging/aggregate; nhiều tab có thể cùng chứa task, không cộng tổng số tab để tính Tất cả |
| P09 | Tab Cá nhân không vượt V2, capability, privacy, lifecycle, tiếp nhận/nghiệm thu của nguồn | Command không tin tham số space/tab của client; tải workspace từ task đã lưu |
| P10 | Mất membership phải xét lại quyền và loại khỏi tập cá nhân nếu không còn phép | Kiểm tra hiện hành ở mọi request/notification/download; liên kết nhóm còn lưu không cấp quyền |

Đề xuất mặc định cần duyệt: **công việc nguồn chung đòi hỏi membership hiện hành**, kể cả người tạo/phụ trách/follower/reviewer còn được ghi trong lịch sử. Không có quyền lưu lại chỉ vì nhìn từ Cá nhân. Ngoại lệ quản trị riêng tư chưa được xác nhận sẽ không triển khai.

Việc con liên quan trực tiếp nhưng cha không được xem phải có thể xuất hiện độc lập, không tiết lộ tên cha. Quy tắc hiển thị: dựng cây trên tập Id được phép; một task là gốc hiển thị nếu cha không thuộc tập hiện tại. Thống kê cá nhân đếm DISTINCT task phù hợp; báo cáo có số đếm bản ghi riêng và chỉ số khối lượng/tiến độ tính theo lá để không cộng cha đã tổng hợp thêm lần nữa. Không suy ra tổng từ số dòng được tải ở một trang.

## 5. Dữ liệu nền tảng đề xuất

Tên là đề xuất, chưa có bảng nào dưới đây được tạo trong lượt này.

| Cấu trúc | Nội dung và ràng buộc chính | Giai đoạn |
| --- | --- | --- |
| `WorkWorkspaces` | Id, Name, Description, Color, Icon, OwnerEmployeeId NOT NULL, CreatedBy/At, UpdatedAt, IsArchived/ArchivedAt/By, DefaultView, RowVersion | 1 |
| `WorkWorkspaceMembers` | WorkspaceId + EmployeeId unique, Role = Member/Manager, IsActive, Added/RemovedAt/By, RowVersion | 1 |
| `WorkWorkspaceSettings` | PK WorkspaceId, flags quyền thành viên và quy tắc, SchemaVersion, RowVersion; deny cho capability chưa phát hành | 1 tối thiểu, mở rộng 2/4 |
| `WorkWorkspaceHistory` | ActorUserId, EmployeeId tùy chọn, WorkspaceId, Action, BeforeJson/AfterJson, Reason, thời gian UTC | 1 |
| `WorkWorkspaceUserPreferences` | Unique UserId + WorkspaceId, SortOrder, IsPinned, view/columns/filter JSON có version/giới hạn/allowlist, RowVersion | 1 tab, 2 cột |
| `WorkTask.WorkspaceId` | Nullable FK Restrict; null chỉ nguồn cá nhân hợp lệ; index WorkspaceId/IsArchived/Status/DueAt | 1 |
| `WorkGroup.WorkspaceId`, SortOrder, RowVersion | Tận dụng WorkGroups; nhóm chung thuộc một workspace, không có membership riêng; giữ cột legacy | 1/2 |
| WorkTask privacy mới | Cột AccessLevel Public/Restricted/Private mới; **không đổi nghĩa enum Visibility 0/1 cũ** | 2; GĐ1 dùng nhóm quyền tối thiểu không mở rộng legacy private |
| `WorkPersonalGroup`, `WorkUserPreference` | Thêm RowVersion; mở rộng preference cá nhân bằng JSON có version hoặc cột mới; không tạo bảng nhóm cá nhân thứ hai | 2 |

Owner lưu duy nhất trên WorkWorkspaces. Vai trò hiệu lực Owner được suy từ OwnerEmployeeId; owner được tính là thành viên/tab dù không có dòng membership riêng. Membership chỉ lưu Manager/Member; service không cho chèn bản sao owner. Khi chuyển chủ: transaction đổi owner, loại dòng member của chủ mới và chuyển chủ cũ về Manager/Member theo lựa chọn đã duyệt. Một cột owner bắt buộc tránh hai nguồn owner mâu thuẫn; FK nhân viên Restrict, giữ lịch sử khi nghỉ việc. Owner nghỉ việc không tự chuyển cho ai, khóa thao tác đặc quyền và yêu cầu quy trình chuyển được duyệt.

Form tạo mặc định owner là người tạo. Nếu cho chọn chủ khác ngay trên form thì server phải yêu cầu thêm quyền TransferOwnership/ManageRoles, xác minh nhân viên đích hoạt động và scope thêm thành viên; không nhận OwnerEmployeeId tùy ý chỉ nhờ quyền Create. Phương án đơn giản cho GĐ1 là tạo với chính mình rồi dùng luồng chuyển chủ đã kiểm quyền.

Ràng buộc nghiệp vụ được kiểm trong transaction: đúng một owner; user/employee còn hoạt động khi thêm/giao/chuyển; không trùng; task và group/parent cùng WorkspaceId; giới hạn cây 8 cấp hiện tại, chặn cycle khi đổi cha; không tự nâng vai trò; không loại người phụ trách việc chưa xong. Danh sách chặn loại thành viên chỉ trả các trường người yêu cầu có quyền xem; nếu có việc riêng tư không được xem thì báo có việc cần xử lý, không tiết lộ tiêu đề, và chuyển người có quyền thực hiện.

FK và kiểm tra service bổ trợ nhau. FK của WorkTaskId/WorkspaceId không tự bảo đảm cùng workspace: cân nhắc alternate key/composite FK cho group/task/parent theo schema EF và test SQL; không dùng cascade. Việc chuyển workspace phải kiểm toàn bộ cây và nhóm, ACL, membership, participant, dependency, file và thông báo trước khi transaction commit.

## 6. Các cấu trúc mở rộng về sau

| Giai đoạn | Cấu trúc dự kiến | Quy tắc tái sử dụng/bảo toàn |
| --- | --- | --- |
| 4 | WorkTaskAcceptance, WorkTaskExtensionRequests, WorkTaskTransferRequests | Lưu pending/decision/old/new/reason/actor/version; không áp deadline/assignee khi chưa duyệt |
| 4 | Workspace operational flags; mở rộng WorkTaskReviews khi chốt nhiều người | Không dùng ApprovalInstance của đơn từ; giữ review cũ, 100% không vượt nghiệm thu |
| 5 | WorkWorkspaceStatuses, WorkWorkspacePriorities | Status ánh xạ enum chuẩn và transition guard; priority giữ Low/Normal/High/Urgent; archive thay xóa đang dùng |
| 5 | WorkWorkspaceLabels, WorkTaskLabels | Mỗi workspace có nhãn, unique task-label; không gán nhãn khác workspace |
| 5 | WorkCustomFieldDefinitions, WorkCustomFieldOptions, WorkTaskFieldValues | Field có type/version/default/required/order/table/filter/active; đủ 11 kiểu yêu cầu; lưu giá trị có kiểu, giữ option/field đã nghỉ dùng |
| 5 | WorkTaskDependencies | Unique predecessor/successor, cùng workspace, không cycle; không thêm Gantt |
| 6 | WorkTaskTemplates, TemplateVersions | Snapshot template gồm checklist/subtasks/participants/custom fields/rules; kiểm quyền lại khi tạo, không mang ACL lạ |
| 6 | WorkRecurringSchedules, WorkRecurringOccurrences | Unique ScheduleId + ScheduledAtUtc; transaction tạo task + occurrence; lưu timezone, DST policy, lease và retry |
| 7 | WorkNotificationPreferences, WorkWorkspaceDocuments | Notification preferences riêng sự kiện; tài liệu chung khác attachment task nhưng dùng cùng hạ tầng lưu riêng tư và guard |
| 8 | Không mặc định tạo kho dữ liệu báo cáo mới | Query trên tập authorized, group theo Id, tính metric đã được duyệt; xuất ClosedXML hiện có |

Không tạo tổng quát automation builder. Mở rộng bằng domain events giới hạn; chưa triển khai KPI/tiền thưởng.

Tiếp nhận nên dùng `WorkTaskAcceptance`/trạng thái vận hành riêng ánh xạ Todo thay vì renumber enum cũ. Chưa chốt chính sách nhiều reviewer, chất lượng, gia hạn và chuyển giao thì chưa viết transition tương ứng. Cấu hình workspace là mặc định cho task mới; các quy tắc bắt buộc của task hiện hành được snapshot/version để sửa cấu hình không âm thầm bỏ nghiệm thu.

## 7. Giao diện giữ nguyên và các thay đổi có giới hạn

- Thanh trên vẫn tiêu đề Công việc của tôi, góc phải chỉ Tạo công việc. Dấu + cạnh tab chỉ tạo workspace; Tạo nhóm cạnh List/Kanban/Lịch và cuối nhóm có Thêm nhóm công việc.
- Cá nhân cố định đầu; tab chung từ Owner/membership active, ghim/sắp xếp theo user; cuộn ngang + menu xem thêm vẫn có mọi workspace được tham gia, không giới hạn 30 tab hoặc ẩn vì không ghim.
- Shared header tên/icon/màu/số member, xem thành viên và settings. Công việc mở mặc định. Tổng quan/Định kỳ/Tài liệu/Báo cáo chỉ hiển thị khi backend và quyền đã sẵn sàng.
- Không sidebar mới, không sửa `_Layout` để đổi phong cách. Gỡ tab đơn vị/dự án/chấm công trong module khi mapping dữ liệu được duyệt; giữ endpoint/sidebar chấm công hiện có ngoài module.
- Settings modal/panel lớn chia đúng 4 nhóm A–D của yêu cầu. Giai đoạn chưa làm thì không hiển thị như thao tác dùng được.
- Bảng dùng chung cấu hình column Id, thứ tự/độ rộng/ẩn hợp lệ; sticky header và tên việc, Không gian nguồn, badge con/comment/file đã lọc quyền, progress nhỏ, hạn gần/quá hạn, lựa chọn nhiều dòng. Giữ responsive, focus, bàn phím và tiếng Việt.
- Bulk action dùng cùng command guard/version từng task; đề xuất mặc định atomic trong một workspace, không chạy hàng loạt nhiều nguồn khi chưa chốt chính sách lỗi từng phần.
- Refresh dùng module event chung thay hai hàm refresh khác nhau; rebind Kanban sau create; gửi request idempotency key cho Create. Điều hướng không bỏ filter, cảnh báo dirty cho mọi cách chuyển task.

## 8. Migration dự kiến và ranh giới triển khai

| Đợt | Migration nguồn dự kiến | Điều kiện trước chuyển tiếp |
| --- | --- | --- |
| 1 | `AddExplicitWorkspaces` | Additive tables/FK/index, nullable WorkspaceId, metadata quyền append-only; **không tự cấp grant/backfill** |
| 2 | `AddWorkspaceCustomization` | Privacy, group lifecycle/version, preference; chốt ACL và legacy migration trước |
| 3 | `CompleteWorkTaskEditing` nếu cần | Version checklist/comment, index phục vụ query; command atomic |
| 4 | `AddWorkTaskOperationalRequests` | Chốt acceptance/reviewer/extension/transfer và test concurrency |
| 5 | `AddWorkspaceTaskMetadata` | Type/value version, labels/status/dependency không phá enum |
| 6 | `AddWorkTemplatesAndRecurrence` | Unique occurrence và phối hợp worker đã kiểm SQL |
| 7 | `AddWorkNotificationPreferencesAndDocuments` | Kiểm quyền khi gửi lại, file rollback, restore |
| 8 | Migration chỉ khi đo query/index chứng minh cần | Chốt công thức metric và kiểm xuất quyền |

Không sửa các migration đã áp dụng; không Apply/Seed/Backfill/Restart/Release ở Giai đoạn 0. Giữ F5 dùng HRM_DB; mọi test có ghi phải chờ chấp thuận môi trường SQL riêng, không tự tạo lại hàng trăm database. Giữ nguyên ISUP Worker, ApprovalWorkflow, package verification và khóa phát hành.

## 9. Quyết định cần người dùng xác nhận

| ID | Cần duyệt | Đề xuất |
| --- | --- | --- |
| D01 | Quyền riêng tư và quản trị đặc biệt | Public: member; Restricted: người liên quan + owner/manager; Private: chỉ người liên quan được chỉ định và còn membership. **Không tự cấp mọi manager hoặc SuperAdmin quyền nội dung riêng tư**; ngoại lệ đặc biệt chưa triển khai nếu chưa được xác nhận |
| D02 | Mất membership; lưu trữ workspace | Mất membership mất mọi đường task nguồn chung, kể cả Cá nhân/notification/file. Workspace archived chỉ đọc với member qua danh sách lưu trữ; không hiện tab active, không xóa lịch sử |
| D03 | Quyền mới và xuyên cơ sở | Không auto-grant từ SharedCreate. Personal relation dùng self-path V2 + membership; tuyển thành viên/giao người khác vẫn cần scope V2 đối tượng. Workspace role không mở rộng scope quản lý. Xác nhận ai được cấp Create/ManageMembers/TransferOwnership/Archive/Restore |
| D04 | Số người nghiệm thu và tự nghiệm thu | GĐ1 giữ một reviewer; đề xuất cấm assignee tự nghiệm thu khi RequiresReview. Trước GĐ4 chốt một/nhiều người, ANY/ALL/thứ tự và thang Rating |
| D05 | Tiếp nhận/gia hạn/chuyển giao/mở lại | Đề xuất creator hoặc owner/manager có quyền xử lý gia hạn/chuyển giao; chốt người duyệt, lý do bắt buộc, rule checklist/con/kết quả và cách xử lý việc đang chờ nghiệm thu |
| D06 | Báo cáo | Đề xuất đếm distinct task cho danh sách; chỉ số khối lượng theo lá, không cộng trùng cha/con; đúng hạn theo DueAt lúc hoàn tất đã ghi lịch sử; xử lý mở lại và thay deadline cần chốt trước GĐ8 |
| D07 | Dữ liệu cũ | Hiện không có shared/project cần mapping. Giữ nguyên 5 task archived, 3 nhóm, 1 liên kết, 19 history. Nếu preflight sau này có dữ liệu mới thì dừng gỡ luồng cũ cho tới khi owner/member mapping được duyệt |
| D08 | Kiểm thử SQL có ghi | Cần chấp thuận riêng trước GĐ1: một database test có quản lý vòng đời hoặc SQL tạm do người dùng cung cấp; không dùng HRM_DB cho fixture |

Các quyết định D01–D03/D07 và môi trường kiểm thử là cổng bắt đầu nền tảng. D04–D06 phải chốt trước giai đoạn tương ứng. Việc duyệt tài liệu không đồng nghĩa cho phép áp migration hoặc phát hành.

Trước khi privacy tùy chọn hoàn thiện ở GĐ2, đề xuất task nguồn chung mới tại GĐ1 dùng mức hạn chế: người liên quan và owner/manager còn membership; không có nút Public/Private giả. Cần duyệt mặc định này cùng D01. Các task Private cũ không đổi quyền hoặc bị mở rộng sang member mới.
