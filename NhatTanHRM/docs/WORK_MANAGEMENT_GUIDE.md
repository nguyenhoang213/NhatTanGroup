# Module Quản lý công việc

## Trang Báo cáo hợp nhất — 15/12/2026

Menu quản lý dùng một trang **Báo cáo công việc**, gộp tổng quan, tiến độ, kết quả/nghiệm thu, theo nhân viên, theo không gian, theo nhóm và danh sách chi tiết. Đường dẫn danh sách Quản lý công việc cũ chuyển sang báo cáo; xuất từ đường dẫn cũ cũng mở báo cáo để người dùng kiểm tra lại bộ lọc trước khi xuất. Không thay đổi grants hoặc lược đồ database.

Nhấn tên nhân viên, không gian, nhóm, chi nhánh hoặc phòng ban trong bảng tổng hợp (hoặc biểu đồ tương ứng) để mở modal công việc. Modal giữ bộ lọc và phạm vi của báo cáo, hiển thị 25 việc mỗi trang, có danh sách cha/con, bảng trạng thái và cách xem theo hạn xử lý. Danh sách tái sử dụng dòng công việc của nhân viên. Mở công việc sẽ hiện chi tiết chỉ xem; đóng chi tiết quay lại modal trước đó. Không có nút tạo, sửa, xóa, đổi trạng thái, đổi hạn, kéo thả hoặc gửi báo cáo/bình luận.

Có thể bấm vào khoảng trống trên cả dòng tổng hợp hoặc dùng Enter/Space khi dòng được chọn để mở modal; bấm số liệu mở modal theo chỉ số tương ứng. Trong danh sách của modal, **Nhóm theo** cho chọn Không gian, Nhóm công việc, Trạng thái, Người phụ trách, Mức ưu tiên, Hạn xử lý hoặc Không nhóm. Việc nhóm áp dụng cho các công việc trên trang hiện tại, giữ bộ lọc, tổng số và lựa chọn khi chuyển cách xem/phân trang. Cha và con ở hai nhóm khác nhau được hiển thị một lần, kèm tên việc cha nếu có trên trang.

Chế độ quản lý dùng `WorkReports.View` và scope Authorization V2, gồm việc cá nhân/riêng tư trong scope. Modal và chi tiết dùng cùng nguồn được cấp quyền; không suy diễn quyền thao tác công việc từ quyền báo cáo. Xuất vẫn cần `WorkReports.Export` riêng và giao phạm vi xem/xuất. Báo cáo cá nhân và không gian vẫn giữ ACL nguồn, nhưng chi tiết mở từ báo cáo cũng chỉ xem.

Kiểm tra trình duyệt bằng fixture RAM hiện có: chạy `dotnet run --project tests/NhatTanHRM.Tests --no-build -- --suite authorization --serve-feature-ui`, rồi `python tests/NhatTanHRM.Tests/Workspace/browser-report-subjects.py` với Playwright cục bộ. Fixture không kết nối SQL hoặc Production.

## Hướng dẫn hiện hành sau tái cấu trúc

Workspace Phase0–8 giữ nguyên chức năng và giao diện. Sau cập nhật9 EF migrations và cấp quyền phù hợp, mở F5 để dùng Cá nhân/không gian chung/công việc/quy trình/metadata/templates/tài liệu/thùng rác/báo cáo/Excel. Không phải bật SchemaReady/CustomizationReady/TaskEditingReady/WorkflowReady/MetadataReady/RepeatingReady/CollaborationReady/ReportingReady. Development không chạy Worker; lịch định kỳ và nhắc hạn chạy nền chỉ Production opt-in. ApprovalWorkflow.Enabled từng loại giữ vì quyết định nghiệp vụ cũ/mới, không tự đổi theo migration. Hiện database chưa nâng cấp; xem [quy trình Development](DEVELOPMENT_WORKFLOW.md) và [kế hoạch bảo trì](ARCHITECTURE_SIMPLIFICATION.md). Các mô tả Phase bên dưới là lịch sử nguồn; bỏ qua hướng dẫn ký release/kích hoạt theo Phase đã nghỉ dùng.


> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


## Nguồn sau Giai đoạn 8 — chưa kích hoạt

Đã có Tổng quan và báo cáo cho Cá nhân, từng workspace và phạm vi quản lý. Khi được triển khai/cấp quyền, liên kết trên trang Công việc mở tổng quan; quản lý dùng Báo cáo công việc hiện có. Lọc ngày theo ngày tạo/đến hạn/hoàn tất (giờ Việt Nam), assignee, nhóm nguồn, workspace, trạng thái/ưu tiên; tổng hợp theo nhân viên/nhóm/nguồn/trạng thái/ưu tiên. Nhấn số liệu để xem task tương ứng; giữ filter và phân trang25.

Tổng số đếm task một lần dù có nhiều vai trò/nhóm cá nhân. Khối lượng/tiến độ/thời gian dùng việc lá được phép xem, không cộng thêm cha. Đúng hạn dùng hạn lúc hoàn tất; dữ liệu cũ thiếu snapshot hiện thiếu dữ liệu. Mở lại bỏ khỏi hoàn tất đến lần hoàn tất mới. Thời gian xử lý là thời gian lịch, không giờ công/KPI. Nghiệm thu đếm mọi lượt của task trong filter; một task có thể có nhiều lượt nên drilldown ít task hơn số lượt.

Xuất Excel cần quyền riêng và capability nguồn; gồm Tổng quan/Tổng hợp/Công việc. Sheet công việc theo metric đang chọn, tổng hợp theo toàn bộ filter. Vượt10000 dòng yêu cầu thu hẹp filter, không xuất file bị cắt dòng; sửa filter cần áp dụng trước khi xuất. Dropdown200 có cảnh báo, dùng bảng tổng hợp phân trang để lọc mục ngoài cap. Membership/privacy và scope áp cả thống kê/Excel; không có ngoại lệ đọc Private cho owner/manager/SuperAdmin.

Hiện8 readiness flags và hai worker vẫn false; không bật module hoặc tự apply migration. Xem [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md), [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md) và [bàn giao](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Chưa nghiệm thu SQL/HTTP/Razor/live push thật; dừng chờ xác nhận GĐ8. Các phần phía dưới là lịch sử.

## Nguồn sau Giai đoạn 7 — 05/12/2026

Đã có mã nguồn **Thông báo, tài liệu và thùng rác**, chưa kích hoạt/phát hành. Sidebar Công việc có thể hiển thị “Chưa kích hoạt” khi module chưa sẵn sàng; quyền tài khoản vẫn được kiểm sau khi sẵn sàng. Không tự bật cờ hoặc cấp quyền để hiện menu.

Khi được triển khai và cấp quyền: chọn cách nhận6 loại thông báo (Tắt/Hộp thư/Hộp thư và push), lead1–10080 phút. Tài liệu chung tối đa10 MB/tệp, tải qua quyền của workspace; lưu trữ giữ bản gốc. Khôi phục cha/nhóm/không gian trước task con; trạng thái công việc và lịch sử giữ nguyên, quyền/membership không tự khôi phục. Mỗi danh sách hiển thị tối đa100 bản ghi.

Nếu gặp409 hoặc hết phiên, nội dung nhập được giữ trên trang; đối chiếu trước khi tải lại vì bản nháp chưa lưu có thể mất khi đóng trang. Reminder worker vẫn tắt; chưa có cam kết nhắc hạn hoặc push vận hành. Xem [thiết kế và giới hạn GĐ7](WORKSPACE_PHASE7_DESIGN.md). Các phần GĐ6 bên dưới là lịch sử.


## Nguồn sau Giai đoạn 6 — 05/12/2026

GĐ6 đã hiện thực mã nguồn, **chưa áp schema/chạy writer hoặc phát hành**. Chi tiết [thiết kế](WORKSPACE_PHASE6_DESIGN.md) và [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md). Các phần GĐ5 trở xuống là lịch sử.

Trong chi tiết, **Sao chép và lưu mẫu** cho xem cây, giữ checklist/người/nhãn/giá trị trường/rules, chọn đích/nhóm/mốc mới và tạo bản mới. Bản mới có trạng thái/tiến độ/kết quả/nghiệm thu riêng từ đầu; task nguồn giữ nguyên. **Lưu mẫu** tạo snapshot bất biến; **Lưu phiên bản mới từ nguồn** giữ các bản trước. Mẫu vẫn phụ thuộc quyền xem nguồn và từng node, không mở Private cho quản lý không được chỉ định.

**Mẫu và định kỳ** cho chọn phiên bản để tạo việc hoặc **Tạo lịch định kỳ**. Chọn chu kỳ, interval/ngày trong tuần, timezone/start/end, cách xử lý ngày thiếu/mốc bị lỡ; dùng **Xem 10 mốc đầu**, lưu mặc định paused rồi tiếp tục khi phù hợp. All tạo bù dần từng mốc; Latest chỉ tạo gần nhất; Skip bỏ mốc trễ quá grace. Ngày thiếu chọn bỏ hoặc cuối tháng, giữ anchor; DST gap bỏ/overlap lấy lần đầu. Thay phiên bản mẫu không thay lịch đã ghim bản cũ.

Lịch đã có occurrence giữ cố định version/chu kỳ/đích/người/deadline; đổi các phần này bằng lịch mới. Tên/end/catch-up/grace/pause vẫn sửa được. Archive/restore giữ lịch sử, restore về paused. Mất quyền/người không còn hợp lệ làm pause, giữ cursor để xử lý có chủ ý. Màn cấu hình có các lần thực hiện và lịch sử trước/sau, chỉ hiện task link còn được xem.

Nhãn/trường đã nghỉ dùng hoặc thuộc workspace khác không tự bị bỏ khi tạo bản sao; cần khôi phục/cập nhật nguồn hợp lệ. Giới hạn cây100/8 cấp, snapshot1 MB, library100 candidates/20 phiên bản gần nhất,100 lịch mỗi owner. Thời điểm task mới hiển thị theo quy ước giờ Việt Nam của form hiện tại; preview có local/timezone/UTC rõ ràng.

Writer là tiến trình riêng Production opt-in, **Enabled=false**, sáu readiness flags false. Development/F5 không chạy writer. Chưa nghiệm thu SQL/HTTP/Razor/timezone/notification thật; không bật flags để thử khi chưa có schema/approval. GĐ7 chưa bắt đầu.

---

## Nguồn sau Giai đoạn 5 — 05/12/2026

GĐ5 đã có trong mã nguồn, **chưa áp schema hoặc phát hành**. Từ Tùy chỉnh không gian → “Trạng thái, ưu tiên, nhãn và trường tùy chỉnh”, người quản lý có quyền Configure đặt tên/màu/thứ tự, lưu trữ/khôi phục mục và cấu hình 11 kiểu trường. Trạng thái chuẩn và kiểu trường đã tạo không đổi ngầm. Mặc định/bắt buộc chỉ lấy khi tạo công việc mới.

Trong Tổng quan chi tiết, người có quyền Edit sửa nhãn/trường khi việc còn mở và thêm/gỡ tiền nhiệm; lookup dùng tên/mã. Field bắt buộc cần điền trước nghiệm thu/hoàn thành; không đổi metadata khi chờ nghiệm thu/đã kết thúc. Tiền nhiệm chưa Completed chặn bắt đầu/cập nhật tiến độ; quan hệ ngoài phạm vi xem chỉ có thông báo chung. Trạng thái tùy chỉnh vẫn theo tiếp nhận, nghiệm thu và mở lại GĐ4.

“Lọc nhãn, trường và chế độ hiển thị” bổ sung filter metadata, Kanban theo trạng thái/người/nhóm và lịch theo ngày bắt đầu/hạn/khoảng thực hiện. Đổi trường lọc sẽ tải trình chọn giá trị đúng kiểu. Ngày giờ tùy chỉnh nhập theo giờ Việt Nam. Lịch có nhóm chưa có ngày; phân trang giữ ngày/mode/filter. Giá trị custom “hiện trong danh sách” nằm trong ô tên việc dưới dạng badge.

Chưa có templates/recurrence GĐ6. Cả năm readiness flags false; không bật để thử khi thiếu schema. Xem [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md) và [thiết kế GĐ5](WORKSPACE_PHASE5_DESIGN.md) để phân biệt source completion và nghiệm thu thật. Các phần GĐ4 trở xuống là lịch sử.

---

## Trạng thái nguồn sau Giai đoạn 4 — 05/12/2026

GĐ4 đã thêm acceptance, review một người không self-review/rating1–5, extension/transfer/reopen requests, snapshot completion rules, reason/history/notifications và reviewer reassignment có quyền. Không dùng workflow đơn từ; không auto Complete ở100%, không copy WorkTask. Shared không tự duyệt request; personal creator tự quản request nhưng vẫn không tự nghiệm thu. Chi tiết [thiết kế GĐ4](WORKSPACE_PHASE4_DESIGN.md) và [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md).

**Chỉ là mã nguồn đã kiểm unit/offline/mock; chưa áp schema lên HRM_DB hoặc phát hành.** Bốn migrations pending, SchemaReady/CustomizationReady/TaskEditingReady/WorkflowReady=false, 58 migrations thực tế không đổi. Không bật flags/chạy seed/backfill/database update để thử; giữ DefaultConnection/F5/Production/Worker. Source vẫn bị release guard với catalog metadata chặn tới khi cơ chế signed extension được review.

Dừng GĐ4. Nhãn/fields GĐ5, template/copy/recurrence GĐ6, preference/reminder/thùng rác nâng cao GĐ7 và báo cáo nâng cao GĐ8 chưa được coi là đã triển khai.

---

### Hồ sơ trước khi chốt/triển khai Giai đoạn 4 (lịch sử)

## Trạng thái nguồn sau Giai đoạn 3 — 05/12/2026

Các phần phía dưới là lịch sử module. Nguồn hiện tại dùng workspace explicit/membership, Authorization V2, ba privacy, Cá nhân tổng hợp cùng WorkTaskId; không còn tab chi nhánh/phòng ban/dự án/chấm công trong trang công việc. Layout/sidebar/màu/panel hiện có được giữ.

GĐ3 bổ sung Edit theo quyền từng field, modal tạo/chọn nguồn, participants, checklist/comment/file archive, mention không mở quyền, panel sáu mục và giữ draft/conflict, chuyển cả cây source/group, bulk và progress aggregate. Không copy task, không hard delete file/checklist. Permission mới Edit161/MoveSpace162 không auto-grant; metadata MembersCanEditTasks mới được hoạt động, vẫn AND V2/ACL.

**Mã nguồn chưa được áp dụng lên HRM_DB hoặc phát hành.** Ba migrations workspace pending, flags SchemaReady/CustomizationReady/TaskEditingReady đều false; chỉ thử unit/offline SQL/browser mock. Những ghi chép cũ về seed/grant mặc định/sessionStorage/org workspace không phải hướng dẫn áp dụng cho nguồn mới. Không tự chạy database update, seed/backfill hoặc bỏ release guard; không đổi DefaultConnection/F5/Production/Worker.

Đọc trạng thái mới nhất tại [thiết kế](WORKSPACE_DESIGN.md), [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md), [ma trận quyền](WORKSPACE_PERMISSION_MATRIX.md), [migration](WORKSPACE_DATA_MIGRATION_PLAN.md), [kiểm thử](WORKSPACE_TEST_PLAN.md). Dừng GĐ3; chưa mở tiếp nhận/chuyển giao/gia hạn/review nâng cao GĐ4, nhãn/fields GĐ5 hoặc copy/template/recurrence GĐ6.

---

### Hồ sơ trước Giai đoạn 3 (lịch sử, không phải trạng thái mới nhất)

## Phạm vi triển khai hiện tại

Module dùng chung `Employee`, `Branch`, `Department`, `ApplicationUser` và hệ thống `PermissionService`. Lát cắt nền tảng đã triển khai không tạo dữ liệu giả và không gọi seeder khi build/migration.

Các luồng đã có trong phiên bản này:

- Công việc của tôi với các tab được giao, tôi giao, phối hợp và theo dõi.
- Tạo công việc, giao cho nhân viên đang hoạt động, deadline tùy chọn, ưu tiên và yêu cầu nghiệm thu.
- Cây công việc nhiều cấp qua `ParentTaskId`; FK tự tham chiếu dùng `Restrict` để không xóa dây chuyền ngoài ý muốn.
- Nhóm cá nhân tách biệt theo nhân viên.
- Trạng thái, tiến độ 0–100%, lịch sử thay đổi, checklist và bình luận.
- Kiểm tra quyền ở server cho xem bản ghi, tạo, giao, cập nhật tiến độ, bình luận và nhóm.
- Báo cáo cơ bản theo người phụ trách, có lọc thời gian và tôn trọng phạm vi dữ liệu.

## Cấu trúc database

Migration tạo các bảng `WorkProjects`, `WorkProjectMembers`, `WorkGroups`, `WorkTasks`, `WorkTaskParticipants`, `WorkPersonalGroups`, `WorkPersonalGroupTasks`, `WorkTaskChecklists`, `WorkTaskComments`, `WorkTaskHistories`, `WorkTaskProgressLogs` và `WorkUserPreferences`. Các FK nhân viên dùng `Restrict`; quan hệ chi tiết thuộc công việc dùng `Cascade`. `WorkTasks` và `WorkProjects` có `RowVersion` cho optimistic concurrency.

## Quyền

Migration bổ sung `WorkTasks.View`, `Create`, `Progress`, `Comment`, `Checklist`, `Groups`, `Assign`, `Manage` và `WorkReports.View`, `Export`. Nhân viên được cấp các quyền cá nhân ở scope `Self`; Admin được cấp giao/quản lý/báo cáo ở scope `Company`. Việc cấp thêm quyền, đổi scope hoặc phân quyền theo chi nhánh/phòng ban thực hiện tại màn hình phân quyền động.

## Migration và triển khai

Migration: `20261201174435_AddWorkManagement`. Chỉ kiểm tra build và nội dung migration trong phiên triển khai; chưa chạy `dotnet ef database update`. Cần review SQL và backup theo quy trình trước khi áp dụng vào môi trường kiểm thử, sau đó mới áp dụng production.

## Giới hạn còn lại

Giao diện bổ sung: panel chi tiết đã tổ chức thành các mục Tổng quan, Công việc con, Trao đổi, Tài liệu và Lịch sử. Thông tin hiển thị dạng nhãn/giá trị; form tiến độ, kết quả và phân nhóm chỉ mở khi chọn chỉnh sửa. Các nút hành động dùng quyền và trạng thái do server cung cấp; panel mở rộng toàn màn hình, cảnh báo nội dung nhập chưa lưu và thông báo sau POST thành công. Bảng có người giao và người phụ trách, tab có số lượng dữ liệu thực; tab/bộ lọc/chế độ xem được nhớ trong sessionStorage của trình duyệt. Build module vào `build-output/work-management-ui` thành công với 0 lỗi, 3 cảnh báo nullable ở mã cũ. Chưa kiểm thử trực quan ở các độ rộng màn hình nêu trong yêu cầu vì không có database kiểm thử riêng hoặc dữ liệu fixture độc lập. Kanban chưa kéo thả; lịch chưa là lưới ngày/tuần/tháng; tài liệu, @mention, chỉnh sửa checklist/bình luận và các tab quản lý/báo cáo nâng cao thiếu backend nên chưa có thao tác giả trên UI.

Thiết kế giao diện cập nhật: trang Công việc của tôi có tab Tất cả/Được giao/Tôi giao/Phối hợp/Theo dõi, thống kê gọn, tìm kiếm/lọc nhóm/trạng thái/ưu tiên, sắp xếp, danh sách nhóm thu gọn, việc con trực tiếp dưới cha, chế độ Kanban và lịch theo deadline trong trang dữ liệu hiện tại. Chọn công việc mở panel phải bằng cùng endpoint Details; các form POST trong panel tải lại nội dung mà không điều hướng danh sách. Form tạo chỉ hiển thị trường chính trước và đặt trường khác trong mục nâng cao. CSS/JS nằm riêng trong module. Chế độ Kanban hiện là xem theo cột, chưa kéo thả; lịch hiện nhóm theo ngày hạn của trang phân trang, chưa có lưới ngày/tuần/tháng. Công việc con mới hiện một cấp trực tiếp trong trang danh sách. Panel chưa có tài liệu vì backend upload chưa được triển khai. Chưa kiểm thử trực quan trên Desktop/Mobile với dữ liệu SQL riêng. Build `build-output/work-management-ui` thành công (0 lỗi, 3 cảnh báo cũ).

Tiến độ mới: nhóm công việc cá nhân đã có endpoint và giao diện đổi tên, màu, thứ tự, thu gọn, lưu trữ, xóa nhóm trống và chuyển một công việc vào/ra nhóm. Mọi thao tác POST kiểm tra chủ sở hữu nhóm và quyền `WorkTasks.Groups`; chuyển nhóm không sửa công việc gốc hay nhóm của người khác. Build vào `build-output/work-management-check` thành công, 0 lỗi và 3 cảnh báo nullable ở module cũ. Chưa chạy kiểm thử tích hợp SQL hoặc UI vì không có database kiểm thử riêng; chưa áp dụng migration vào database thật. Việc hiển thị trạng thái thu gọn và bộ lọc theo nhóm trong danh sách vẫn cần hoàn thiện.

Tiến độ phiên hiện tại: tìm kiếm người phụ trách/người nghiệm thu từ server theo tên, mã, chi nhánh, phòng ban, chức vụ và phạm vi `WorkTasks.Assign`; tạo việc con giới hạn 8 cấp; nghiệm thu yêu cầu quyền `WorkTasks.Review` (migration `AddWorkTaskReviews` bổ sung quyền cho Admin, các vai trò khác cấp qua phân quyền động). Form có chọn người nghiệm thu. Script `build-output/work-task-reviews.sql` đã sinh lại; chưa áp dụng. Build thành công 0 lỗi, 3 cảnh báo nullable ở module cũ. Chưa có kiểm thử tích hợp SQL hoặc giao diện với tài khoản thật. Giới hạn độ sâu hiện là hằng kỹ thuật, cần đưa vào cấu hình. Các thao tác quản lý nhóm, dự án, định kỳ, tài liệu và báo cáo nâng cao vẫn chưa hoàn thiện.

Tiến độ phiên tiếp theo: thêm `WorkTaskReviews` và migration `20261201180112_AddWorkTaskReviews` để lưu từng lượt gửi, chấp nhận hoặc trả lại nghiệm thu cùng người và thời điểm. `ChangeStatus` chỉ cho người nghiệm thu được chỉ định xử lý yêu cầu đang chờ; kết quả nghiệm thu hiển thị ở trang chi tiết. SQL script đã sinh tại `build-output/work-task-reviews.sql` và chưa áp dụng vào database. Build thành công, 0 lỗi và 3 cảnh báo nullable ở module cũ. Chưa có database kiểm thử độc lập nên luồng này chưa được kiểm thử tích hợp. Các phần còn thiếu gồm chọn người nghiệm thu trên giao diện, quyền nghiệm thu riêng, thông báo đầy đủ, điểm đánh giá, xử lý đồng thời và các giai đoạn quản lý dự án, định kỳ, tài liệu, báo cáo nâng cao.

Tiến độ tiếp theo: đã siết chuyển trạng thái theo luồng Todo/InProgress/Blocked/OnHold/PendingReview/Completed/Cancelled, yêu cầu lý do cho các bước phù hợp, chặn hoàn thành khi còn việc con chưa xong; thêm lưu kết quả thực hiện, thao tác hoàn thành/bỏ hoàn thành checklist và lọc việc con hiển thị theo quan hệ tham gia trực tiếp. Đây vẫn chưa phải luồng nghiệm thu hoàn chỉnh: thiếu bản ghi lần nghiệm thu, điểm đánh giá và thông báo. Chưa có kiểm thử SQL riêng. Build vào `build-output/work-management-check` thành công (0 lỗi, 3 cảnh báo nullable ở module cũ).

Tiến độ 2026-12-02: đã bổ sung kiểm tra quyền chức năng và ModelState cho endpoint checklist, bình luận; kiểm tra bình luận cha thuộc cùng công việc; giới hạn dữ liệu tùy chọn người dùng. Build ra `build-output/work-management-check` thành công. Các endpoint còn lại cần được rà soát quyền, trạng thái và transaction trước khi dùng thật. Đặc biệt luồng nghiệm thu, tính tiến độ cha, nhóm cá nhân đầy đủ, phân quyền tìm kiếm nhân viên, và upload chưa hoàn tất; không xem các model đã có là chức năng hoàn chỉnh.

Các giai đoạn dự án, công việc định kỳ, upload tài liệu riêng tư, push notification chuyên biệt, Kanban kéo-thả, lịch công việc, nghiệm thu nhiều bước, xuất Excel báo cáo và tối ưu PWA chưa được triển khai trong lát cắt này. Chưa có SQL Server kiểm thử riêng nên chưa thực hiện kiểm thử tích hợp database thật.

## Kiểm thử đã thực hiện

`dotnet build src\NhatTanHRM.Web\NhatTanHRM.csproj --no-restore` đã chạy thành công, còn 3 cảnh báo nullable tồn tại ở module cũ. Chưa báo cáo các kịch bản nghiệp vụ là đã thành công vì chưa chạy database kiểm thử và chưa có dữ liệu fixture riêng.

## Cập nhật giao diện 2026-12-02 (phiên tiếp nối)

- Kanban cho phép kéo thả thẻ giữa các cột. JavaScript gửi POST kèm anti-forgery tới `MyWork/ChangeStatus`; server kiểm tra quyền trên bản ghi, chuyển trạng thái, lý do và quy trình nghiệm thu. Trang chỉ tải lại sau phản hồi thành công. Nút trạng thái trong panel vẫn là phương án thao tác bằng bàn phím.
- Lịch công việc có lưới ngày, tuần, tháng và điều hướng kỳ; truy vấn chỉ lấy công việc trong khoảng thời gian hiển thị (giới hạn 500 bản ghi). Nhấn công việc mở panel chi tiết. Công việc không có deadline chưa nằm trên lưới.
- Tài liệu công việc lưu ngoài `wwwroot` tại `PrivateUploads/WorkTasks`. Upload kiểm tra quyền `WorkTasks.Attach`, quyền truy cập bản ghi, phần mở rộng và dung lượng tối đa 10 MB. Download kiểm tra `WorkTasks.Download`, quyền truy cập bản ghi và tên lưu trữ an toàn. Migration `20261201183036_AddWorkTaskAttachments` thêm bảng, index và hai quyền mới. Chưa áp dụng migration vào database.
- Build Release ra `.build/work-ui-release/` thành công: 0 lỗi, 3 cảnh báo nullable có sẵn ở controller nhân sự. Chưa kiểm thử luồng SQL hay kiểm tra trực quan các kích thước màn hình vì chưa có database kiểm thử độc lập. Lệnh `dotnet ef migrations remove` đã thử kết nối SQL Server và thất bại trước khi thay đổi dữ liệu; sau đó migration rỗng phát sinh từ assembly cũ đã được xóa và migration thật được sinh bằng cấu hình Release. Không chạy `database update`.
- Chưa hoàn thiện các tab Dự án/Nhóm/Định kỳ/Nhân viên ở trang quản lý, báo cáo phòng ban/chi nhánh/dự án, xem trước tài liệu, chỉnh sửa checklist nâng cao, tối ưu PWA và kiểm thử Mobile. Các chức năng này cần được tiếp tục, không coi là đã kiểm thử.

## Tiếp tục giao diện quản lý và báo cáo

Trang `WorkManagement/Index` hiện có tab Tất cả công việc, Dự án, Nhóm công việc và Nhân viên. Ba tab sau tổng hợp trực tiếp từ những công việc thuộc phạm vi truy vấn `WorkTasks.Manage`; có tìm kiếm và lọc trạng thái, giới hạn 100 dòng. Tab Định kỳ chưa hiển thị vì chưa có entity/luồng định kỳ trong backend. Các tab Dự án/Nhóm/Nhân viên hiện là bảng tổng hợp chỉ đọc, chưa phải màn hình CRUD.

Trang `WorkReports/Index` có báo cáo theo nhân viên, phòng ban, chi nhánh và dự án; dùng cùng phạm vi `WorkReports.View` và bộ lọc thời gian. Bảng tổng hợp nhóm giới hạn 100 dòng. Chưa có tab Tổng quan riêng, biểu đồ hoặc xuất Excel. Các nhóm đang được gom theo tên hiển thị; nếu hai thực thể trùng tên, số liệu có thể bị gộp và cần đổi sang khóa ID trước khi dùng để đánh giá chính thức.

Build Release sau mỗi nhóm thay đổi thành công: 0 lỗi, 3 cảnh báo nullable ở mã nhân sự cũ. Chưa chạy kiểm thử SQL, kiểm thử quyền với tài khoản thật hoặc kiểm tra trực quan các kích thước màn hình; migration tài liệu vẫn chưa được áp dụng.

## Tạo công việc bằng modal và trong danh sách

Nút `+ Tạo công việc` ở `MyWork/Index` mở biểu mẫu Create hiện có trong Bootstrap Modal (rộng tối đa 750px; toàn màn hình trên điện thoại). Biểu mẫu có nhóm cá nhân, deadline, ưu tiên, mô tả và phần nâng cao; nút `Tạo và tiếp tục` giữ modal mở. `MyWork/Create` trả partial khi có header `X-Work-Modal`; POST Create trả JSON khi có header `X-Work-Ajax`. Kiểm tra quyền tạo, phạm vi giao, nhóm thuộc người dùng, công việc cha và validation vẫn chạy phía server.

Cuối mỗi nhóm, kể cả nhóm rỗng, có dòng thêm nhanh. Mỗi dòng công việc có nút thêm công việc con; nút trong panel chi tiết cũng dùng biểu mẫu nhanh. Biểu mẫu nhanh mặc định chọn người dùng hiện tại, có thể tìm người khác bằng endpoint hiện có; Enter tại ô tiêu đề lưu và tiếp tục, Escape hủy. JavaScript chặn gửi lặp, hiển thị lỗi tại form, làm mới riêng tab/thống kê/danh sách từ cùng URL hiện tại, giữ bộ lọc, vị trí cuộn và trạng thái nhóm đang mở. Không áp dụng migration hay cập nhật database trong phiên này.

Đã build Release ra `.build/work-ui-release/`: 0 lỗi, 3 cảnh báo nullable có sẵn ở module nhân sự. Chưa kiểm thử tương tác bằng trình duyệt hoặc database SQL kiểm thử độc lập, nên chưa xác nhận luồng AJAX end-to-end trong môi trường chạy thật.

## Không gian công việc chung (2026-12-02)

Mỗi `Branch` có `WorkScope`: `Department` hoặc `Branch`. Quản trị viên chọn **Theo phòng ban** cho văn phòng, **Theo chi nhánh** cho khách sạn/nhà hàng/cafe tại màn hình sửa chi nhánh. Không xác định loại cơ sở bằng tên hoặc ID. Migration mặc định các chi nhánh cũ về `Branch` để có giá trị hợp lệ; cần rà và cấu hình văn phòng trước khi sử dụng.

`WorkTasks.Visibility` mặc định `Private`, vì vậy công việc cũ không tự động xuất hiện ở không gian chung. Chỉ công việc được tạo rõ ràng với `Space=shared` mới có `Visibility=Shared`; server gán chi nhánh và phòng ban từ nhân viên đang đăng nhập cùng `Branch.WorkScope`, không tin ID phạm vi từ form. `WorkGroups` có phạm vi chi nhánh/phòng ban để tạo nhóm chung. Tab Cá nhân vẫn hiển thị công việc được giao hoặc tham gia dù khác phòng ban/chi nhánh. Tab chung truy vấn công việc Shared trong đúng phạm vi đã cấu hình và quyền `WorkTasks.SharedView`; công việc con được hiển thị dưới cha, tránh lặp ở danh sách gốc. Có Danh sách/Kanban/Lịch, tìm tên/mã, người phụ trách, trạng thái, deadline và nhóm; lọc phòng ban khi chi nhánh dùng phạm vi Branch.

`WorkTasks.SharedCreate` kiểm soát tạo công việc và nhóm chung. Người chỉ xem công việc chung không được tự động cập nhật checklist, bình luận hoặc upload; server kiểm tra thêm vai trò trực tiếp (người tạo, người phụ trách, người phối hợp). Truy cập chi tiết và tải file kiểm tra bản ghi. Migration `20261202041436_AddSharedWorkspaces` thêm các cột, index, FK và hai quyền trên. Script kiểm tra tại `.build/work-shared-migration.sql`. Chưa áp dụng migration vào database thật, chưa chạy thử SQL tích hợp hoặc giao diện bằng tài khoản kiểm thử. Công việc con riêng tư dưới một việc chung vẫn chỉ hiện cho người có quyền trực tiếp. Thống kê chung hiện tính các công việc cấp cao nhất, không tính trùng công việc con.

## Chấm công trong không gian Cá nhân (2026-12-02)

Tab Chấm công mở lịch tháng tại /PersonalAttendance. Trang chỉ lấy ca Published/Locked, sự kiện Punch đã gắn đúng EmployeeId, đơn nghỉ và tăng ca Approved của nhân viên đăng nhập. Giờ đến/về là lần chấm đầu/cuối theo giờ Việt Nam. Công theo ca đã xếp và số ngày có ít nhất hai lần chấm là thông tin tham khảo, không phải công quyết toán. Không sửa dữ liệu lịch, chấm công, nghỉ phép hoặc tăng ca; không thay đổi Worker ISUP. Build Release thành công, chưa kiểm thử tích hợp SQL vì không dùng database thật.


### Quyền xem chấm công cá nhân

Migration 20261202050000_AddPersonalAttendanceViewPermission thêm PersonalAttendance.View vào danh mục quyền, cấp mặc định cho vai trò Employee và Admin trong phạm vi bản thân. Endpoint PersonalAttendance/Index dùng PermissionModuleFilter với PermissionResource của nhân viên đăng nhập; tab Chấm công chỉ xuất hiện khi có quyền. Không tự áp dụng migration vào database thật. Trước khi sử dụng, rà quyền từ chối và phạm vi của từng tài khoản trong UserPermissions/Edit.


### Công thực tế và ca qua ngày

PersonalAttendanceCalculator ghép lần chấm theo ca gốc (giờ Việt Nam), nên ca 22:00-08:00 hiện giờ về ngày hôm sau trong ô ngày bắt đầu ca. Công thực tế là tỷ lệ phút có chấm đến/về nằm trong các khung giờ của ca, trừ khoảng nghỉ không tính công, nhân với công quy đổi của ca. Giới hạn ghép chấm ngoài biên ca là bốn giờ. Các đơn nghỉ Approved giao với khoảng đi muộn/về sớm được trừ khỏi số phút vi phạm hiển thị, nhưng không cộng vào phút làm thực tế. Đây là số tham khảo, không phải bảng công hoặc lương quyết toán. Hai tình huống ca đêm, đơn đi muộn và về sớm đã chạy trong AttendanceTests; chưa kiểm thử dữ liệu SQL thực tế. Trang PersonalAttendance không còn tab Cá nhân; điều hướng qua sidebar.


### Sự kiện chấm công khi chưa xếp ca

Trong lịch Chấm công cá nhân, ngày không có ca đã công bố nhưng có sự kiện Punch đã ánh xạ sẽ hiển thị toàn bộ thời điểm chấm (giờ Việt Nam) theo thứ tự, không suy diễn giờ đến/về hay công thực tế. Lần chấm ra của ca qua đêm vẫn thuộc sự kiện của ngày kế tiếp, còn kết quả tính ca nằm ở ô ngày bắt đầu ca.

### Xử lý lại sự kiện chưa ánh xạ

Attendance/Reprocess nay chọn tối đa 25 ID trước transaction và kiểm tra lại trong transaction Serializable ngắn hơn; cập nhật sự kiện và ghi AttendanceEventResolution trong cùng transaction. Khi hết thời gian chờ SQL/deadlock, trang báo thử lại. Chưa kiểm thử tích hợp SQL với dữ liệu thật; không dừng Worker và không thay đổi database thật.

