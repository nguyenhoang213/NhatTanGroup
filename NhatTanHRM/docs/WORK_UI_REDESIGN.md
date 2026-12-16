# Giao diện công việc và Hạng mục thực hiện — 05/12/2026

## Trạng thái

Đã triển khai trên mã nguồn và kiểm tra bằng Microsoft Edge/Playwright với Razor được biên dịch từ các view thật của kho mã. **Chưa nghiệm thu E2E ghi SQL bằng tài khoản thật trên ứng dụng đang chạy.** Không dùng các phép kiểm tra giao diện với dữ liệu trong bộ nhớ để khẳng định transaction SQL đã được thử trên HRM_DB.

Không commit, push, publish, tạo database, sao lưu, áp dụng migration hoặc ghi fixture vào HRM_DB. Không sửa ISUP Worker, startup, cache phân quyền, giới hạn phân trang hoặc polling.

## 1. Nguyên nhân lỗi cũ

- `work-management.css` có nhiều định nghĩa grid, breakpoint và vị trí cột dựa vào `nth-child`; có cả tiêu đề giả bằng `::before`. Các quy tắc này không còn phù hợp khi cột được sắp xếp hoặc ẩn theo tùy chọn.
- `workspace-customization.css` tiếp tục ghi đè kích thước chữ, chiều cao hàng, flex/block của ô tên, kích thước nút mở rộng và padding bằng nhiều khối CSS liên tiếp, gồm `!important`.
- Container cây con có margin/padding và border riêng, khiến cả hàng bị thụt và các cột mất thẳng hàng. Cây trong chi tiết chưa truyền độ sâu rõ ràng; việc lá không dành chỗ bằng nút mở rộng.
- Tạo việc có đường refresh riêng giữ URL ban đầu; observer tùy chỉnh cột gắn với vùng DOM có thể đã bị thay thế. Sau lọc/phân trang, cách này dễ dùng trạng thái cũ.
- Biểu tượng Bootstrap chưa có `aria-hidden`, khiến tên truy cập của tab chứa ký tự phông biểu tượng thay vì chỉ nhãn tiếng Việt.

## 2. Thay đổi giao diện

- Bốn hàng điều khiển: không gian; thông tin/thành viên/báo cáo/cài đặt; tab vai trò và tạo việc; bộ lọc và chế độ xem. Bổ sung lọc người giao bằng predicate SQL trong tập đã có ACL.
- Một grid cho tiêu đề và mọi hàng, cột tên tối thiểu 320px; người phụ trách/người giao 170px; hạn 110px; ưu tiên 100px; tiến độ 120px; trạng thái 130px; thao tác 40px. Tùy chọn cột cũ tiếp tục được đọc; cột nguồn được ẩn trong không gian chung.
- Chỉ ô tên dùng `depth × 20px`. Độ sâu được truyền khi render đệ quy trên quan hệ cha–con hiện có. Việc lá và nhánh dùng chung khoảng trống 24px. Không đổi container rộng/hẹp theo độ sâu. Cột tên và tiêu đề bảng cố định khi cuộn desktop.
- Tên công việc ở mọi cấp là 13px/500; hai cột nhân viên cùng 13px/400, avatar 24px. Hàng tối thiểu 40px, tên dài xuống dòng. Nút thêm việc con nằm cùng hàng và hiện khi hover/focus; mobile vẫn có điểm bấm.
- Mobile giữ thụt lề 20px, thông tin phụ trách/hạn/tiến độ/trạng thái và không làm tràn ngang toàn trang. Bảng con trong modal được cuộn ngang độc lập.
- Modal chi tiết có 5 tab: Tổng quan, Hạng mục thực hiện, Trao đổi, Tài liệu, Lịch sử. Chỉ nội dung tab hiện hành hiển thị. Có đường quay lại các công việc cha đã mở và đã được phép xem; không tra thêm cha ngoài ACL.
- Hạng mục thực hiện chứa hai phần có thể thu gọn độc lập: cây việc con và checklist. Tổng quan chỉ giữ tóm tắt số lượng và phương thức tính tiến độ.
- Checklist có số hoàn thành/tổng, thanh tiến độ, thêm tại chỗ, tích hoàn thành, gạch ngang, sửa nội dung/thứ tự, lưu trữ và chuyển thành việc con. Các cập nhật thay vùng hạng mục, giữ dialog và tab hiện hành.
- Modal tạo có mô tả ngay sau tên, hiển thị cha, nội dung cuộn độc lập, header/footer giữ trên màn hình; giữ draft và RequestId khi lỗi, cảnh báo đóng draft. Chỉnh sửa tiếp tục mở trong modal, có phần nội dung cuộn riêng.
- Không gian chung bỏ chọn biểu tượng ở tạo và chỉnh sửa; giữ giá trị biểu tượng lịch sử trong hidden field. Chống chọn trùng quản lý/thành viên/chủ sở hữu. Kiểm tra cuộn với 45 kết quả tìm và danh sách đã chọn dài.
- Kanban giữ luồng kéo thả, lý do, xác nhận và POST trạng thái hiện có. Lịch hiển thị tên và giờ. Các màn hình báo cáo, mẫu, định kỳ, tài liệu và quản lý dùng cùng kiểu chữ trong phạm vi module.

## 3. CSS đã hợp nhất / loại bỏ

- Loại các grid 7/8/9 cột và các breakpoint ẩn/đổi vị trí bằng `nth-child` chồng nhau; bỏ tiêu đề `::before`.
- Bỏ margin/padding/border thụt toàn bộ `.wm-children` và `.wm-subtree-children`.
- Bỏ các khối đổi font con/cha, nhiều kích thước nút mở rộng, tên dạng block rồi vá inline, padding tên có `!important`, nút thêm con chiếm dòng riêng.
- Bỏ nhiều phiên bản tab dạng thư mục, toolbar và modal phải/trung tâm ghi đè nhau. Mỗi thành phần có một nhóm quy tắc chính và responsive tương ứng.
- `work-management.css` giữ layout, cây, modal, Kanban và lịch. `workspace-customization.css` chỉ giữ tùy chọn cột, menu trạng thái và modal không gian.
- Giữ giá trị khung dùng chung của trang chấm công. Playwright đối chiếu computed styles với CSS tại HEAD ở cả 1920/1366/390px, kết quả bằng nhau.

## 4. Tiến độ và chuyển checklist

- Enum giữ nguyên `Manual=0`, `ChildrenAverage=1`, `WeightedChildren=2`, thêm `Checklist=3`. Cột đang lưu enum dạng số nguyên; model vẫn khớp snapshot, không cần migration.
- Mỗi task dùng đúng một phương thức. Checklist chỉ tính các mục không lưu trữ, chia số hoàn thành cho tổng; rỗng bằng 0, làm tròn hai chữ số. Không cộng cùng tiến độ con. Phương thức thủ công giữ giá trị hiện có.
- `WorkTaskRollup` lấy số checklist theo tập ID bằng một grouped query khi có task dùng Checklist, sau đó tính từ dưới lên. Không query từng task. Giữ kiểm tra phạm vi riêng tư cho hai phương thức tổng hợp việc con.
- Bỏ thuật toán cập nhật tổ tiên lặp trong controller; mọi mutation tiếp tục qua `WorkWorkspaceMutationFilter` và rollup sẵn có, trong cùng transaction. Không tự đổi status, bỏ nghiệm thu hoặc mở quyền.
- Chuyển đổi dùng lại GET/POST `MyWork.Create`, không thêm endpoint hay quyền mới. Biểu mẫu nhận `SourceChecklistId`, phiên bản cha và RequestId. Nội dung quá 250 ký tự được giữ đầy đủ trong mô tả điền sẵn.
- Máy chủ kiểm quyền Checklist trên cha, quyền tạo/giao việc, quan hệ nguồn, trạng thái và RowVersion. Chỉ đánh dấu checklist lưu trữ sau khi việc con có ID đã lưu. Lỗi bất kỳ bước nào nằm trong transaction hiện có nên không commit. RequestId dùng mã công việc duy nhất và khóa mutation hiện có để xử lý gửi lại.
- Ghi lịch sử ở checklist/cha và việc mới; lịch sử cha không đưa ID việc con riêng tư vào dữ liệu được hiển thị chung. Nội dung checklist gốc không bị xóa.

## 5. File sửa trong lần này

Đường dẫn sau tương đối với `src/NhatTanHRM.Web/`:

- Controller: `Controllers/MyWorkController.cs`, `Controllers/MyWorkController.Workflow.cs`, `Controllers/WorkspacesController.cs`.
- Model: `Models/WorkManagement.cs`, `Models/WorkTaskStatusText.cs`, `Models/ViewModels/WorkManagementViewModels.cs`.
- Service: `Services/WorkTablePreferences.cs`, `Services/WorkTaskEditingPolicy.cs`, `Services/WorkTaskEditor.cs`, `Services/WorkTaskRollup.cs`, `Services/WorkTaskBlueprintService.cs`, `Services/WorkTaskHistoryText.cs`; mới `Services/WorkChecklistConversion.cs`.
- MyWork: `Views/MyWork/Index.cshtml`, `Details.cshtml`, `Create.cshtml`, `Edit.cshtml`, `_TaskRow.cshtml`, `_DetailChildTree.cshtml`, `_SharedTasks.cshtml`, `_Calendar.cshtml`, `_MetadataFilters.cshtml`, `_TablePreferences.cshtml`, `_TaskManagement.cshtml`, `Collaboration.cshtml`, `CopyTask.cshtml`, `Repeating.cshtml`, `Schedule.cshtml`.
- Các view khác: `Views/Workspaces/Create.cshtml`, `Settings.cshtml`, `Metadata.cshtml`; `Views/WorkManagement/Index.cshtml`, `_TaskTreeRow.cshtml`; `Views/WorkReports/Index.cshtml`. Một số thay đổi chỉ đánh dấu biểu tượng trang trí để hỗ trợ trình đọc màn hình.
- CSS: `wwwroot/css/work-management.css`, `wwwroot/css/workspace-customization.css`.
- JavaScript: `wwwroot/js/work-management.js`, `wwwroot/js/workspace-customization.js`, `wwwroot/js/work-create.js`.

Ngoài thư mục ứng dụng:

- `tests/NhatTanHRM.Tests/Workspace/WorkTaskEditingChecks.cs`: kiểm tra giá trị enum cũ, bốn phương thức, không cộng lẫn nguồn tiến độ, rỗng, 100% chưa hoàn thành, năm cấp tổ tiên, bảo toàn checklist khi lưu thất bại và chống chuyển lặp.
- `browser-task-create.py`, `browser-customization.py`: fixture theo đường refresh chung và đo chiều rộng cột thực thay vì chuỗi inline style.
- `browser-performance.py`: chờ history/URL cập nhật xong trước khi khẳng định phân trang thành công, tránh đua với fetch.
- Mới `tools/work-ui/preview/`: host xem trước Razor localhost dùng dữ liệu trong bộ nhớ, không đăng ký DbContext hoặc route/controller nghiệp vụ. `tools/work-ui/browser_redesign.py`: kiểm tra browser và chụp ảnh.

Các thay đổi kiểm thử/tài liệu hiệu năng đã có từ bàn giao trước được giữ nguyên; không xem toàn bộ working tree là thay đổi của lần thiết kế này.

## 6. Build và kiểm thử

| Kiểm tra | Kết quả / bằng chứng |
| --- | --- |
| Build Release | Đạt, 0 warning/error; `artifacts/performance/work-ui-build.txt` |
| WorkspaceTests | 1.803 checks; `artifacts/performance/work-ui-WorkspaceTests.txt` |
| AuthorizationV2Tests | 134 checks; `artifacts/performance/work-ui-AuthorizationV2Tests.txt` |
| AttendanceTests, SchedulingTests, WorkRequestNotificationTests, F5StartupTests, IsupHistoryTests | Đạt; `artifacts/performance/work-ui-<Suite>.txt` |
| 8 browser suite có sẵn | Đạt, gồm performance 22 checks; `artifacts/performance/work-ui-existing-browser-final.txt`, `work-ui-performance-recheck.txt` |
| SQL chỉ đọc | 139 kiểm tra dịch SQL/parity, không ghi dữ liệu; `artifacts/performance/work-ui-query-checks.txt` |
| Controller trên dữ liệu thật, chỉ đọc | 29 kiểm tra sau cấu hình V2 scope tường minh; `artifacts/performance/work-ui-controller-checks.txt`; không phải kiểm tra HTTP/Razor |
| Edge/Playwright trên Razor thật | 137 checks, viewport 1920×1080, 1366×768, 390×844; `artifacts/performance/work-ui-browser.txt`, `artifacts/work-ui/browser-results.json` |

Kiểm tra Razor/browser đo font-size, font-weight, bounding box tên việc và vị trí các cột. Desktop xác nhận mỗi cấp thụt đúng 20px; nhánh/lá cùng cấp cùng vị trí; header và cột tên cố định khi cuộn. Kiểm tra lọc/paging AJAX, thu gọn cây, điều hướng cha/con, thêm/tích checklist mà không thay toàn dialog, tạo/chuyển đổi lỗi và thành công, giữ draft, thanh trượt, status, edit, bốn phương thức ở bốn tình huống hạng mục, cuộn modal, ghim tab, Kanban và lịch. Không có exception JavaScript trong các luồng được bắt lỗi.

Host xem trước biên dịch trực tiếp các view nguồn với Tag Helpers của MVC. Tag Helper phân quyền của ứng dụng cần dữ liệu SQL nên không được chạy trong host này; fixture hạn chế quyền dùng cờ view và phản hồi POST 403. Kiểm tra đó xác minh cách UI phản ứng, không thay thế kiểm tra đăng nhập/phân quyền trên hệ thống thật. Các bộ .NET kiểm tra policy/ACL hiện hữu vẫn đạt.

## 7. Ảnh và việc chưa nghiệm thu

- [Danh sách desktop 1920](../artifacts/work-ui/list-1920.png), [desktop 1366](../artifacts/work-ui/list-1366.png), [mobile 390](../artifacts/work-ui/list-390.png).
- [Hạng mục desktop](../artifacts/work-ui/items-1920.png), [hạng mục mobile](../artifacts/work-ui/items-390.png).
- [Tạo việc desktop](../artifacts/work-ui/create-1920.png), [tạo việc mobile](../artifacts/work-ui/create-390.png).
- [Không gian nhiều nhân sự desktop](../artifacts/work-ui/workspace-1920.png), [mobile](../artifacts/work-ui/workspace-390.png), [lịch](../artifacts/work-ui/calendar-1366.png), [fixture hạn chế quyền](../artifacts/work-ui/limited-1366.png).
- Số đo thô: `artifacts/work-ui/geometry-1920.json`, `geometry-1366.json`, `geometry-390.json`.

Ảnh chụp module Razor thật trên layout xem trước có khung/sidebar tối giản và CSS của ứng dụng; không phải ảnh phiên tài khoản thật ở localhost:7190.

Còn cần kiểm tra được phép trên hệ thống thật: đăng nhập với tài khoản hạn chế, transaction/rollback SQL khi chuyển đổi, hai request chuyển đồng thời, RowVersion đổi bởi phiên khác, và tiến độ tổ tiên được lưu sau commit. Theo AGENTS.md không chạy fixture ghi lên HRM_DB hoặc tạo database thử nên chưa thực hiện các tình huống này. ApprovalWorkflowTests cần database isolated có ghi fixture cũng không được chạy.

Mô hình bình luận hiện chưa có quan hệ tệp đính kèm riêng cho từng bình luận. Tệp tiếp tục nằm ở tab Tài liệu với các quyền hiện có; lần này không thêm schema/nghiệp vụ đính kèm theo bình luận.

TTFB 3,2 giây trong phiên F5 đã được báo trước đó chưa được đo lại bằng phiên đăng nhập thật. Các số đo UI/fixture không chứng minh latency HTTP nghiệp vụ đã được giải quyết.

## 8. Bổ sung nghiệm thu SQL Server cuối ngày 05/12/2026

Theo yêu cầu mới cho phép database test độc lập, đã hoàn tất 125 kiểm tra SQL/HTTP/Identity: bốn phương thức tiến độ, cây 5 cấp lưu qua transaction, quyền hạn chế, riêng tư/số lượng/tiến độ nhóm, nghiệm thu ở 100%, chuyển checklist đồng thời, rollback SQL và retry. Các hạn chế kiểm chứng SQL nêu ở mục 7 đã được giải quyết trong phạm vi test này. Chi tiết, các chỉnh sửa giao diện bổ sung và lệnh đưa vào sử dụng tại [WORK_ACCEPTANCE.md](WORK_ACCEPTANCE.md); dữ liệu là tổng hợp trên database test, không ghi HRM_DB.
