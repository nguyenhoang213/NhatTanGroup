# Giai đoạn 6 — sao chép, mẫu và công việc định kỳ

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Trạng thái hiện hành đã tới GĐ8 ở mức nguồn/offline; tài liệu này giữ thiết kế giai đoạn lịch sử. Xem [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md) và [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Không tự kích hoạt hoặc áp migration.

Ngày 05/12/2026. Người dùng yêu cầu **“tiếp tục giai đoạn 6”**. Phạm vi là mã nguồn, migration/SQL sinh offline và kiểm chứng không database/host. Không apply/seed/backfill/grant, tạo database test, bật writer, restart Production/ISUP hoặc phát hành.

## Phạm vi hiện thực

Từ chi tiết công việc, **Sao chép và lưu mẫu** mở biểu mẫu xem nội dung cây, chọn đích/nhóm, thời điểm/múi giờ, deadline tương đối, mức riêng tư tối thiểu và thay người phụ trách/nghiệm thu việc gốc. **Tạo bản mới** tạo cây có các WorkTaskId mới. Cơ chế Cá nhân tổng hợp/overlay GĐ1–GĐ5 tiếp tục dùng cùng WorkTaskId của công việc nguồn.

**Lưu mẫu** lưu snapshot có phiên bản và SHA-256; **Lưu phiên bản mới từ nguồn** tạo bản bất biến khác, giữ các bản cũ. Mẫu thuộc nguồn ban đầu và người sở hữu, không tự công bố nội dung private cho owner/manager/SuperAdmin. Library trong **Mẫu và định kỳ** hiển thị các mẫu được phép xem, phiên bản để tạo việc/lập lịch và các lịch của tài khoản hiện tại. Lưu trữ/khôi phục giữ bản ghi, các phiên bản và công việc đã tạo.

Snapshot có cây tối đa 8 cấp/100 việc, checklist tối đa200/việc, assignee/reviewer/collaborator/follower, privacy ceiling, priority/progress method/weight, nhãn, typed field values/field version/required snapshot, workflow rules và các dependency nội bộ. JSON tối đa1 MB theo giới hạn ứng dụng. Nguồn có incoming dependency bên ngoài cây bị chặn; không tự bỏ điều kiện phụ thuộc. Outgoing dependency đến việc ngoài cây không nhân bản vào bản mới.

Không sao chép completion/status/progress/result, review/request records, comments, history hoặc attachments. Bản mới Todo/progress0, checklist chưa hoàn tất, acceptance mới theo snapshot và defaults bắt buộc; reviewer khác assignee. Các hạn/start con giữ khoảng thời gian tương đối với gốc; root deadline có thể được chọn lại bằng số phút sau mốc mới.

## Quyền và bảo toàn workflow

- Source View/SharedView và Readable hiện hành bắt buộc ở GET/POST/library/version/worker. Mỗi node còn có audience ceiling tại lúc lưu. Private snapshot chỉ dành cho người liên quan được ghi lúc lưu; Restricted thêm owner/manager còn hợp lệ; Public vẫn cần membership. Toàn bộ node nguồn được kiểm lại, không chỉ gốc. Mất membership, nguồn bị archive/move hoặc child không còn được xem làm mẫu không sử dụng được.
- Đọc mẫu cũ còn kiểm audience của chính phiên bản cũ, không dựa riêng vào bản mới nhất. Màn dùng bản cũ lấy nhãn từ title của chính snapshot đó để tránh lộ tên đã đổi ở một bản mới riêng tư hơn. Version JSON không có endpoint trả thẳng cho client. Library/audit không đưa nội dung snapshot private vào lịch sử công khai của việc gốc.
- Tạo bản mới cần PersonalWorkTasks.Create; đích chung thêm SharedView/SharedCreate, membership, Create/SelfAssign/Assign capability và WorkTasks.Assign scope trên từng người đích. Không tự thêm member, giữ người đã nghỉ việc hoặc chọn reviewer thay người dùng. Reviewer còn active và có Review/View theo nguồn. Worker dùng user/employee chủ lịch và kiểm cùng các quyền; không giả lập SuperAdmin hoặc chỉ dùng quyền dịch vụ.
- Privacy mới lấy mức chặt nhất giữa nguồn, lựa chọn và mặc định đích. Workflow mới hợp nhất các yêu cầu của snapshot và defaults hiện hành theo hướng không giảm bắt buộc; AllowReopen là giao của hai cấu hình. Legacy template không bỏ được default personal checklist/result. Không thay workflow hay kết quả task nguồn.
- Nhãn/trường/required snapshot chỉ dùng cùng workspace. Cross-source copy có metadata bị chặn, không tự map/drop. Trường/nhãn/option đã nghỉ dùng trong mẫu cần được khôi phục hợp lệ hoặc thay nguồn/mẫu, không coi bản sao là giá trị đã được gán từ trước. Field type bất biến, parse typed values và employee membership dùng lại GĐ5.
- Template source fingerprint bao gồm version từng node. Copy/lưu mẫu từ màn hình cũ trả409 nếu nguồn đổi. Spawn có RequestId duy nhất và request hash gắn nguồn/version, đích, privacy, người, deadline, mốc và múi giờ. Retry trả lại root đã tạo khi còn quyền, không tạo cây thứ hai. Source/destination membership/target validation được lặp trong transaction.

## Lịch định kỳ

Mỗi lịch ghim **TemplateVersionId**, có owner user/employee, timezone, start/end local, chu kỳ/interval, ngày trong tuần, cách xử lý ngày thiếu/mốc bị lỡ, deadline offset, đích/nhóm/người và RowVersion. Chỉ owner hiện tại được quản lý lịch, đồng thời phải còn quyền nguồn/đích. Tạo lịch mới mặc định **tạm dừng**, có preview10 mốc đầu trước khi lưu.

| Chu kỳ | Quy tắc |
| --- | --- |
| Ngày | Mỗi N ngày, giữ giờ địa phương |
| Tuần | Một/nhiều ngày Thứ2–Chủ nhật trong mỗi N tuần, tuần gốc bắt đầu Thứ2; không lấy ngày trước start |
| Tháng | Ngày của start trong mỗi N tháng; thiếu ngày thì Skip hoặc LastDay theo lựa chọn |
| Năm | Tháng/ngày của start trong mỗi N năm; 29/2 theo cùng lựa chọn Skip/LastDay |
| Tùy chỉnh | Khoảng N ngày, không có cron/automation builder |

Interval1–366; start năm2000–2099, giới hạn xử lý đến2199; end local bao gồm chính mốc trùng end. Monthly/yearly luôn tính từ anchor ban đầu, không trôi theo ngày đã clamp. Timezone được xác minh bằng TimeZoneInfo; giữ được ID IANA hợp lệ khi mở lại trên Windows. DST gap bỏ lần không tồn tại, start/end nằm trong gap phải chọn lại; overlap chỉ chạy lần có UTC sớm hơn. Preview hiển thị cả local/timezone và UTC.

Thời điểm occurrence/cursor/lease/notification lưu UTC. StartAt/DueAt task mới chuyển về quy ước giờ Việt Nam của form công việc hiện tại; custom DateTime vẫn dùng GĐ5 UTC. Không tuyên bố đã nghiệm thu timezone tích hợp Razor/SQL thật.

| Catch-up người dùng chọn | Xử lý |
| --- | --- |
| All | Mỗi lượt xử lý một mốc cũ nhất/lịch, giữ backlog ở cursor cho các lượt sau |
| Latest | Tạo mốc gần nhất đã tới, lưu khoảng index đã vượt qua và tiến đến mốc tương lai |
| Skip | Tạo mốc gần nhất nếu còn trong GraceMinutes1–1440; nếu đã trễ thì ghi Skipped và tiến cursor |

Lịch sau khi đã có occurrence giữ cố định version/chu kỳ/anchor/timezone/đích/người/deadline. Có thể sửa tên, end, catch-up/grace hoặc pause; đổi phần cố định phải tạo lịch mới và lưu trữ lịch cũ. Khi chưa có occurrence có thể chỉnh cấu hình đầy đủ. Resume giữ cursor; catch-up đã chọn xử lý phần bị lỡ. Extend end không tái tạo mốc đã xử lý. Khôi phục lịch đưa về paused, không tự chạy bù.

## Writer, idempotency và audit

`WorkRecurringWorker` là worker riêng, được đăng ký chỉ khi **Production + Enabled rõ ràng + không release rehearsal**. Runner kiểm lại toàn bộ readiness và Enabled trước khi resolve DbContext và trước từng lịch. Development/F5/Staging không chạy writer, kể cả Enabled bị đặt true. Base config Enabled=false và RepeatingReady=false; không bật trong nhiệm vụ này. Đăng ký worker dựa vào cấu hình lúc startup, nên việc bật writer sau này cần kế hoạch kích hoạt/restart được duyệt riêng.

Mỗi lịch/lượt dùng transaction Serializable và SQL application lock transaction-owned cùng resource `QuanLyNhanSu.Workspaces.Mutations`. Đây là distributed lease: SQL giải phóng khi commit/rollback hoặc mất connection/process. Writer không đụng ISUP/worker nền cũ. Cursor và Unique(ScheduleId,ScheduledAtUtc) chống trùng; root task của occurrence cũng unique. Tạo cây, metadata/dependency/history, notification, occurrence, audit và cursor commit cùng transaction. Crash/failure trước commit để lại cursor cũ; retry không sinh task/notification mồ côi đã commit riêng.

Mỗi tick1 phút xét tối đa10 lịch mặc định (config clamp1–20), mỗi lịch một occurrence. Chọn theo UpdatedAt rồi due/Id để backlog All cũ không chiếm mãi các lượt. Latest tìm trực tiếp index gần now thay vì duyệt hàng chục năm. Query/lock throughput thực tế chưa đo.

Lỗi quyền/membership/nguồn/template/metadata làm rollback lần tạo và pause lịch với thông báo chung, giữ cursor. Pause do guard có kiểm observed RowVersion để không ghi đè cấu hình vừa được người dùng sửa. Lỗi SQL/transient giữ cursor để thử lại; busy lease bỏ lượt. Không tự backfill/grant/repair hoặc chuyển assignee.

Occurrence ghim version thực tế và PolicyJson tại lúc xử lý, có FromIndex/ThroughIndex biểu thị khoảng candidate slots đã xử lý/vượt qua. Không gọi index range là số task đã tạo; tháng/ngày bị bỏ có thể là slot không tồn tại. WorkTaskRepeatAudits giữ actor, origin User/Background, thời điểm, version references và before/after cho template, cấu hình/state lịch, xử lý mốc và pause do guard. Audit schedule chỉ được xem qua owner + nguồn/đích hiện hành; các version before/after cũng phải còn được xem. Không đưa blueprint content vào audit của task gốc.

## Schema và endpoints

| Migration nguồn chưa áp | Nội dung |
| --- | --- |
| 20261205055059_AddWorkTemplatesAndRecurrence | 5 bảng WorkTaskTemplates, WorkTaskTemplateVersions, WorkRecurringSchedules, WorkRecurringOccurrences, WorkTaskSpawns |
| 20261205060557_AddWorkRepeatingAudit | WorkTaskRepeatAudits và nullable TemplateVersionId/PolicyJson trên Occurrences |

Tất cả FK Restrict/NoAction; unique creation key/version/occurrence/spawn, checks rule/cursor/status/target. Không thêm cột business vào WorkTasks, đổi enum cũ, cấp quyền hoặc sửa dữ liệu cũ. Nullable occurrence provenance không auto backfill. SQL sinh offline tại `artifacts/workspace-phase6/migration.sql`; snapshot/runtime khớp trong suite không SQL. Tổng bảy migrations workspace nguồn pending theo bàn giao và các giai đoạn này, chưa tái kiểm DB thật.

Catalog giữ workspace-4/IDs1–169, registry endpoint-workspace-6.0/**255 declarations**. Tận dụng View/Create/SharedView/SharedCreate/Assign; không grant template/recurrence ngầm theo role workspace. Mười declaration mới trong MyWork: Repeating GET; CopyTask GET/POST; SaveTemplate POST; TemplateVersion GET; ArchiveTemplate POST; Schedule GET/POST; PreviewSchedule POST; ChangeSchedule POST. Sáu POST có anti-forgery; Source/owner/capability/rowversion và target guards ở resolver lẫn service.

## Kiểm chứng và ranh giới còn lại

Kết quả, số đếm và logs cuối ở đầu WORKSPACE_IMPLEMENTATION_PROGRESS.md. Pure tests kiểm recurrence/date/DST/backlog, template reset/privacy/serialization/workflow, migration/model/SQL translation, idempotency fingerprint, POST+CSRF/registry và disabled runner không resolve SQL scope. Browser dùng HTML tổng hợp/JS thật/fetch mock; không là nghiệm thu HTTP/SQL/Razor.

Library xét100 template candidates theo root ACL rồi kiểm cả snapshot/child trước khi hiện; mỗi mẫu xét20 phiên bản gần nhất, 100 lịch/owner và50 occurrence/audit gần nhất. Không giữ toàn bộ JSON của mọi version trong query library. Việc kiểm ACL trên nhiều version/participants vẫn có nhiều query, cần profiling SQL. Snapshot/cây/limits là giới hạn chủ động, không tự cắt nội dung để tạo bản sao thiếu dữ liệu.

Chưa chạy SQL apply/rollback, execution/performance, transaction/crash/FK/rowversion/two-host races, server HTTP auth/CSRF/IDOR/XSS thật, Razor runtime/visual/mobile/a11y/timezone thật, live inbox/push và reboot/lease recovery. Không lấy unique key/model/mock làm bằng chứng các tình huống đó đã PASS. Không startup host hoặc tạo DB test. Giữ sáu readiness flags false, Enabled=false, signed release/catalog guard và DefaultConnection. Không commit/push/deploy, không sang GĐ7.
