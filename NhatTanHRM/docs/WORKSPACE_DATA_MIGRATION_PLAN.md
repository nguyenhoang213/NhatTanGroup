# Phương án bảo toàn và chuyển đổi dữ liệu công việc

## Phương án hiện hành — 9 migration, chưa áp

SELECT metadata05/12/2026 08:05:15 UTC xác nhận HRM_DB58 history,9 Workspace pending, không thay đổi database. Kế hoạch tại [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md): build/test/publish thường, backup COPY_ONLY/CHECKSUM + VERIFYONLY (chưa thử phục hồi, không tạo DB mới), dừng F5/website trong khoảng bảo trì, EF update tới AddWorkspaceReports và cập nhật Production mới đồng thời. Binary2026.12.04.2 không được dùng lại với schema mới khi chưa đánh giá tương thích. Không có migration bổ sung cho refactor, không sửa history đã áp hoặc drop bảng/journal/audit. Không cần gỡ trigger để mã mới chạy. Dừng chờ xác nhận trước backup/apply/DDL/deploy. Các phần dưới là lịch sử schema, không dùng quy trình signed release cũ.


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Hiện hành Giai đoạn 8 — chỉ migration metadata nguồn

**20261205072202_AddWorkspaceReports** thêm3 AuthV2Permissions IDs172–174, DefaultEligible=false và4 AuthV2PermissionDependencies. Không bảng/cột/index business mới, không grant/defaults/backfill/cleanup/đổi dữ liệu cũ. Designer/snapshot khớp model; SQL sinh offline artifacts/workspace-phase8/migration.sql, chưa chạy. ReleaseCoordinator signed guard giữ nguyên và vẫn chặn metadata cần review riêng; không bypass.

Tổng9 workspace source migrations pending theo bàn giao: AddExplicitWorkspaces → AddWorkspaceCustomization → CompleteWorkTaskEditing → AddWorkTaskOperationalRequests → AddWorkspaceTaskMetadata → AddWorkTemplatesAndRecurrence → AddWorkRepeatingAudit → AddWorkCollaboration → AddWorkspaceReports. Danh sách đủ timestamp tại [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Chưa truy vấn trạng thái DB hiện tại, không kết nối HRM_DB/tạo DB/apply/seed/grant. Không dùng Down/drop/binary rollback mù.

Thêm ReportingReady=false (gate report riêng), tổng8 flags false; WorkRecurring/WorkReminders.Enabled=false. Nghiệm thu query/index/actual plan/concurrency/migration apply/rollback còn NOT RUN. Không có chỉ số hiệu năng thật để tạo thêm index theo phỏng đoán. Các kế hoạch GĐ7 trở xuống là lịch sử.

## Hiện hành Giai đoạn 7 — chưa áp DB

Migration `20261205064814_AddWorkCollaboration` thêm4 bảng WorkNotificationPreferences, WorkWorkspaceDocuments, WorkReminderCursors, WorkPreferenceAudits, FK Restrict và permissions170/171 explicit-only/default=false. PK preference nonclustered; token RowVersion bảo vệ cập nhật. Không business backfill/grant/cleanup. Designer/snapshot và SQL offline ở artifacts/workspace-phase7/migration.sql; model/migration kiểm offline đã qua. Tổng8 workspace migrations nguồn pending theo bàn giao, chưa tái kiểm HRM_DB. Giữ7 readiness flags false và WorkReminders/WorkRecurring.Enabled=false. Signed permission migration guard vẫn chặn; cần quy trình phát hành được duyệt riêng, không SQL thủ công/bypass. Chưa nghiệm thu apply/rollback, concurrency hoặc phối hợp file+SQL thật. Xem [thiết kế GĐ7](WORKSPACE_PHASE7_DESIGN.md); nội dung GĐ6 sau đây là lịch sử.


## Hiện hành Giai đoạn 6 — hai migrations nguồn, chưa áp

- **20261205055059_AddWorkTemplatesAndRecurrence:** WorkTaskTemplates, WorkTaskTemplateVersions, WorkRecurringSchedules, WorkRecurringOccurrences, WorkTaskSpawns; unique owner+creation key/version/schedule+UTC slot/request/root; rowversion và checks; FK Restrict.
- **20261205060557_AddWorkRepeatingAudit:** WorkTaskRepeatAudits (actor/origin/before-after/version references), nullable TemplateVersionId và PolicyJson trên Occurrences; nullable giữ dữ liệu legacy nếu có, không auto backfill.

Tổng sáu bảng mới, không thêm business columns vào WorkTasks hoặc thay bảng/quyền cũ. SQL offline hai migration: `artifacts/workspace-phase6/migration.sql`, chỉ DDL/additive và migration-history inserts. Snapshot/runtime khớp trong suite không SQL. Không apply/rollback/seed/grant/cleanup/DB copy. Theo bàn giao và các source migrations đã tạo, bảy migrations workspace pending; chưa tái kiểm HRM_DB thật trong GĐ6.

Thêm RepeatingReady=false; cả sáu flags false và WorkRecurring.Enabled=false. Writer chỉ Production opt-in, không đăng ký ở F5/rehearsal. Release/catalog guard cũ vẫn chặn cơ chế permission extension chưa được duyệt. Không dùng Down/drop/old binary để rollback sau khi có template/occurrence/audit data.

Trước áp thật cần review/rehearsal SQL/concurrency/lease/crash/notification trên môi trường được duyệt, kiểm kê mới và kế hoạch signed package. Template/archive/pause không xóa task/history/file/version; source copy idempotency và occurrence/task/notification/cursor/audit phải cùng transaction. Chi tiết tại [thiết kế GĐ6](WORKSPACE_PHASE6_DESIGN.md). Các phần GĐ5 trở xuống là lịch sử.

---

## Hiện hành Giai đoạn 5 — chỉ sinh nguồn/SQL offline

Migration nguồn mới **20261205044945_AddWorkspaceTaskMetadata**, chưa áp. Tám bảng: WorkWorkspaceStatuses/Priorities/Labels, WorkTaskLabels, WorkCustomFieldDefinitions/Options, WorkTaskFieldValues, WorkTaskDependencies; WorkTasks+CustomStatusId nullable/RequiredFieldIdsJson nullable. FK Restrict, unique keys, checks enum/version/typed value/self-edge. Không business DML, quyền mới, grant, seed, backfill, cleanup hoặc renumber enum.

SQL review: `artifacts/workspace-phase5/migration.sql`. Snapshot/runtime khớp trong suite Workspace không mở SQL. Thêm **MetadataReady=false**; cả năm flags false, schema readiness chặn trước truy vấn cột/bảng mới. Tổng năm migrations workspace pending. Catalog guard ở bốn migration trước vẫn giữ nguyên, không bypass để áp SQL thủ công.

Không kết nối HRM_DB trong GĐ5; các số đếm DB GĐ4 phía dưới là lịch sử và chưa tái kiểm. Chưa chạy apply/rollback/transactions/query execution/performance/FK/races. Chuyển nguồn task có metadata/dependency bị chặn thay vì bỏ giá trị. Không dùng Down/drop/binary cũ để rollback sau khi phát sinh dữ liệu mới. Điều kiện SQL/release vẫn cần phê duyệt riêng.

Chi tiết schema/snapshot tại [thiết kế GĐ5](WORKSPACE_PHASE5_DESIGN.md). Các phần GĐ4 trở xuống là lịch sử.

---

## Giai đoạn 4 — migration nguồn và kiểm kê sau cùng

Người dùng đã chốt D04/D05; chưa phê duyệt apply migration hoặc test SQL ghi. SELECT trước **03:12:37 UTC**, sau **03:58:37 UTC ngày05/12/2026** vẫn **58 migrations, 5 task archived/private, 3 nhóm cá nhân, 1 link, 19 histories**, không shared/project group, các bảng review/checklist/comment/attachment/participant=0. Đây là kiểm đếm, không checksum toàn DB.

Preflight SELECT lúc03:58:36 UTC: invalid Rating ngoài1–5=0; active missing/self reviewer=0; duplicate open review groups=0; pending task không đúng1 open review=0; permissions163–169 đã áp=0; operational table tồn tại=0. Bằng chứng `artifacts/workspace-phase4-legacy-preflight.txt`, `inventory-before/after.txt`.

Migration mới **20261205033303_AddWorkTaskOperationalRequests** (Designer/snapshot kèm theo), SQL offline `artifacts/workspace-phase4-migration.sql`, **chưa chạy**:

| Thay đổi | Chi tiết |
| --- | --- |
| WorkTasks +3 cột | WorkflowRulesJson nvarchar2000 NULL; AcceptanceState tinyint default0 NotRequired; CompletedDueAt datetime2 NULL |
| WorkWorkspaceSettings +9 cột | RequireAcceptance/DefaultRequiresReview/RequireDeadline/RequireDescription default false; completed checklist/children/result/cancellation reason/reopen default true |
| 1 bảng mới | WorkTaskOperationalRequests, extension/transfer/reopen, pending/approved/rejected/withdrawn, original/proposed facts, requester/decision audit/RowVersion |
| Ràng buộc | 5 FK Restrict (task +4 employee); unique filtered1 Pending/task; kind/status/payload/decision checks; acceptance enum check và legacy review rating NULL hoặc1–5 |
| Catalog | 7 metadata IDs163–169, DefaultEligible=false, không grants/defaults |

Không UPDATE/DELETE/backfill business records, không tạo bản sao WorkTask, không renumber enum. Legacy snapshot NULL giữ hành vi cũ của defaults; không normalize pending review sai hoặc tự chọn reviewer thay user. Reviewer assignment repair chỉ qua command được cấp quyền với audit, không là migration cleanup. Preflight phải chạy lại trước deploy để bắt dữ liệu phát sinh; nếu có Rating không hợp lệ/missing review/self-review thì báo để quyết định xử lý riêng, không tự sửa/xóa.

Bốn source migrations GĐ1→GĐ2→GĐ3→GĐ4 chưa áp; cả SchemaReady/CustomizationReady/TaskEditingReady/WorkflowReady=false. Không bật flag để né schema thiếu. ReleaseCoordinator vẫn chặn AuthV2Permissions, được test; chưa thay verifier/key/locks. Cần review signed catalog extension giới hạn đúng IDs149–169/default=false, không dùng database update/sqlcmd để bypass.

Phương án tương lai: backup và inventory mới; phê duyệt môi trường SQL rehearsal; test FK/default/CAS/transactions/HTTP/private/revoke và browser thực; signed package plan/hash gồm đúng 4 migrations, binary/registry/catalog. Dừng Debug trước deploy, không dừng Worker. Sau phê duyệt áp thật mới cấp danh sách quyền đã duyệt, kiểm schema/history/counts/file, bật đủ flags và health. Nếu lỗi giữ module đóng, không tự Down/drop/restore đè DB hoặc chạy binary cũ ghi dữ liệu mới. Production hiện tại chưa bị thay đổi/phát hành.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Bắt đầu Giai đoạn 4 — chờ quyết định nghiệp vụ

Chưa tạo migration GĐ4 vì reviewer policy ảnh hưởng mô hình dữ liệu. Kết quả SELECT lúc 2026-12-05 03:12:37 UTC tại `artifacts/workspace-phase4-inventory-before.txt`: 58 migrations, 5 archived/private tasks, 3 nhóm cá nhân, 1 link, 19 histories, không shared/project group. Chưa apply ba migrations nguồn GĐ1–GĐ3; không database test mới, seed/backfill/cleanup hoặc ghi HRM_DB. Giữ schema flags/package verifier/keys/release guard. Cấu trúc đề xuất tại [WORKSPACE_PHASE4_DESIGN.md](WORKSPACE_PHASE4_DESIGN.md), chưa phải schema đã triển khai.

---

## Giai đoạn 3 — nguồn migration và bảo toàn dữ liệu

SELECT trước **2026-12-05 02:32:36 UTC**, sau **03:00:13 UTC**: đều **58 migrations; 5 task archived/private; 3 nhóm cá nhân; 1 link; 19 history; 0 project/shared group**. Các bảng chi tiết hiện có được giữ nguyên; đây là kiểm đếm/quan hệ tại hai thời điểm, không phải checksum toàn DB. Không startup host, seed/backfill/cleanup hoặc ghi HRM_DB.

Migration mới **20261205024857_CompleteWorkTaskEditing**:

| Thay đổi nguồn | Tác động dự kiến khi được áp dụng trong tương lai |
| --- | --- |
| WorkTaskChecklists.IsArchived bit NOT NULL default false | Giữ mọi checklist cũ ở trạng thái hiện hành, không xóa nội dung/hoàn thành |
| WorkTaskAttachments.IsArchived bit NOT NULL default false | Giữ file và metadata cũ; download/detail/counter lọc archived |
| AuthV2Permissions IDs161/162 | Edit/MoveSpace, DefaultEligible=false; không role/user/default grant |

Không thêm bảng, không thêm WorkTask bản sao, không renumber enum, không business UPDATE/DELETE/backfill. Full editing tái sử dụng các trường và bảng participant hiện có. Lịch sử trước/sau lưu thay đổi vai trò/field; sửa danh sách participant chỉ thay quan hệ đang hoạt động sau khi được kiểm quyền, không xóa WorkTask/history. Archive file/checklist giữ dữ liệu để hỗ trợ phục hồi ở giai đoạn thùng rác; chưa mở UI phục hồi GĐ7.

Migration đã sinh cùng Designer/snapshot; SQL offline `artifacts/workspace-phase3-migration.sql`. Snapshot runtime khớp, **chưa apply**. Có ba migrations workspace pending trong nguồn: AddExplicitWorkspaces → AddWorkspaceCustomization → CompleteWorkTaskEditing. Source giữ **SchemaReady=false, CustomizationReady=false, TaskEditingReady=false**; chỉ bật đủ ba khi schema/package đã được duyệt và kiểm chứng, không bật flag để né thiếu cột.

Cơ chế phát hành hiện tại **vẫn chặn AuthV2Permissions**; GĐ3 migration cũng được kiểm guard này bằng test. Cần review cơ chế catalog extension có ký, đúng IDs149–162/default=false của cả ba giai đoạn; không bypass ProtectedTables hoặc dùng SQL thủ công. Giữ verifier/keys/deployment locks; package Production hiện tại không được sửa. Chưa tạo package mới hoặc restart website/Worker.

Áp dụng sau này: kiểm kê lại dữ liệu mới và pending list; có backup/phê duyệt rehearsal SQL; kiểm constraints/FK/version/metadata và ACL/HTTP/UI trên môi trường được duyệt; signed plan/hash bao gồm đúng SQL của 3 migrations. Dừng Debug trước triển khai theo cơ chế hiện tại; không dừng ISUP Worker. Cấp quyền riêng chỉ bằng danh sách/phê duyệt quản trị V2, không copy grant cũ. Rollback phải đánh giá dữ liệu đã ghi: không dùng Down/drop/restore đè DB hoặc binary cũ một cách tự động.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Giai đoạn 2 — migration nguồn, chưa áp dụng

Kiểm kê SELECT trước `2026-12-05 02:04:03 UTC`, sau `02:23:34 UTC`: đều **58 migrations, 5 task archived/private, 3 nhóm cá nhân, 1 liên kết, 19 lịch sử**; WorkGroups/WorkProjects/WorkProjectMembers=0. Không có shared/project cần mapping. Đây là kiểm kê đếm/quan hệ tại hai thời điểm, không là bản sao hoặc xác minh hash toàn database. Dữ liệu phát sinh sau kiểm kê phải được kiểm tra lại khi triển khai thật.

Migration mới **20261205021728_AddWorkspaceCustomization**, phụ thuộc **20261204183420_AddExplicitWorkspaces** (cũng chưa apply).

| Bảng hiện có trong nguồn | Cột mới GĐ2 |
| --- | --- |
| WorkWorkspaces | DefaultView nvarchar(20), mặc định list |
| WorkWorkspaceSettings | DefaultPrivacy tinyint mặc định Private=3; 10 cờ member bổ sung (Create/Assign đã có từ GĐ1) |
| WorkWorkspaceUserPreferences | ColumnsJson/FilterJson nvarchar(4000), ViewMode nvarchar(20), nullable |
| WorkUserPreferences | ColumnsJson nvarchar(4000) nullable, RowVersion timestamp tự sinh |
| WorkTasks | Privacy tinyint nullable; bản ghi cũ vẫn NULL và giữ nghĩa Visibility cũ |
| WorkGroups | IsCollapsed bit mặc định false |

**Không thêm bảng GĐ2**; tổng 19 cột, 2 check constraints privacy, 2 hàng AuthV2Permissions IDs159–160. Defaults migration đã review: Private=3 khớp constraint, DefaultView=list; SelfAssign/Comment/Attach/Download/ArchiveTasks/ViewReports=true giữ hành vi GĐ1; CreateGroups/ManageGroups/EditTasks/Export=false. Không sửa migration GĐ1. Không tạo task, nhóm hoặc bản sao WorkTask; không UPDATE business/backfill, không seed grant. Down có thao tác bỏ cột/metadata theo EF: **không được dùng để rollback mù sau khi có dữ liệu**.

SQL offline: `artifacts/workspace-phase2-migration.sql`; chưa chạy. Snapshot khớp runtime. Source flags SchemaReady và CustomizationReady cùng false. Không bật flag khi mới có schema GĐ1.

Áp dụng trong tương lai chỉ sau phê duyệt riêng: kiểm kê lại + backup theo cơ chế hiện tại; chấp thuận môi trường rehearsal/SQL tests; review signed plan bao gồm cả 2 migrations, hash catalog/registry/binary/SQL. **ReleaseCoordinator.MigrationManifest vẫn chặn AuthV2Permissions**; cả GĐ1 và GĐ2 chưa thể qua cơ chế release thường. Cần review extension metadata đúng IDs149–160/default=false; không sửa/bypass guard, không chạy sqlcmd database update để né. Giữ package/signature/deployment locks; dừng Debug trước triển khai, không đụng Worker.

Sau schema mới và package đã kiểm chứng: xác minh counts/quan hệ/file, check constraints/token và metadata không grant; cấp quyền riêng qua quy trình được duyệt, không copy quyền cũ; bật cả hai flags theo cấu hình triển khai đã duyệt, kiểm SQL/HTTP/UI/health và thu hồi membership. Không cho binary cũ ghi workspace data sau cutover. Khi lỗi giữ module đóng và đánh giá phục hồi dữ liệu; không Down/drop/restore đè DB tự động. Chưa thực hiện bất cứ bước áp dụng/phát hành nào.

---

### Hồ sơ giai đoạn trước (để đối chiếu, không là trạng thái mới nhất)

## Trạng thái Giai đoạn 1 và kế hoạch áp dụng

Đã kiểm kê lại trước và sau bằng SELECT. Trước: `2026-12-04 18:17:32 UTC`; sau: `18:50:51 UTC` (ngày 05/12 theo giờ Việt Nam). Cả hai vẫn **58 migrations; 5 task archived/private, 3 nhóm cá nhân, 1 link, 19 history**; không có project/shared task/group cần mapping. 21 quyền công việc đang chạy không bị thay đổi. Chưa có lệnh ghi nghiệp vụ, grant, seed, cleanup, backfill, tạo DB hoặc apply migration.

Migration nguồn: `20261204183420_AddExplicitWorkspaces`.

| Thay đổi | Chi tiết |
| --- | --- |
| Bảng mới | WorkWorkspaces, WorkWorkspaceMembers, WorkWorkspaceSettings, WorkWorkspaceHistories, WorkWorkspaceUserPreferences |
| WorkTasks | WorkspaceId nullable FK Restrict + index workspace/archive/status/due |
| WorkGroups | WorkspaceId nullable, SortOrder mặc định 0, RowVersion; FK/index |
| WorkPersonalGroups | RowVersion; giữ nguyên Id/nội dung/liên kết |
| Catalog | Append IDs 149–158, DefaultEligible=false, không có grant |
| Chống trùng | Unique creator/CreationKey, unique membership workspace/employee, unique user/workspace preference; task Code unique được tái sử dụng cho request idempotence |

Không đổi enum, không UPDATE/DELETE/INSERT dữ liệu công việc cũ. SQL sinh offline tại `artifacts/workspace-phase1-migration.sql`, chỉ là artifact để review, **không phải script đã chạy**. Snapshot/runtime khớp bằng bộ test thuần. Tạo migration dùng design-time factory, không khởi động web/seeder. SchemaReady vẫn false, nên bản nguồn mới chưa truy cập các cột không tồn tại qua module công việc.

### Cổng phát hành bắt buộc, chưa được thực hiện

1. Kiểm kê lại dữ liệu phát sinh và danh sách pending migrations. Nếu có shared/project cũ mới thì dừng cutover cho tới khi mapping owner/member được xác nhận; không tự suy từ cơ cấu.
2. Người dùng chưa cho DB test: chưa chạy apply/rollback/rehearsal hoặc fixture SQL. Trước phát hành cần chấp thuận môi trường rehearsal và kiểm thử phù hợp; không dùng HRM_DB để thử.
3. **ReleaseCoordinator.MigrationManifest hiện từ chối bảng AuthV2Permissions** qua ProtectedTables, kể cả chỉ append metadata. Bản migration này chưa đi được quy trình package thông thường. Cần review/phê duyệt cơ chế catalog extension giới hạn chính xác IDs/code/category/default=false của 10 hàng mới; giữ cấm role/user/default grant và SQL tùy ý. Chưa sửa cơ chế release, không bypass bằng sqlcmd hoặc database update.
4. Sau khi có cơ chế đã review và thử nghiệm: tạo package bất biến mới, ký manifest gồm AssemblyHash/RegistryHash/CatalogHash/Migration SQL hash và history mới; trusted verifier ngoài package kiểm trước khi chạy candidate. Không dùng lại receipt/package 2026.12.04.2 cho binary mới.
5. Có phê duyệt riêng cho áp dụng thật: backup theo quy trình hiện tại, dừng Debug và website theo khóa triển khai; không dừng Worker; Apply đúng migration trong signed plan. Không chạy migration lịch sử/seeder/backfill. Kiểm lại schema/history/IDs, task/group/link/history baseline và file.
6. Quyền mới vẫn chưa grant: lập danh sách role/user được người dùng duyệt, cấp bằng quản trị V2 được kiểm/audit, không copy SharedCreate. Chỉ bật Workspaces:SchemaReady khi mọi host sử dụng mã có membership/privacy guard; không để binary cũ hoạt động song song trên dữ liệu workspace mới.
7. Kiểm thử package/health/login/task ACL và thu hồi quyền rồi mới xác nhận vận hành. Nếu lỗi, giữ module đóng; không rollback mù binary cũ sau khi có dữ liệu mới, không Down/drop mới hoặc restore đè HRM_DB.

Đây là phương án, không là ủy quyền tự áp dụng. Chưa tạo package, chưa restart Production, chưa thay ISUP Worker hoặc luồng duyệt đơn.

---

## Hồ sơ Giai đoạn 0 — giữ để đối chiếu lịch sử

Giai đoạn 0, ngày 05/12/2026 — **chưa thực hiện chuyển đổi, chưa tạo hoặc áp migration**. Duyệt thiết kế không thay thế phê duyệt chạy trên HRM_DB.

## 1. Kết quả kiểm kê trực tiếp

Truy vấn chỉ SELECT trên HRM_DB, SQL timestamp `2026-12-04 18:04:13 UTC` (01:04:13 ngày 05/12 giờ Việt Nam). Đây là một lần chụp nhiều SELECT, không phải snapshot transaction; có thể thay đổi do người dùng thao tác. Cần kiểm kê lại ngay trước triển khai.

| Bảng | Số bản ghi |
| --- | ---: |
| WorkProjects | 0 |
| WorkProjectMembers | 0 |
| WorkGroups | 0 |
| WorkTasks | 5 |
| WorkTaskParticipants | 0 |
| WorkPersonalGroups | 3 |
| WorkPersonalGroupTasks | 1 |
| WorkTaskChecklists | 0 |
| WorkTaskComments | 0 |
| WorkTaskHistories | 19 |
| WorkTaskProgressLogs | 0 |
| WorkTaskReviews | 0 |
| WorkTaskAttachments | 0 |
| WorkUserPreferences | 0 |

Năm task có Visibility=Private cũ, **đều IsArchived=true**; một Todo, một InProgress, ba Completed. Có bốn việc con; không có task gắn project/group chung. Không ghi tiêu đề, mô tả, UserId hoặc tên nhân viên vào tài liệu này. Không suy rằng các task đã lưu trữ được phép xóa hoặc tự khôi phục.

Các kiểm tra aggregate hiện ghi nhận 0 trường hợp: shared thiếu branch; group chung thiếu branch; cha/con khác visibility/branch/department; creator/assignee inactive; cùng người cùng task ở nhiều nhóm cá nhân; PendingReview không có review mở; nhiều review mở trên cùng task. Không có notification Category.Work hoặc Target.WorkTask. Chưa có workspace/member mới trong mã hoặc database.

HRM_DB có 58 migrations, cuối `20261204081048_AllowSystemWorkflowReassignment`. Đã có AddWorkManagement, AddWorkTaskReviews, AddWorkTaskAttachments, AddSharedWorkspaces và AuthorizationV2. Metadata cột/FK được kiểm đọc, FK công việc đang enabled/trusted. Schema hiện giữ Cascade ở một số chi tiết task và nối nhóm cá nhân; vì vậy chỉ soft archive, không gọi hard-delete task.

Bằng chứng nội bộ: `artifacts/workspace-phase0-inventory.sql` và `.txt`. File SQL chỉ SELECT và SET timeout/NOCOUNT. Không chứa DROP/ALTER/INSERT/UPDATE/DELETE/seed/migration. Không xuất nội dung nhân sự nhạy cảm.

## 2. Quyết định đối với dữ liệu đang có

**Không cần tự tạo workspace để chứa dữ liệu hiện tại.** Giữ nguyên cả 5 WorkTaskId, ParentTaskId, IsArchived, quyền, 19 history, 3 nhóm và 1 liên kết. WorkTask.WorkspaceId mới nullable; 5 task Private cũ tiếp tục có nguồn Cá nhân. Không tái sử dụng WorkProject hoặc giả định creator là owner của một workspace chung.

Không xóa WorkProjects/WorkProjectMembers dù hiện rỗng. Không xóa WorkGroups, Branch.WorkScope hoặc cột legacy ở giai đoạn nền tảng. Bỏ khả năng tự sinh phạm vi theo cơ cấu trong luồng mới sau khi preflight và mapping được duyệt; không xóa cơ cấu nhân sự.

Không sao chép task vào Cá nhân. WorkPersonalGroupTask được giữ nguyên và tiếp tục chỉ là phân loại riêng. Không chuyển liên kết đó thành WorkGroupId. Task đã archived chỉ nằm trong luồng thùng rác/khôi phục khi tính năng đó được triển khai và có quyền; không tự xuất hiện trong danh sách hoạt động.

## 3. Nếu dữ liệu cũ phát sinh thêm trước triển khai

| Loại dữ liệu | Hướng xử lý dự kiến | Điều kiện dừng |
| --- | --- | --- |
| Private, không project, không shared group | Giữ WorkspaceId=null, ID và ACL trực tiếp cũ | Không xác định được nguồn hoặc tree có quan hệ khác nguồn |
| Shared theo Branch/Department | Lập mapping tường minh sang workspace do người dùng chọn | Chưa xác nhận owner/member/manager và mức privacy |
| WorkProject/WorkProjectMember hoặc task có ProjectId | Giữ bảng và khóa; đề xuất mapping workspace/group trên báo cáo riêng | Không tự biến Project.Manager thành owner hoặc project member thành workspace manager |
| WorkGroup còn legacy scope | Thêm WorkspaceId chỉ khi owner/mapping đã duyệt; giữ group Id | Group chứa task khác nguồn/khác cây; task/group mapping mâu thuẫn |
| Cây cha/con | Chuyển cả cây một transaction, giữ Id/ParentTaskId | Cycle, sâu quá giới hạn, thiếu cha, task đang đồng thời thay đổi |
| Link nhóm cá nhân | Giữ link; lọc quyền nguồn khi đọc | Có nhiều group của cùng người cho một task, cần chọn chính sách trước unique constraint mới |
| File/history/comment/checklist/review | Giữ bản ghi và đường dẫn/storage gốc; ACL theo task | Metadata/file mất đồng bộ, dữ liệu trạng thái không hợp lệ |
| Nhân viên nghỉ việc/owner thiếu account | Giữ lịch sử; không auto cấp người thay thế | Chưa có người chịu trách nhiệm và quy trình bàn giao được xác nhận |

Membership không được suy ra từ danh sách nhân viên đang cùng đơn vị, assignee hoặc creator để “cho đủ dữ liệu”. Báo cáo đề xuất chỉ liệt kê candidate, không ghi grant. Mọi dữ liệu chưa được duyệt giữ nguyên; không đưa nó ra public/shared mặc định và không gỡ đường đọc cũ cho tập đó.

Manifest chuyển đổi tương lai gồm: SourceKind/SourceId, WorkTaskId, WorkGroupId, ParentTaskId, OriginalVisibility/Branch/Department/Project, TargetWorkspaceId, OwnerEmployeeId, MemberIds/Roles, Privacy, BeforeRowVersion, quyết định, lý do, người xác nhận/thời điểm. Manifest chứa Id nhân viên chỉ lưu nơi nội bộ được bảo vệ, không đưa vào tài liệu công khai. Không ghi nội dung task/file nhạy cảm.

## 4. Các đợt schema và dữ liệu phải tách biệt

1. **Schema additive:** tạo các bảng nền tảng được duyệt, thêm nullable WorkspaceId/index/FK Restrict. Không DML chuyển task và không cấp quyền trong migration này. Snapshot phải khớp Models/Fluent API; review script SQL trước khi phê duyệt áp dụng.
2. **Catalog:** append metadata quyền mới với ID ổn định; không seed default/role/user grant. Các grant mới cần manifest phê duyệt riêng. Không chạy migration V1 cũ để tạo quyền.
3. **Mapping có phê duyệt:** chỉ nếu preflight còn dữ liệu shared/project thực. Tool hỗ trợ dry-run, validation, log before/after và idempotency; không gọi từ startup hoặc EF migration tự động.
4. **Chuyển UI/guard:** chỉ sau khi đúng schema và mapping; nguồn cũ chưa xử lý bị giữ lại theo chế độ có kiểm soát, không trả ra cho member mới. Không bỏ guard V2 hoặc đổi quyền đơn từ.
5. **Nghiệm thu rồi kích hoạt:** cần phê duyệt riêng cho môi trường SQL test, migration thật, restart Production và phát hành. Debug phải dừng theo khóa triển khai hiện có.

Với số liệu hiện tại, đợt mapping 3 không có shared/project cần chuyển. Không vì tập rỗng mà bỏ qua preflight sau này. Chưa chạy bất kỳ bước nào ở trên.

## 5. Kiểm tra bảo toàn, chạy lại và lỗi giữa chừng

- Preflight so số lượng, tập primary key, parent/group/project FK, IsArchived, enum/status, RowVersion; kiểm workspace/tab của từng cohort đã được duyệt. Kiểm schema history trước/sau.
- Baseline nội bộ cho 5 task, 19 histories, 3 groups, 1 link; nếu dữ liệu có thêm thì ghi baseline mới và yêu cầu rà, không ép khớp số liệu cũ bằng xóa.
- Không đổi WorkTaskId, không `INSERT ... SELECT` để tạo bản sao task theo user/workspace. Dữ liệu chuyển chỉ update tham chiếu có điều kiện và RowVersion đúng baseline.
- Idempotency theo SourceKind/SourceId và manifest version; unique mapping cho một task/group. Chạy lại manifest đã commit là no-op, không tạo workspace/task/member trùng.
- Transaction theo cây/nhóm liên quan, thứ tự lock ổn định; kiểm quyền/membership trước commit. Xung đột phiên bản, cycle, owner/member chưa rõ hoặc file thiếu => dừng tập đó, báo cáo, không bỏ qua để PASS.
- Giữ checksum/hashes nội bộ của giá trị quan trọng trước/sau trong phạm vi được duyệt; không công bố JSON nội dung task.
- Backup HRM_DB và runtime file chỉ thực hiện khi được phê duyệt theo quy trình phát hành hiện có; không tự tạo/copy/restore database cho kiểm thử.

## 6. Rollback an toàn

Schema additive có thể để nguyên khi tắt UI mới; không Down/drop bảng sau khi đã có dữ liệu mới. Không tự restore HRM_DB từ backup hoặc ghi đè dữ liệu người dùng phát sinh.

**Không rollback mù về binary cũ sau khi đã có dữ liệu workspace mới.** Mã cũ xét Branch/Department hoặc quan hệ creator/assignee mà chưa xét membership mới; có thể làm lộ dữ liệu sau khi loại thành viên. Chỉ rollback về bản đã có compatibility guard và được kiểm ACL tương đương, hoặc đưa module vào trạng thái bảo trì có kiểm soát để sửa tiến. Không dùng Visibility cũ làm shortcut giải quyết quyền.

Nếu cần hoàn tác mapping, dùng manifest before/after + phiên bản hiện tại: chỉ hoàn tác row chưa bị nghiệp vụ mới thay đổi. Khác RowVersion phải báo xung đột cho người dùng, không cưỡng bức. Không xóa lịch sử đã ghi; thêm log hoàn tác.

## 7. Cổng phê duyệt

Giai đoạn 0 chỉ hoàn thành báo cáo. Trước Giai đoạn 1 cần duyệt kiến trúc, privacy và semantics quyền nguồn/Cá nhân. Trước mọi SQL có ghi cần quyết định môi trường test và lệnh cụ thể. Trước triển khai thật cần kiểm kê mới, manifest migration/grant/mapping (nếu có), kế hoạch downtime/rollback và phê duyệt phát hành. Chưa có quyền tự seed, backfill hoặc tái tạo các database test vừa dọn.
