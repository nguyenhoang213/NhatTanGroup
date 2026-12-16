# Giai đoạn 8 — tổng quan và báo cáo công việc

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


Ngày 05/12/2026. Người dùng xác nhận hoàn tất nguồn GĐ7, yêu cầu GĐ8 theo lộ trình và đã đồng ý công thức D06 trong phiên này. Phạm vi chỉ mã nguồn, migration nguồn và kiểm chứng offline; dừng sau GĐ8, không kích hoạt hoặc phát hành.

## Cơ sở và phạm vi

Đã đọc lại WORKSPACE_DESIGN, WORKSPACE_IMPLEMENTATION_PROGRESS, ma trận quyền, kế hoạch migration/test, thiết kế GĐ4–7, bàn giao GĐ4/GĐ7 và hướng dẫn module. Tài liệu GĐ0–3 nằm trong các phần lịch sử của bộ tài liệu chung, không có các file thiết kế phase riêng. Các câu “chưa giai đoạn sau” trong lịch sử không thay thế đầu báo cáo hiện hành.

Tận dụng WorkReportsController/Index, MyWork, WorkWorkspaceAccess, WorkTask/Review, CompletedDueAt, Authorization V2, ClosedXML và CSS wm-* hiện có. Không dựng lại module/UI/sidebar/phân quyền, không tác động nhân sự, đơn từ hoặc ISUP. Không có KPI, tiền thưởng, giờ công hoặc tính lương.

## Chế độ xem và quyền

Một trang Tổng quan và báo cáo có ba chế độ:

| Chế độ | Quyền và tập dữ liệu |
| --- | --- |
| personal | PersonalWorkTasks.Report172 + View; chỉ công việc liên quan trực tiếp, cùng nguồn/WorkTaskId; shared cần SharedView/membership/privacy và capability Report |
| workspace | Report172 + View/SharedView; membership hiện hành, capability Report của workspace, ACL từng task; không có ngoại lệ Private cho owner/manager/SuperAdmin |
| management | WorkReports.View hiện có + View; giao scope V2 với source ACL/capability; task chung vẫn cần SharedView và membership |
| Excel personal/workspace | Export173, dependency Report172 và View; thêm capability Export của từng nguồn |
| Excel management | WorkReports.Export174, dependency WorkReports.View; giao cả scope View và Export, source ACL/capability giữ nguyên |

Ba quyền mới explicit-only, DefaultEligible=false, không auto-grant. Catalog workspace-8, registry endpoint-workspace-8.0 có263 declarations; thêm WorkReports.Export GET. GET xuất chỉ đọc, không thay đổi nghiệp vụ. Resolver kiểm readiness/employee và đúng đường quyền; action lặp kiểm View/Report/Export và dùng tập authorized trước mọi projection/count/group/export.

WorkReports dùng scoped suspension của query filter nhân sự để personal self-path không bị scope tổ chức cắt sai. Management áp lại ScopeSnapshotV2.Predicate chính thức trên assignee/BranchId/DepartmentId của task; OwnDepartment bắt buộc cả cặp branch+department. Không IgnoreQueryFilters tùy ý hoặc thay engine. Scope suspension kết thúc cùng action.

MembersCanExport hiện được bật/tắt trong cấu hình workspace nhưng không cấp quyền V2. Owner/manager vẫn qua Reportable/Private; member cần MembersCanViewReports AND MembersCanExport. Export nguồn archived bị từ chối (báo cáo vẫn chỉ đọc được theo policy cũ). Tập lọc chứa dù một task không đủ export capability/scope thì từ chối toàn bộ, không xuất thiếu dữ liệu mà báo đủ.

## Công thức D06 đã chốt

| Chỉ số | Công thức |
| --- | --- |
| Tổng bản ghi | Một dòng WorkTasks/Id, không UNION Cá nhân+chung hoặc JOIN participant/nhãn/overlay gây trùng |
| Việc lá | Không có con nằm trong tập authorized của chế độ báo cáo, trước các bộ lọc ngày/người/nhóm/trạng thái; child private không làm lộ cấu trúc |
| Khối lượng | Số việc lá chưa Completed/Cancelled; không suy tải theo giờ hoặc trọng số KPI |
| Tiến độ | Trung bình Progress của việc lá; cha có tiến độ derived không được cộng lần nữa. Thiếu mẫu hiển thị — |
| Hoàn thành | Status hiện hành Completed; mở lại bỏ khỏi số hoàn tất tới lần hoàn tất mới |
| Sắp hạn | Chưa Completed/Cancelled, DueAt từ mốc hiện tại đến7 ngày sau, hai biên bao gồm |
| Quá hạn | Chưa Completed/Cancelled, DueAt nhỏ hơn mốc hiện tại; NULL không thuộc hai tập hạn |
| Đúng hạn/trễ | CompletedAt UTC chuyển +7 so với CompletedDueAt giờ Việt Nam đã chụp lúc hoàn tất; bằng hạn là đúng hạn. Không dùng DueAt sửa sau đó |
| Thiếu dữ liệu hạn | Completed thiếu CompletedAt hoặc CompletedDueAt; không backfill/suy đoán deadline cũ, gồm cả việc hoàn tất không có hạn |
| Thời gian xử lý | Thời gian lịch từ CreatedAtUtc tới CompletedAt hiện hành, SQL DATEDIFF(minute), trung bình trên việc lá có completion hợp lệ không âm; hiển thị giờ và số mẫu. Độ phân giải theo ranh giới phút SQL, không trừ thời gian chờ/nghỉ |
| Kết quả | Số việc Completed có Result khác NULL/rỗng; chỉ là sự hiện diện kết quả, không chấm chất lượng tự động |
| Nghiệm thu | Đếm mọi lượt gửi/chấp nhận/trả lại/chờ của task trong tập lọc; không riêng kỳ ngày quyết định. Điểm TB chỉ lượt accepted có ReviewedAtUtc và rating1–5, hiển thị số lượt có điểm |

Nhấn số lượt nghiệm thu trả danh sách task duy nhất có lượt tương ứng, vì vậy số task có thể nhỏ hơn số lượt; UI/Excel ghi rõ. Không tái diễn giải các chu kỳ completion cũ trong JSON history để suy báo cáo lịch sử hoặc KPI.

## Bộ lọc, truy vấn và drilldown

Bộ lọc gồm khoảng ngày Việt Nam theo ngày tạo/đến hạn/hoàn tất, assignee, nhóm nguồn WorkGroup, workspace (0=nguồn Cá nhân), trạng thái chuẩn, ưu tiên, chỉ lá. Từ/đến bao gồm cả ngày; trường UTC đổi biên -7 giờ, khoảng SQL nửa mở [từ, ngày sau đến). Nhóm cá nhân overlay không làm đổi nhóm nguồn và không tham gia GROUP BY để tránh đếm trùng.

Tổng hợp theo employee/group/workspace/status/priority bằng khóa ID, không gom tên trùng. Null group/space là mục riêng. Group metadata chỉ được lấy khi group cùng workspace nguồn; không lộ tên nhóm khác nguồn khi dữ liệu legacy bất nhất.

Counts/AVG/EXISTS/filters/grouping/paging thực hiện ở SQL Server; không tải tất cả task để lọc trong bộ nhớ. Projection chọn trường cần thiết, không Include collections/lazy loading hoặc SQL theo từng dòng. Query options DISTINCT từ tập authorized; tối đa200 lựa chọn đầu, có thông báo cap và giữ lựa chọn ngoài cap qua drilldown. Tổng hợp và task list phân trang25, không cắt số liệu theo trang. Tổng số tính từ tập query đầy đủ.

Drilldown dùng cùng tập filtered và metric predicate; giữ toàn bộ bộ lọc, reset page khi chọn metric/đối tượng. Tổng quan và bảng tổng hợp luôn phản ánh base filter; danh sách phản ánh metric đang chọn. Mốc AsOf UTC được giữ qua liên kết cho cửa sổ hạn ổn định, hiệu lực24 giờ; bộ lọc mới chụp mốc mới. Dữ liệu/quyền vẫn được đọc lại mỗi request, không cache nội dung hoặc ACL. Response no-store. Nhiều SELECT không phải snapshot nhất quán khi có thao tác đồng thời; cần nghiệm thu SQL thực tế và profiling trước vận hành.

SQL sinh có EXISTS/correlated source/leaf checks và OUTER APPLY cho aggregate; đã kiểm dịch SQL, chưa thực thi hoặc đo plan/throughput. Không tạo index suy đoán hoặc kho báo cáo mới khi chưa có đo đạc. Số query không tăng theo số dòng; không tuyên bố đã tối ưu execution plan trên dữ liệu thật.

## Excel và giao diện

Giữ trang/CSS/table/card hiện tại; MyWork chỉ hiện liên kết Tổng quan và báo cáo khi readiness/quyền/capability hợp lệ. Trạng thái/ưu tiên dùng enum chuẩn; không thay workflow hay dữ kiện task. JS kiểm ngày, thông báo tiếng Việt, vô hiệu link Excel cũ sau khi sửa filter để người dùng áp dụng trước.

Excel có3 sheet Tổng quan/Tổng hợp/Công việc. Summary và groups theo toàn base filter; sheet task theo metric đang drilldown. Ghi filter, mốc UTC, công thức, đơn vị thời gian và mẫu số. Tối đa10.000 dòng task hoặc groups; truy vấn cap+1 để từ chối vượt giới hạn, không tạo file bị cắt âm thầm. Dữ liệu text gán qua cell.Value chuỗi, không FormulaA1/hyperlink; chuỗi bắt đầu =,+,-,@ được kiểm bằng cách mở lại workbook. Không có workbook reference ngoài. Giới hạn text cell32767 ký tự theo Excel; trường dài hơn bị rút ngắn ở cell, không sửa dữ liệu gốc.

## Migration và cờ

20261205072202_AddWorkspaceReports chỉ INSERT3 hàng AuthV2Permissions172–174 và4 dependency rows, kèm Designer/snapshot. Không bảng/cột nghiệp vụ mới, grants/defaults, backfill hoặc index mới. SQL sinh offline artifacts/workspace-phase8/migration.sql. Tổng9 workspace migrations nguồn pending theo lịch sử bàn giao; chưa tái kiểm DB. Signed release guard vẫn chặn catalog migration, không bypass.

Thêm ReportingReady=false chỉ cho báo cáo/link báo cáo; không thay gate7 cờ của các chức năng trước hoặc đăng ký writer. Tổng8 cờ false, WorkRecurring/WorkReminders.Enabled=false. Không kết nối/ghi HRM_DB, tạo database, apply, host/seeder, bật cờ/worker, deploy/restart, commit/push/merge.

## Kiểm chứng

Kết quả cuối được ghi ở đầu [tiến độ](WORKSPACE_IMPLEMENTATION_PROGRESS.md), [kế hoạch test](WORKSPACE_TEST_PLAN.md) và [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Logs/SQL/workbook fixture/inventory ở artifacts/workspace-phase8, scripts ở tools/workspace-phase8. SQL translation/model/pure tests và HTML/fetch mocks không thay thế SQL/HTTP/Razor/runtime quyền thật, concurrency, responsive/a11y tích hợp, file+SQL rollback hoặc live push.
