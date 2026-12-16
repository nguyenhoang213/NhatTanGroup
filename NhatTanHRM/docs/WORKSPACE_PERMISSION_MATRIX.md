# Ma trận quyền không gian công việc

## Ma trận quyền hiện hành sau tái cấu trúc

Giữ nguyên catalog IDs1–174, categories/dependencies và quy tắc V2 AND source membership/capability AND task ACL/ownership/privacy. Không còn RuntimeBundle hoặc release admission để cho phép admin ghi quyền; mọi ghi vẫn cần verified singleton SuperAdmin, transaction/concurrency/reason và audit. Không auto-grant IDs149–174; catalog được thêm bằng9 EF migrations hiện có, không ghi đè role/default/user grants. Registry ánh xạ endpoint được giữ, bỏ hash và hardcoded count lúc startup. Các cờ readiness được bỏ; quyền Report/Export/Restore/ManageDocuments vẫn cần được quản trị cấp phù hợp. Xem [báo cáo refactor](ARCHITECTURE_SIMPLIFICATION.md). Các ma trận Phase phía dưới giữ lịch sử nghiệp vụ, không còn các cổng phát hành hoặc SchemaReady.


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Hiện hành Giai đoạn 8

Catalog **workspace-8**, registry **endpoint-workspace-8.0/263 declarations**. Append Report172/Export173 (PersonalWorkTasks), WorkReports.Export174 (Management); DefaultEligible=false, không grant. IDs1–171 giữ nguyên. Quyền personal Report phụ thuộc View; Export phụ thuộc View+Report. WorkReports.Export phụ thuộc WorkReports.View. Chi tiết: [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md).

| Đường báo cáo | Quyền và guard |
| --- | --- |
| Personal overview/report | Report172 + View; RelationPredicate AND Reportable; task chung thêm SharedView/membership/privacy/capability Report |
| Workspace overview/report | Report172 + View/SharedView, membership và capability Report, ACL từng task; owner/manager không bypass Private |
| Management | WorkReports.View + PersonalWorkTasks.View; ScopeSnapshotV2.Predicate AND source/task ACL/capability; shared cần SharedView |
| Personal/workspace Excel | Export173 + dependencies, capability Export và Report từng nguồn, recheck current ACL |
| Management Excel | Export174 + View; giao scope hai quyền, source/task guards như báo cáo; không xuất tập partial khi nguồn thiếu capability |
| Dropdown/counter/group/drilldown | Cùng authorized query trước projection/count/SQL group/paging; không lộ nhóm/nhân viên/nguồn ngoài tập được xem |

MembersCanExport nay có backend, không tự cấp V2. Nguồn archived đọc báo cáo theo policy cũ, export bị từ chối; không mutation trong GET. ReportingReady=false chặn resolver/action và UI link;7 gates cũ/hai worker giữ nguyên. Không xác minh quyền tài khoản thật. Các ma trận GĐ7 trở xuống là lịch sử.

## Hiện hành Giai đoạn 7

Catalog workspace-7, registry endpoint-workspace-7.0/**262 declarations**. Thêm append-only Restore170 và ManageDocuments171, DefaultEligible=false, không tự grant. Nội dung GĐ6 bên dưới là lịch sử; thiết kế chi tiết tại [WORKSPACE_PHASE7_DESIGN.md](WORKSPACE_PHASE7_DESIGN.md).

| Thao tác | Điều kiện bổ sung ngoài readiness và tài khoản/employee hợp lệ |
| --- | --- |
| Collaboration/trash | View; SharedView khi nguồn chung; source ACL/privacy trước cap100 |
| Restore task | Restore170, quyền xem hiện hành, creator hoặc manager nguồn theo policy; cha/nhóm/nguồn hoạt động; token task, roster/workflow/review hợp lệ |
| Restore checklist/tệp | Checklist/Attach tương ứng, CanWorkOnTask, token task và guards trạng thái; tệp cần bản gốc và quyền người tải/creator |
| Preference | SavePreference hiện có; chỉ user hiện tại, đủ6 loại/token; audit riêng tư |
| Document đọc/tải | View/SharedView/membership; tải thêm Download và capability nguồn |
| Document upload/archive/restore | ManageDocuments171 và quản lý nguồn, workspace token; đổi trạng thái thêm document token |
| Inbox/Open/push/reminder | Kiểm lại quyền V2, membership/privacy và preference/channel; worker không có đặc quyền bỏ qua |


## Hiện hành Giai đoạn 6

Catalog giữ **workspace-4/IDs1–169**; không thêm permission/grant. Registry **endpoint-workspace-6.0/255 declarations** khớp discovery. Tất cả endpoint mới ở MyWork, dùng source View/SharedView và các guard bổ sung:

| Endpoint | Điều kiện bổ sung |
| --- | --- |
| Repeating GET | Collections lọc nguồn hiện hành; từng version/child còn phải thỏa snapshot audience; schedules chỉ owner và còn nguồn/đích |
| CopyTask GET/POST | Create; POST xác minh SourceHash và RequestId/hash; đích chung SharedCreate/Create capability, mọi người qua Assign/member/active/reviewer checks |
| SaveTemplate POST | Create + toàn cây đọc được; cập nhật template chỉ owner, đúng source và RowVersion; SourceHash không stale |
| TemplateVersion GET | Create + version không archive, hash hợp lệ, toàn cây nguồn hiện hành và audience ceiling của bản đó |
| ArchiveTemplate POST | Owner, source/version view còn hợp lệ, RowVersion; không xóa dữ liệu |
| Schedule GET/POST | Owner khi đọc/sửa; tạo/sửa cần Create và source/version/target permissions/scopes, schedule RowVersion |
| PreviewSchedule POST | Cùng validate source/version/target/rule như lưu, không tạo business rows |
| ChangeSchedule POST | Owner + current source/đích view + RowVersion; resume cần Create/target/reviewer validation đầy đủ |

Sáu POST có anti-forgery. Worker kiểm quyền bằng OwnerUserId/EmployeeId, không cấp quyền dịch vụ hoặc dùng SuperAdmin để thay actor. RepeatingReady/Enabled/Production gates đứng trước SQL scope. Schedule audit chỉ owner có nguồn/đích và version references còn được xem; occurrence task link chỉ từ Readable. Current owner/manager/SuperAdmin không tự đọc Private snapshot. Không mang ACL nguồn vào nguồn đích thiếu membership.

Các ma trận GĐ5 trở xuống là lịch sử. SQL/HTTP auth/concurrency thật chưa nghiệm thu; xem [thiết kế GĐ6](WORKSPACE_PHASE6_DESIGN.md).

---

## Hiện hành Giai đoạn 5

Catalog giữ **workspace-4/IDs1–169**; không thêm hoặc cấp quyền thật. Registry **endpoint-workspace-5.0**, **245 declarations** khớp discovery. Năm endpoints mới dùng quyền hiện có:

| Endpoint | Quyền và điều kiện |
| --- | --- |
| Workspaces.Metadata GET | PersonalWorkTasks.View AND SharedView; member hiện hành |
| Workspaces.SaveMetadata POST | PersonalWorkspaces.Configure159; owner/manager hiện hành, workspace active, workspace RowVersion và anti-forgery |
| MyWork.SaveTaskMetadata POST | PersonalWorkTasks.Edit161 AND View/SharedView theo nguồn; Edit capability/relationship, task RowVersion/anti-forgery, không closed/review/request pending |
| MyWork.DependencyTasks GET | Edit161 + source view/capability/relationship; kết quả từ Readable, cùng nguồn |
| MyWork.SaveDependency POST | Edit161 + source view/capability/relationship; hai đầu đọc được, task RowVersion/anti-forgery; same-source/cycle và trạng thái được kiểm tại command |

ChangeStatus chuẩn và tùy chỉnh dùng Progress/Review hiện có cùng workflow GĐ4; không thêm grant theo custom status/label/field. Same-canonical change chỉ assignee đủ quyền, đã tiếp nhận, còn mở, không request pending. Metadata không cấp quyền đọc task; field/label filter không bypass ACL trước count/paging. Hidden dependency không trả title/ID. Cấu hình metadata không cho manager truy cập private task.

Chi tiết tại [thiết kế GĐ5](WORKSPACE_PHASE5_DESIGN.md). Chưa nghiệm thu HTTP/auth thật. Các ma trận GĐ4 trở xuống là lịch sử.

---

## Ma trận Giai đoạn 4 đã chốt

Catalog **workspace-4**, registry **endpoint-workspace-4.0**, **240 declaration** khớp MVC discovery. IDs1–162 giữ nguyên; append **Accept163, RequestExtension164, DecideExtension165, RequestTransfer166, DecideTransfer167, RequestReopen168, DecideReopen169** thuộc PersonalWorkTasks, DefaultEligible=false; không default/role/user grant thực tế.

| Thao tác | V2 + quan hệ/policy |
| --- | --- |
| Tiếp nhận/từ chối | Accept + View/SharedView, đúng current assignee, Pending/Todo, snapshot yêu cầu acceptance, task version |
| Gửi lại acceptance | Edit, organizer (creator hoặc owner/manager), source Edit capability, Declined/Todo, không request mở |
| Bắt đầu/progress/kết quả | Quyền hiện có Progress/SubmitResult, assignee, acceptance qua; không bypass từ Todo bằng progress |
| Submit review/complete | Progress; đúng assignee; snapshot checklist/con/result, không request mở, đúng step |
| Accept/rework review | Review, current designated reviewer khác assignee, đúng một open review; accept rating1–5/rework reason; snapshot constraints |
| Gia hạn request/decision | RequestExtension: assignee; DecideExtension: current creator/owner/manager đủ view/source quyền, shared không requester tự quyết |
| Transfer request/decision | RequestTransfer: assignee hoặc organizer; DecideTransfer: như quyết định gia hạn, cộng Assign scope/source capability cho target active/member/module access, không trùng reviewer |
| Reopen request/decision | RequestReopen: creator/assignee/organizer; DecideReopen: creator/owner/manager đủ quyền, terminal state và snapshot AllowReopen, reason |
| Withdraw | Quyền Request tương ứng và đúng requester, task + request version; không hard delete request |
| Đổi reviewer | Edit AND Review hiện có, organizer/source Edit capability; Assign scope/capability đích, active/member/View/SharedView/Review; reason/version, task chưa kết thúc, không request mở |

Mọi hàng đều phải qua active account/employee, task/source ACL, membership và workspace active. **Owner/manager/SuperAdmin không tự được xem Private.** CanDecide không thay thế ReadPredicate; private không có approver phù hợp thì không tạo request, không tự thêm follower/grant.

Ngoại lệ đã duyệt: task Cá nhân do actor tạo được tự quản request, dù giao cho người khác; không áp sang shared và không bỏ lệnh cấm assignee tự nghiệm thu. Không có ANY/ALL hoặc nhiều reviewer. Assignee nghỉ việc có thể được organizer đủ quyền đề xuất thay thế; shared vẫn cần approver khác. Không cho nghiệp vụ mới mở quyền HR/contract/attendance/đơn từ.

Quyền mới chỉ là metadata nguồn. Chưa áp migration, chưa đổi tài khoản thật. Target lookup shared chỉ member hiện hữu và active; personal theo scope Assign hiện có. Quyết định luôn kiểm lại target/scope/membership và parent+request version phía server.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Bắt đầu Giai đoạn 4 — chờ quyết định nghiệp vụ

Ma trận quyền GĐ4 đang chờ D04/D05 để xác định người gửi/người quyết định và self-approval. Chưa append mã quyền GĐ4 hoặc cấp grant. Catalog workspace-3/IDs1–162 và registry 233 declaration bên dưới vẫn là trạng thái mã hiện tại; source ACL/Private/membership không thay đổi. Xem [thiết kế đề xuất](WORKSPACE_PHASE4_DESIGN.md).

---

## Ma trận bổ sung Giai đoạn 3

Catalog **workspace-3**, registry **endpoint-workspace-3.0**, **233 declaration** khớp discovery. Append **PersonalWorkTasks.Edit (161)** và **PersonalWorkTasks.MoveSpace (162)**; DefaultEligible=false, không copy quyền Create/Progress/SharedCreate, không cấp tài khoản thật. IDs1–160 giữ nguyên. MembersCanEditTasks nay hoạt động; Export vẫn vô hiệu hóa và server từ chối bật.

| Thao tác | Quyền và điều kiện |
| --- | --- |
| Edit nội dung | View + Edit, SharedView khi có nguồn; membership/active account/Private ACL; owner/manager không tự xem Private. Member thêm MembersCanEditTasks, quan hệ creator/assignee/collaborator |
| Edit tổ chức | Như Edit, thêm actor là creator hoặc source owner/manager; target mới active/có quyền module, Assign scope + MembersCanAssignTasks khi giao người khác, SelfAssign khi tự giao mới |
| Đổi nhóm trong Edit | Thêm PersonalWorkspaces.MoveTask, capability ManageGroups, workspace version, root/cả cây; không dùng Edit để tránh quyền chuyển nhóm |
| Chuyển không gian | View/Edit/MoveSpace; source Edit capability và organizer trên từng task; destination View/SharedView/Create/SharedCreate và Create/Assign capabilities. Root task/source/destination versions; tất cả người liên quan trong nguồn đích, không tự thêm/drop. Cá nhân đích chỉ khi actor tạo toàn cây |
| Checklist sửa/archive | PersonalWorkTasks.Checklist, View/SharedView, quan hệ creator/assignee/collaborator, task version; source active |
| File archive | PersonalWorkTasks.Attach và source Attach capability, View/SharedView, người upload hoặc creator và quan hệ xử lý task; không xóa file/metadata |
| File download | PersonalWorkTasks.Download + source Download capability + source/task ACL; archived file bị từ chối cả URL trực tiếp |
| Bình luận sửa | PersonalWorkTasks.Comment + source Comment capability + View/SharedView; chỉ tác giả được sửa nội dung |
| Bình luận ẩn | Như Comment; tác giả hoặc creator task; giữ dữ liệu/history |
| Nhắc tên | Comment/quan hệ xử lý; từng recipient phải active và qua View/SharedView/membership/privacy của task. Nhắc tên không tạo participant/grant; không lộ task cho người ngoài nguồn |
| Bulk priority | Kiểm Edit từng task, không chỉ kiểm View của endpoint |
| Bulk archive | Kiểm Delete/capability/creator/version từng task; không có child active ngoài tập lựa chọn |
| Bulk personalGroup | PersonalWorkGroups.Edit và View/SharedView từng task; group thuộc actor. Có thể phân loại nguồn archived vì không sửa nguồn |

Tìm người cho form Create/Edit dùng Create OR Edit và scope Assign; dữ liệu đang chọn trong Edit chỉ lấy từ task đã được phép xem. Lookup mention chỉ trả người trong audience task, POST kiểm lại quyền hệ thống recipient. Tất cả POST có antiforgery; content IDs phải thuộc đúng TaskId. SQL token/concurrency và mục tiêu ngoài nguồn chưa được kiểm HTTP/SQL thật.

Không cấp quyền HR/contract/attendance/approval từ vai trò workspace. SuperAdmin vẫn không tự vượt membership/Private guard của task. Không có quyền bulk độc lập: endpoint chỉ mở bằng View rồi lớp WorkTaskEditor bắt buộc quyền của từng thao tác/từng item trước khi ghi.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Ma trận hiệu lực Giai đoạn 2

Catalog **workspace-2**, registry **endpoint-workspace-2.0**, **223 declaration** khớp MVC discovery. IDs 1–158 giữ nguyên; thêm metadata 159 PersonalWorkspaces.Configure và 160 PersonalWorkspaces.MoveTask, DefaultEligible=false; không grant/default/role/user copy. MyWork.RestoreGroup dùng PersonalWorkGroups.Edit hiện có.

| Thao tác | V2 bắt buộc | Owner/Manager | Member thường |
| --- | --- | --- | --- |
| Cấu hình quyền/riêng tư mặc định | PersonalWorkspaces.Configure | Có, không gian active và version đúng | Không |
| Sửa thông tin/default view | PersonalWorkspaces.Edit | Có | Không |
| Tạo task | PersonalWorkTasks.View/SharedView/Create/SharedCreate | Qua V2/quy tắc task | Thêm MembersCanCreateTasks |
| Giao người khác | WorkTasks.Assign và scope target, các quyền tạo task | Người nhận active và cùng nguồn | Thêm MembersCanAssignTasks |
| Tự giao | Các quyền tạo task | Theo quyền hệ thống | Thêm MembersCanSelfAssign |
| Bình luận/đính kèm/tải | PersonalWorkTasks.Comment/Attach/Download, View/SharedView | Qua ACL task | Thêm MembersCanComment/Attach/Download |
| Tạo nhóm chung | PersonalWorkspaces.CreateGroup | Có | Thêm MembersCanCreateGroups |
| Sửa/archive/restore nhóm chung | PersonalWorkspaces.EditGroup | Có | Thêm MembersCanManageGroups |
| Chuyển nhóm nguồn | PersonalWorkspaces.MoveTask, View/SharedView | Qua ACL toàn cây | Thêm MembersCanManageGroups và quan hệ creator/assignee/collaborator |
| Lưu trữ task | PersonalWorkTasks.Delete (hoặc WorkManagement.Delete trên đường quản lý) | Qua quan hệ/scope riêng của endpoint | Thêm MembersCanArchiveTasks |
| Báo cáo/thống kê thành viên | WorkReports.View và scope | Qua ACL task, không được xem Private nếu không liên quan | Thêm MembersCanViewReports |
| Cột/bộ lọc/view riêng | PersonalWorkTasks.SavePreference | Chỉ UserId hiện tại | Như owner, membership nguồn bắt buộc |
| Nhóm cá nhân create/edit/archive/restore | PersonalWorkGroups.Create/Edit/Delete/Edit | Chỉ nhóm của mình; Edit không cấp Delete | Như owner |
| Tiến độ/checklist/trạng thái/nghiệm thu | V2 và quy trình/quan hệ hiện tại | Không tự có quyền trên task | Giữ quyền nghiệp vụ đã có |
| MembersCanEditTasks/Export | Chưa có endpoint đầy đủ | Server từ chối bật | UI vô hiệu hóa, không cấp quyền |

| Privacy nguồn | Người trực tiếp liên quan còn membership | Owner/Manager không liên quan | Member không liên quan | Đã mất membership |
| --- | --- | --- | --- | --- |
| Public | Có đủ V2 | Có đủ V2 | Có đủ V2 | Không |
| Restricted | Có đủ V2 | Có đủ V2 | Không | Không |
| Private | Có đủ V2 | Không | Không | Không |

Không gian archived: đọc/tải/báo cáo theo quyền còn được phép; tạo/sửa task, nhóm, cấu hình, chuyển nhóm bị chặn; restore workspace giữ owner-only. Phân nhóm cá nhân/layout chỉ thay dữ liệu của mình nên không sửa nguồn archived. Không có quyền cá nhân mới cho module nhân sự/đơn từ. Mất membership làm mất dữ liệu ở Cá nhân, URL, file, tìm kiếm, thống kê và notification destination theo source predicate hiện có.

---

### Hồ sơ giai đoạn trước (để đối chiếu, không là trạng thái mới nhất)

## Ma trận thực tế sau Giai đoạn 1

Người dùng đã duyệt ba tầng và chính sách thu hồi/riêng tư; chưa cấp quyền tài khoản thật. Catalog `workspace-1`, registry `endpoint-workspace-1.0` có 220 declaration khớp discovery (thêm 13 declaration Workspaces).

### Quyền mới đã có trong mã/migration

`PersonalWorkspaces.Create` (149), `Edit` (150), `ManageMembers` (151), `ManageRoles` (152), `TransferOwnership` (153), `Archive` (154), `Restore` (155), `CreateGroup` (156), `EditGroup` (157); `Workspaces.AddMember` (158).

IDs 1–148 giữ nguyên. Chín mã PersonalWorkspaces thuộc Personal, AddMember thuộc Management. Cả mười hàng metadata đều DefaultEligible=false; không INSERT DefaultPermissions/RoleGrants/UserOverrides. Không thêm PersonalWorkspaces.View: tham gia/xem workspace đi qua PersonalWorkTasks.View hiện có + membership; xem task chung còn cần SharedView. Lookup/add/role/transfer target cần Workspaces.AddMember với scope nhân viên đích, là check riêng, không dependency trộn category.

| Thao tác | Owner | Manager | Member |
| --- | --- | --- | --- |
| Xem workspace/tab/member | View và membership hiệu lực | Như owner | Như owner |
| Xem Private | Chỉ khi trực tiếp liên quan | Chỉ khi trực tiếp liên quan | Chỉ khi trực tiếp liên quan |
| Xem Shared | View/SharedView + membership | Như owner | Như owner |
| Tạo workspace | Chỉ khi có Create riêng | Chỉ khi có Create riêng | Chỉ khi có Create riêng |
| Sửa thông tin | Edit | Edit; không tăng capability | Không |
| Thêm/loại member thường | ManageMembers; thêm target cần AddMember scope | Như owner, không đụng manager/owner | Không |
| Chỉ định/hạ manager | ManageRoles + target hợp lệ | Không | Không |
| Chuyển chủ | TransferOwnership + member đích active + AddMember scope | Không | Không |
| Archive/Restore | Quyền riêng tương ứng | Không | Không |
| Tạo/sửa nhóm chung | CreateGroup/EditGroup | Như owner | Không ở GĐ1 |
| Tạo/giao việc chung | View/SharedView/Create/SharedCreate và Assign nếu giao người khác | Như owner | Thêm cờ MembersCanCreateTasks/MembersCanAssignTasks; không vượt Assign scope |
| Sửa trạng thái/tiến độ/tài liệu | Theo quyền và quan hệ task hiện tại | Không tự có quyền thực hiện/nghiệm thu | Như quan hệ được giao |
| Sắp xếp/ghim tab | SavePreference, chỉ user hiện tại | Như owner | Như owner |
| Nhóm cá nhân của việc chung | PersonalWorkGroups.Edit + quyền nguồn | Như owner | Như owner |

Owner luôn là một người, không có role follower ở workspace. Tất cả endpoint kiểm tra server; manager không được tự nâng vai trò. Trách nhiệm assignee/ReviewerEmployeeId/participant Reviewer chưa kết thúc chặn loại member; danh sách chặn chỉ trả các việc người thao tác được xem. Private không có ngoại lệ quản trị tự động, kể cả V2 SuperAdmin qua được quyền chức năng.

MyWork Index/Details/POST/Download và notification destination dùng lại nguồn; management/report giao scope V2 với nguồn được phép. Source-read và direct relationship là hai điều kiện khác nhau: một task Shared không liên quan có thể nằm trong workspace nhưng không nằm trong Cá nhân. Mọi task chung mất membership đều bị loại, ngay cả khi vẫn là creator/assignee/reviewer hoặc còn link nhóm cá nhân.

Các quyền Configure/Report/Export/ManageFields/Recurrence nêu trong đề xuất GĐ0 phía dưới **chưa thêm** vì chưa có endpoint giai đoạn đó. Tạo/giao công việc không cấp ngược quyền V2 khác hoặc quyền nhân sự/đơn từ.

---

## Hồ sơ Giai đoạn 0 — giữ để đối chiếu lịch sử

Giai đoạn 0 — đề xuất chờ duyệt ngày 05/12/2026. Chưa thêm catalog, cấp quyền tài khoản hay thay engine V2. Quy tắc privacy và xuyên cơ sở còn chờ D01–D03 trong [thiết kế](WORKSPACE_DESIGN.md).

## 1. Công thức quyền

`Allowed = tài khoản/nhân viên hoạt động AND Authorization V2 cho thao tác AND quyền nguồn không gian AND quyền trên task AND quy trình/trạng thái/version hợp lệ`.

V2 tiếp tục xử lý Default/Role/User, UserDeny, dependency, phạm vi và SuperAdmin đã xác minh. Vai trò Owner/Manager/Member chỉ có ý nghĩa bên trong workspace; không cấp quyền HR, hợp đồng, chấm công, đơn từ. Không gán role Identity mới theo từng workspace. Không suy danh sách thành viên từ phòng ban/chi nhánh.

Private chưa có ngoại lệ quản trị được duyệt: việc V2 trả Allowed cho SuperAdmin không tự bỏ guard privacy/membership. Không sửa precedence engine. Mọi ngoại lệ nội dung đặc biệt nếu được duyệt sau phải là business guard tường minh, có audit và kiểm thử, không thêm bằng vai trò Admin.

## 2. Quyền hiện có trong catalog runtime và database

| Mã thực tế | Sử dụng tiếp |
| --- | --- |
| `PersonalWorkTasks.View/Create/Delete` | Cổng xem, tạo, lưu trữ task; Delete hiện thực chất IsArchived |
| `PersonalWorkTasks.Progress/SubmitResult/Review` | Tiến độ/kết quả/nghiệm thu; không thay luồng duyệt đơn |
| `PersonalWorkTasks.Checklist/Comment/Attach/Download` | Từng thao tác vẫn phải có quyền, không suy từ membership |
| `PersonalWorkTasks.SavePreference` | Tùy chọn cá nhân, không được đổi tùy chọn user khác |
| `PersonalWorkTasks.SharedView/SharedCreate` | Giữ code để tương thích, guard nguồn chuyển sang membership; không chuyển SharedCreate thành quyền tạo workspace |
| `PersonalWorkGroups.View/Create/Edit/Delete` | Chỉ nhóm cá nhân; không dùng để quản lý nhóm chung |
| `WorkTasks.Assign` | Scope đối tượng nhân viên khi giao người khác, kể cả member của workspace |
| `WorkManagement.View/Delete` | Quản lý theo scope hiện hành, bổ sung privacy/task guard; không đồng nghĩa nội dung private được xem |
| `WorkReports.View` | Giữ báo cáo quản lý có scope; thêm membership/privacy, không dùng branch làm workspace |

Kiểm kê có 21 mã liên quan, tất cả IsActive và DefaultEligible. Có 17 hàng DefaultPermission ở nhóm Personal; bốn mã quản lý không có Default. Có 2 RoleGrant/mã trừ PersonalWorkTasks.Delete, SubmitResult, SavePreference không có RoleGrant. Không có UserAllow/UserDeny cho 21 mã ở thời điểm SELECT. Đây là số hàng cấu hình, **không phải số người được quyền hiệu lực**. Không suy ai là owner/manager từ số liệu này; không xuất UserId/RoleId/thông tin nhân sự vào tài liệu.

`PermissionService.V2` còn nhận alias WorkTasks.* từ controller cũ rồi ánh xạ PersonalWorkTasks.*; WorkTasks.Manage ánh xạ WorkManagement.View/Delete theo action. Resolver/registry sử dụng code V2 thật. `WorkReports.Export` chỉ có lịch sử V1, không nằm catalog hoạt động và chưa có endpoint export hiện tại.

## 3. Bổ sung catalog theo endpoint thật, không tự cấp

Tên dưới đây là đề xuất; chỉ append ở cuối catalog khi giai đoạn có endpoint, giữ nguyên tất cả ID cũ. Không chèn vào giữa các Module vì ID = thứ tự khai báo. Migration chỉ metadata permission/dependency, không copy grant từ SharedCreate/Manage/role Admin.

| Mã dự kiến | Category | Đối tượng/ý nghĩa | Đợt |
| --- | --- | --- | --- |
| `PersonalWorkspaces.View` | Personal | Xem tab/member của workspace được tham gia; phụ thuộc business guard member/owner | 1 |
| `PersonalWorkspaces.Create` | Personal | Người có quyền tự tạo; owner mặc định là nhân viên hiện tại | 1 |
| `PersonalWorkspaces.Edit` | Personal | Owner/manager sửa thông tin trong workspace | 1 |
| `PersonalWorkspaces.ManageMembers` | Personal | Owner/manager thêm/loại thành viên thông thường | 1 |
| `PersonalWorkspaces.ManageRoles` | Personal | Chỉ owner bổ nhiệm/hạ manager | 1 |
| `PersonalWorkspaces.TransferOwnership` | Personal | Chỉ owner chuyển chủ, transaction một chủ | 1 |
| `PersonalWorkspaces.Archive/Restore` | Personal | Owner thực hiện vòng đời workspace | 1 |
| `Workspaces.AddMember` | Management | Kiểm scope từng nhân viên khi lookup/thêm từ nhiều cơ sở; không là cổng xem task | 1 |
| `PersonalWorkspaces.Configure` | Personal | Owner/manager sửa capability/rules đúng giới hạn | 2 |
| `PersonalWorkspaces.CreateGroup/ManageGroups` | Personal | Quyền thao tác nhóm chung, không tạo member ở nhóm | 1/2 |
| `PersonalWorkTasks.Edit` | Personal | Form sửa đầy đủ; kiểm từng field/assignment/role/version | 3 |
| `PersonalWorkTasks.Accept/RequestExtension/DecideExtension/RequestTransfer/DecideTransfer/Reopen` | Personal | Tách endpoint vận hành khi có nghiệp vụ thật | 4 |
| `PersonalWorkspaces.ManageStatuses/ManageLabels/ManageFields` | Personal | Quản lý metadata có version, không vượt transition chuẩn | 5 |
| `PersonalWorkspaces.ManageTemplates/ManageRecurrence` | Personal | Mẫu/định kỳ; không đồng nghĩa cho worker chạy | 6 |
| `PersonalWorkTasks.Restore`, `PersonalWorkspaces.ManageDocuments` | Personal | Restore task và tài liệu chung; không hard-delete | 7 |
| `PersonalWorkspaces.Report/Export` | Personal | Báo cáo/xuất trong workspace có membership và capability | 8 |

Copy dùng Create + View nguồn; chọn assignee khác cần Assign. Xử lý bulk không có quyền tổng quát bỏ qua quyền từng task. Nếu mở rộng export quản lý ngoài workspace thì thiết kế thêm endpoint/mã riêng ở GĐ8, không tự khôi phục grant lịch sử WorkReports.Export.

Các code Personal mới vẫn dùng self-path V2: kiểm quyền chức năng ở resource nhân viên hiện tại, sau đó member/privacy/task guard độc lập. **Đây không phải quyền đọc toàn công ty**. AddMember/Assign là các check management riêng trên nhân viên đích và scope chung tài khoản, không khai báo dependency liên category vì engine hiện yêu cầu dependency cùng category. Các dependency Report/Export/Download dùng cùng category; những yêu cầu khác loại được ghép AND ở resolver/evaluator hiện có. Cách áp scope quản lý xuyên cơ sở phải được duyệt D03.

## 4. Vai trò và capability

Các ô “Có” luôn có nghĩa **còn phải qua V2, task privacy, trạng thái và phạm vi**. Member capability mặc định đề xuất: chỉ xem theo privacy và xử lý việc được giao; mọi quyền cấu hình khác deny cho tới khi owner cấu hình. Không tự cấp tất cả quyền vì là member.

| Hành động | Owner | Manager | Member |
| --- | --- | --- | --- |
| Xem Public | Có | Có | Có nếu SharedView/View |
| Xem Restricted | Có | Có | Chỉ người liên quan trực tiếp |
| Xem Private | Chỉ khi được chỉ định | Chỉ khi được chỉ định | Chỉ khi được chỉ định |
| Sửa thông tin workspace | Có | Có trong giới hạn | Không |
| Thêm/loại member thường | Có | Có; không đụng owner/manager | Không |
| Bổ nhiệm/hạ manager | Có | Không | Không |
| Chuyển chủ | Có | Không | Không |
| Archive/restore workspace | Có | Không | Không |
| Cấu hình capability/rules | Có | Có nếu được phép Configure; không tăng vai trò | Không |
| Tạo task | Có | Có | CanCreateTasks |
| Giao người khác | Có + Assign | Có + Assign | CanAssignTasks + Assign |
| Tự giao | Có | Có | CanSelfAssign; không được chiếm việc người khác tùy tiện |
| Sửa task | Theo task policy | Theo task policy | CanEditTasks + quan hệ phù hợp |
| Checklist, tiến độ, kết quả | Theo vai trò task | Theo vai trò task | Người thực hiện + quyền từng thao tác |
| Nghiệm thu | Được chỉ định | Được chỉ định | Được chỉ định; có Review |
| Bình luận/đính kèm/tải | Theo capability, quyền và privacy | Như owner | CanComment/CanAttach/CanDownload tương ứng |
| Tạo/quản lý nhóm chung | Có | Có | CanCreateGroups/CanManageGroups tương ứng |
| Archive task | Có nếu được xem và có Delete | Như owner | CanArchiveTasks + quan hệ được duyệt |
| Báo cáo/xuất | Có nếu có quyền | Có nếu có quyền | CanViewReports/CanExport + quyền tương ứng |
| Nhóm cá nhân hóa việc chung | Chỉ nhóm của mình | Chỉ nhóm của mình | Chỉ nhóm của mình; không cần quyền sửa nhóm chung |

Owner không phải một manager thứ hai trong bảng Members. Vai trò hiệu lực owner lấy duy nhất từ OwnerEmployeeId; danh sách thành viên trả union owner + active members, loại trùng.

## 5. Ma trận đường truy cập

| Đường truy cập | Yêu cầu nguồn | Guard bắt buộc |
| --- | --- | --- |
| Tab Cá nhân/tìm kiếm/counter | PersonalWorkTasks.View | Quan hệ trực tiếp AND quyền nguồn; DISTINCT Id trước Count/paging |
| Tab nguồn chung | View + SharedView + PersonalWorkspaces.View | Membership hiện hành, privacy; không suy từ branch hoặc tab được lưu |
| Chi tiết bằng Id | View | Tải nguồn từ task, không tin space trên request; private theo chỉ định |
| Việc con/parent badge | View từng bản ghi | Cùng workspace; cha không cấp quyền con, con không lộ cha |
| Sửa tiến độ/trạng thái/kết quả | Quyền thao tác | Cùng command bất kể mở từ Cá nhân hay chung; acceptance/review guard giữ nguyên |
| Comment/checklist/file | Quyền tương ứng | Task accessible, source active cho write; MIME/path/size, CSRF và concurrency |
| MoveToGroup cá nhân | PersonalWorkGroups.Edit | Nhóm thuộc người hiện tại + quyền nguồn task; chỉ thay bảng nối |
| Move task/group/workspace | Edit + quyền nguồn/đích | Kiểm toàn cây, member/participant, không nới Private; transaction/version |
| Chọn người/thêm thành viên | Create/ManageMembers + AddMember hoặc Assign theo thao tác | Employee và account active, scope V2 đối tượng, distinct; manager không thêm manager |
| Báo cáo/Excel | Report/Export hoặc WorkReports.View | Cùng AllowedTasks trước aggregate/export; không lộ tên/nhãn private qua dropdown |
| Notification header/list/open/push | PersonalNotifications.* + task View | Kiểm nguồn lúc tạo, lúc đọc và ngay trước push/open; thu hồi membership làm notification không còn visible |
| Restore | Restore + role phù hợp | Kiểm membership, privacy hiện tại và workspace/group/task target; không phục hồi ACL lỗi thời |
| Cấu hình tab/cột | SavePreference | UserId từ principal; không dùng UserId gửi lên; workspace preference không tạo membership |

Từ chối khi tài khoản/nhân viên inactive dù membership còn lưu. Owner nghỉ việc giữ dữ liệu và audit, không tự cấp owner cho quản trị viên. Chuyển quyền khẩn cấp cần người dùng xác nhận quy trình riêng, không dùng nút bỏ qua guard.

## 6. Thu hồi và đồng thời

Loại thành viên và giao/chuyển việc phải dùng cùng cơ chế khóa workspace trong transaction; kiểm lại quyền trước write. Không tin cache theo session hoặc JWT claims chứa danh sách workspace lâu dài. Settings/membership có version, mọi cache có key version và bị vô hiệu khi thay đổi. Request tải file mới sau thu hồi phải bị chặn; không hứa thu hồi được byte đã tải trước đó hoặc thông báo đã tới thiết bị.

Tab/cột/group link chỉ là tùy chọn trình bày. Chúng không được xuất hiện trong công thức cấp quyền. Giữ link cá nhân lịch sử nhưng không trả row/title/count của task bị mất quyền. Re-add member không tự kích hoạt lại các quyền cấu hình đã bị từ chối; tính theo policy hiện hành.
