# Giai đoạn 5 — metadata, phụ thuộc và chế độ xem công việc

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Trạng thái hiện hành đã tới GĐ8 ở mức nguồn/offline; tài liệu này giữ thiết kế giai đoạn lịch sử. Xem [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md) và [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Không tự kích hoạt hoặc áp migration.

Ngày 05/12/2026. Người dùng yêu cầu **“phát triển gd5”**. Phạm vi là mã nguồn và kiểm chứng offline; không cấp quyền apply migration, ghi HRM_DB, khởi động host, tạo database test hoặc phát hành.

## Phạm vi đã hiện thực

- Trạng thái tùy chỉnh theo workspace: tên, màu, thứ tự, lưu trữ; ánh xạ bất biến vào `WorkTaskStatus` hiện có. Các cột chuẩn vẫn tồn tại để không làm mất việc cũ/chưa chọn trạng thái tùy chỉnh. Trạng thái đã lưu trữ vẫn hiện ở việc đang dùng, không nhận gán mới.
- Tên/màu ưu tiên riêng từng workspace, giữ nguyên bốn mức và numeric enum. Tên tùy chỉnh hiển thị trong danh sách, Kanban và chi tiết; badge màu giữ thông tin cấu hình.
- Nhãn nhiều lựa chọn thuộc workspace nguồn; liên kết task–label duy nhất, bộ lọc dùng EXISTS nên không nhân bản task/count. Nhãn đã lưu trữ chỉ được giữ ở việc đã dùng, không gán mới.
- Trường tùy chỉnh có tên, kiểu bất biến, phiên bản, mặc định, bắt buộc, thứ tự, hiển thị trong danh sách và cho phép lọc. Hiển thị trong danh sách dưới dạng badge trong ô tên việc để giữ cấu trúc bảng và cấu hình chín cột hiện có. Chuỗi dài được rút gọn, giá trị đầy đủ nằm ở chi tiết/tooltip.
- Phụ thuộc finish-to-start: thêm trước khi successor bắt đầu; xem hai chiều, gỡ có xác nhận/lịch sử, tìm theo tên/mã. Không tự động bắt đầu việc, đổi deadline hoặc mở lại tiền nhiệm.
- Kanban nhóm theo trạng thái tùy chỉnh/chuẩn, người phụ trách hoặc nhóm nguồn/nhóm cá nhân. Chỉ nhóm theo trạng thái cho kéo thả; các cách nhóm còn lại không tự giao người hoặc chuyển nhóm. Một request đang gửi chặn drop trùng; chỉ refresh sau thành công.
- Lịch ngày/tuần/tháng chọn hạn hoàn thành, ngày bắt đầu hoặc khoảng thực hiện; có nhóm chưa có ngày. Phân trang 500 việc/lượt, giữ ngày/mode/bộ lọc. List/Kanban giữ phân trang 25 việc; tên nhóm và số lượng Kanban phản ánh trang hiện tại, tổng toàn tập vẫn ở đầu trang.

## Mười một kiểu trường

Thiết kế trước ghi “11 kiểu” nhưng không liệt kê tên. Lựa chọn triển khai đã được thông báo khi bắt đầu:

| Kiểu | Lưu trữ/kiểm tra |
| --- | --- |
| Văn bản ngắn | TextValue, tối đa 250 ký tự |
| Văn bản dài | TextValue, tối đa 4.000 ký tự |
| Số | decimal(18,4), chuỗi số invariant, không nhận dấu phân nhóm mơ hồ |
| Tiền | decimal(18,4), đầu vào tối đa hai chữ số thập phân |
| Ngày | DateValue, ngày lịch, không tự đổi múi giờ |
| Ngày giờ | DateValue UTC; form ghi rõ giờ Việt Nam, gửi offset +07:00 |
| Có/không | BooleanValue nullable; false là giá trị có thật, khác chưa điền |
| Chọn một | OptionIdsJson chứa đúng một ID hợp lệ |
| Chọn nhiều | OptionIdsJson chứa tối đa 100 ID duy nhất, sắp xếp ổn định |
| Nhân viên | EmployeeId FK, thành viên/tài khoản đang hoạt động; giữ được lựa chọn cũ đã ngừng sử dụng |
| Đường dẫn | Chỉ http/https tuyệt đối; hiển thị dạng văn bản đã encode |

Giao diện lựa chọn dùng tên/mã, không buộc nhập ID. Trường/option đã nghỉ dùng không bị xóa hoặc chuyển kiểu ngầm. Option cũ được giữ khi sửa việc đã chọn, không được gán mới. Đổi loại phải lưu trữ trường và tạo trường khác. Version tăng khi sửa định nghĩa/option; giá trị lưu phiên bản lúc ghi. Rename không tạo bản sao toàn bộ định nghĩa lịch sử; audit workspace lưu trước/sau.

## Quy tắc snapshot và workflow

`RequiredFieldIdsJson` snapshot danh sách field bắt buộc lúc tạo; defaults chỉ lấy lúc tạo. Chỉnh định nghĩa không cập nhật task cũ, không backfill. Cần điền field bắt buộc trước PendingReview/Completed; field đã lưu trữ nhưng thuộc snapshot vẫn có thể được điền để tránh khóa việc cũ.

Mọi chuyển trạng thái chuẩn/tùy chỉnh qua `WorkTaskWorkflowPolicy`. Custom status không đổi acceptance, không bỏ reviewer, không tự hoàn thành từ progress100, không cho assignee tự nghiệm thu và không mở lại trực tiếp. Chuyển giữa hai custom status cùng trạng thái chuẩn chỉ cho assignee, task đang mở/đã tiếp nhận và không có request vận hành chờ. Không tạo/đóng review record trong thao tác cùng trạng thái chuẩn. Khi workflow/tiến độ tự đổi trạng thái chuẩn, bỏ CustomStatusId cũ để không hiển thị ánh xạ sai.

Trường/nhãn/dependency không sửa ở PendingReview/Completed/Cancelled; cần trả lại/mở lại theo GĐ4. Thao tác metadata chặn khi có request vận hành chờ. Transfer giữ metadata, cùng WorkTaskId.

## Phụ thuộc và quyền riêng tư

- Cả hai đầu phải được actor xem hiện tại, cùng nguồn WorkspaceId; successor cần Edit và quan hệ sửa hợp lệ. Không gian lưu trữ chỉ đọc. Với nguồn Cá nhân, vẫn phải thỏa quan hệ cá nhân ở cả hai đầu.
- Unique predecessor/successor; chặn tự tham chiếu và cycle nhiều bước. Graph bao gồm cả cạnh hoàn thành ngầm con→cha, chặn vòng phụ thuộc xuyên cây. Không thêm dependency thứ 10.001 trong một nguồn.
- Begin/Progress>0/submit-review/complete đều kiểm tiền nhiệm còn hoạt động và Completed. Không coi Cancelled là Completed. Mở lại tiền nhiệm Completed bị chặn nếu successor đang xử lý/nghiệm thu/hoàn tất; cần xử lý phụ thuộc trước. Reopen có acceptance có thể về Todo nhưng vẫn phải thỏa quy tắc kế nhiệm hiện hành.
- Archive tiền nhiệm bị chặn khi còn successor chưa kết thúc; áp ở xóa cá nhân, bulk và trang quản lý. Chuyển nguồn bị chặn khi có custom status/nhãn/giá trị/snapshot field bắt buộc/dependency; không tự xóa hoặc ánh xạ metadata sang nguồn khác.
- Tên/ID/liên kết task trong panel và lookup chỉ lấy từ Readable + quyền SharedView trước projection. Quan hệ không còn được xem chỉ báo thông báo chung. Lịch sử successor không ghi ID/tên private predecessor. Graph nội bộ không được trả cho client.
- Module transaction Serializable + application lock hiện có phối hợp config/member/task/dependency writes; task RowVersion kiểm trước ghi, UpdatedAt bump cả khi chỉ sửa metadata. Các race thật cần SQL rehearsal, chưa được chứng minh bởi fixture.

## Schema, quyền và triển khai

Migration `20261205044945_AddWorkspaceTaskMetadata` tạo tám bảng: WorkWorkspaceStatuses, WorkWorkspacePriorities, WorkWorkspaceLabels, WorkTaskLabels, WorkCustomFieldDefinitions, WorkCustomFieldOptions, WorkTaskFieldValues, WorkTaskDependencies. WorkTasks thêm CustomStatusId nullable và RequiredFieldIdsJson nullable. FK Restrict/NoAction; checks enum, version, một cột typed value tối đa và không self-dependency. Quy tắc cùng nguồn và graph là service guards trong transaction, không tuyên bố FK tự bảo đảm các quy tắc đó.

Không thêm mã quyền: dùng Configure159 cho cấu hình và Edit161 cho metadata/phụ thuộc, Progress/Review hiện có cho trạng thái. Source ACL/capability/relationship vẫn bắt buộc. Registry `endpoint-workspace-5.0`, 245 declarations khớp MVC discovery. Năm declaration mới: Workspaces.Metadata GET, SaveMetadata POST; MyWork.SaveTaskMetadata POST, DependencyTasks GET, SaveDependency POST. Ba POST có anti-forgery.

`MetadataReady=false` được thêm vào readiness gate cùng bốn cờ cũ false; không query schema mới khi chưa sẵn sàng. Migration/SQL chỉ sinh offline, không business DML/grant/backfill. Release guard đối với các migration catalog GĐ1–GĐ4 vẫn giữ nguyên; không bypass ký/phát hành.

## Kiểm chứng và giới hạn

Kết quả cuối và đường dẫn bằng chứng ở đầu WORKSPACE_IMPLEMENTATION_PROGRESS.md. Unit/model/SQL generation không mở SQL connection; browser fixture dùng HTML tổng hợp, JS thật, fetch mock và chặn network. Không gọi đó là nghiệm thu website hoặc SQL.

Chưa chạy apply/rollback migration, query thực thi/hiệu năng, transaction/FK/rowversion races, HTTP auth/CSRF/IDOR thật, Razor runtime/visual/mobile/a11y và timezone tích hợp thật. Không tạo fixture HRM_DB, database test, seed, grant, startup host hoặc restart Production/Worker. Không triển khai mẫu/định kỳ GĐ6, thùng rác GĐ7 hoặc KPI/báo cáo nâng cao GĐ8.
