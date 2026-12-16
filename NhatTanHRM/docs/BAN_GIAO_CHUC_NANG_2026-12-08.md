# Bàn giao toàn bộ đợt sửa chức năng — 08/12/2026

Đây là điểm tiếp tục mới nhất. Người dùng yêu cầu lưu toàn bộ bàn giao sau khi nhận báo cáo tiến độ khoảng **95%**. Tỷ lệ này là ước lượng công việc, không phải tỷ lệ nghiệm thu trên hệ thống thật.

## 1. Trạng thái cần biết ngay

- Đã viết các chức năng bên dưới, build Release thành công **0 lỗi / 0 cảnh báo**.
- Migration `20261208125058_AddScheduleReviewNewsAndAttendanceEditLock` **đã áp lên HRM_DB**; lần đối chiếu sau nâng cấp có **0 pending migration**.
- Đã qua **484** kiểm tra Authorization V2/nghiệp vụ, **83** kiểm tra xếp lịch, **150** kiểm tra chấm công, **46** kiểm tra Razor/trình duyệt.
- **Chưa nạp bản mới vào web thật, chưa nghiệm thu bằng tài khoản thực, chưa cấu hình grants/người duyệt thực, chưa publish Production.** Không coi build hoặc kiểm tra RAM là nghiệm thu ghi/concurrency SQL.
- Mã của đợt này **chưa commit/push**, gồm cả nhiều tệp mới chưa được Git theo dõi. Không reset/clean hoặc bỏ các tệp này.
- Fixture giao diện RAM tại `127.0.0.1:6063` đã dừng sau kiểm tra. Các lần dừng fixture đều xác minh đúng executable dưới `artifacts/schedule-approval-news` và cờ `--serve-feature-ui`; không dừng web/Worker thật.
- Khi kiểm tra listener lúc ghi bàn giao, không thấy kết quả cho các cổng `7191`, `5058`, `6063`, `7190`. Đây chỉ là quan sát cổng tại thời điểm kiểm tra, không phải xác nhận trạng thái toàn bộ Production/Worker.

## 2. Chỉ đạo nghiệp vụ cuối cùng của người dùng

1. Trưởng chi nhánh được phân quyền cho nhánh của mình tự xếp lịch rồi gửi HCNS xác nhận. HCNS có thể tự xếp, chỉnh lịch mà không phải chờ trưởng chi nhánh.
2. Gửi/duyệt lịch dùng **người phê duyệt được cấu hình trong Chi nhánh**.
3. Luồng chính: **trưởng nhánh xếp nháp → gửi HCNS → xác nhận lịch → công khai lịch**.
4. Xác nhận và công khai là hai bước riêng. Chỉ khi công khai mới có hiệu lực trong lịch cá nhân/chấm công và **tự gửi thông báo** cho nhân viên liên quan. Người dùng đã thay yêu cầu cũ về nút thông báo riêng: **không làm nút gửi thông báo riêng**.
5. Duyệt công có nút cho cấp 2 **Khóa sửa công**, ngăn cấp 1 sửa công. Có mở khóa do cấp 2, lý do và audit.
6. Giao diện cần sửa là **tab cấu hình người duyệt cấp 1/cấp 2 trong Chi nhánh**, không phải yêu cầu thiết kế lại toàn bộ trang chốt công tháng.
7. Lịch của tôi phải hiển thị công việc chi tiết tương tự chế độ lịch của Công việc của tôi.
8. Thêm bản tin nội bộ cho toàn bộ nhân viên hoặc người được chọn; hỗ trợ văn bản, ảnh/tài liệu, kể cả **chỉ gửi tệp**, trình bày như trang bản tin.

## 3. Git và bản build

- Workspace: `C:\Users\hoang\source\repos\NhatTanHRM`.
- Nhánh hiện tại: **`codex/cham-cong-tiep-theo-20261208`**.
- HEAD: **`93256f7b566ca526d653aed3d3a4f68516a68f28`** — `Complete attendance device replacement and biometric synchronization`.
- Yêu cầu trước đó đẩy mã lên `main`, tạo nhánh mới đã được thực hiện trước đợt chức năng này. Không hiểu thành lệnh tự đẩy tiếp đợt hiện tại lên main.
- Build hiện tại: `artifacts/schedule-approval-news/bin/NhatTanHRM/release/NhatTanHRM.dll`.
- Lệnh build:

```powershell
dotnet build src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --artifacts-path artifacts/schedule-approval-news --no-restore -p:UseSharedCompilation=false -v minimal
```

- Log build cuối: `artifacts/schedule-approval-news/build.log`.
- Build này không đồng nghĩa localhost/F5 hoặc Production đã nạp DLL mới.

## 4. Xếp lịch nháp, gửi duyệt, xác nhận, công khai

### Dữ liệu và hành vi

- Thêm `ScheduleReview`, `ScheduleReviewItem`, enum `ScheduleReviewStatus`: Draft, Submitted, Confirmed, Published, Rejected.
- Bản nháp giữ `BeforeJson`/`AfterJson`, người tạo, thời gian, RowVersion; sửa lịch đã tồn tại giữ ID gốc, lịch mới dùng ID âm trong bảng quản lý để chỉnh tiếp.
- Planner đọc lịch hiệu lực cộng lớp nháp qua `WorkSchedulePlanner.Overlay`/`ReadAsync`. **Không thay bản lịch đang có hiệu lực khi lưu nháp**.
- Mỗi chi nhánh chỉ có một bản đang xử lý (Draft/Submitted/Confirmed), có unique filtered index; tối đa 10.000 thay đổi trong phạm vi 366 ngày.
- Gửi áp dụng toàn bộ nháp của chi nhánh, không chỉ nhân viên/từ khóa đang lọc.
- Gửi tạo `ApprovalInstance` loại **`WORK_SCHEDULE`**, liên kết `ScheduleReviewId`, dùng cấu hình chung chi nhánh và snapshot hai cấp có sẵn. Có thể bỏ qua cấp 1 theo chính sách hiện hữu; người gửi không tự duyệt instance của mình.
- Người được phân công xử lý theo bước; xác nhận cuối chỉ chuyển Confirmed. Lịch cá nhân/chấm công vẫn giữ bản trước.
- Công khai là POST riêng, kiểm lại RowVersion, trạng thái, lịch gốc, nhân viên còn hoạt động/chi nhánh và trùng giờ trong transaction Serializable. Lịch, audit và thông báo nhân viên được lưu cùng transaction. Gửi/công khai lặp không tạo thông báo lặp.
- Có trả lại, thu hồi bởi người gửi, hủy và tạo lại nháp để sửa. Sửa lại bản đã xác nhận cần xác nhận lại. Không mở sửa trực tiếp bản đang Submitted/Confirmed.
- HCNS có `Schedules.Approve` phạm vi toàn công ty được **xác nhận trực tiếp bản Draft**, kể cả nháp ban đầu do trưởng nhánh tạo, để có thể tự xử lý không cần trưởng nhánh gửi. Đây là thao tác rõ trên giao diện, có audit; **không dùng đường này cho bản đã Submitted**. Sau xác nhận vẫn phải công khai riêng.
- Gửi/bước duyệt tạo thông báo cho người duyệt hoặc người gửi; thông báo lịch cho nhân viên chỉ tạo khi công khai.
- Bảng đối chiếu đọc tối đa 25 thay đổi/lần, tải tiếp theo trang và đúng RowVersion; danh sách ưu tiên bản đang xử lý rồi lịch sử gần nhất, tối đa 50 bản.
- Giữ bộ lọc query/write Authorization V2. Không cho scope bản thân/phòng ban dùng đường quản lý lịch; hỗ trợ All/OwnBranch/CustomBranches. Kiểm người duyệt có quyền tại đúng chi nhánh khi chọn/cấu hình/gửi.

### Quyền và cấu hình cần làm sau khi nạp web

- Trưởng nhánh: `Schedules.View`, `Schedules.Plan`, `Schedules.Save`, `Schedules.Submit`; scope OwnBranch hoặc CustomBranches phù hợp.
- Nếu là người duyệt cấp 1: thêm `Schedules.Approve` đúng nhánh.
- HCNS: `Schedules.View`, quyền lập/lưu khi cần, `Schedules.Approve`, `Schedules.Publish`; phạm vi đúng trách nhiệm. Xác nhận trực tiếp yêu cầu Approve toàn công ty.
- Vào **Chi nhánh → tab người duyệt → Xác nhận lịch làm việc**, lưu cấp 1/cấp 2. Không tự suy diễn hoặc sao chép người duyệt từ loại đơn khác.
- Quyền mới chỉ thêm vào danh mục qua migration; **không tự grant cho vai trò/tài khoản thực**.

### Tệp chính

- `Models/ScheduleReview.cs`, `Data/ApplicationDbContext.ScheduleReview.cs`.
- `Controllers/WorkScheduleController.cs`, `Controllers/WorkScheduleController.Reviews.cs`.
- `Services/WorkSchedulePlanner.cs`, `Services/ApprovalWorkflowService.cs`.
- `Models/ApprovalWorkflow.cs`, `Data/ApplicationDbContext.ApprovalWorkflow.cs`.
- `Controllers/ApprovalInboxController.cs`, `Views/ApprovalInbox/Index.cshtml`.
- `Views/WorkSchedule/Index.cshtml`, `wwwroot/js/work-schedule.js`, `wwwroot/js/schedule-reviews.js`.

## 5. Khóa sửa công cấp 1

- Thêm vào `AttendanceClosingPeriod`: `Level1EditingLocked`, `EditLockedAt`, `EditLockedBy`.
- POST `AttendanceClosing/LockEditing` và `UnlockEditing`: CSRF, quyền View/Approve đúng nhánh, RowVersion kỳ công, lý do bắt buộc, khóa giao dịch kỳ công và audit.
- Chỉ cấp 2 được phân công có quyền khóa/mở khóa. Khi còn approval instance Pending dùng snapshot cấp 2; ngoài trạng thái đó dùng cấu hình chi nhánh hiện hành để việc đổi người phụ trách không làm kẹt mở khóa.
- Kiểm máy chủ chặn cấp 1 xác nhận/điều chỉnh công, tính lại, gửi và thu hồi để sửa khi bị khóa. Ẩn các điều khiển tương ứng trên trang và chi tiết ngày.
- `AttendanceExplanationFinalApprovalService` kiểm khóa trước khi áp điều chỉnh qua giải trình, tránh đi vòng qua luồng khác.
- Không sửa/xóa snapshot đã chốt và không ngăn thu nhận dữ liệu chấm công gốc hoặc cơ chế phát hiện thay đổi nguồn.
- Tệp trọng tâm: `Services/AttendanceClosingService.EditLock.cs`, `Services/AttendanceClosingService.cs`, `Controllers/AttendanceClosingController.cs`, `Services/AttendanceExplanationFinalApprovalService.cs`, model/viewmodel/partial/js AttendanceClosing.

## 6. Giao diện người duyệt và lịch cá nhân

- Tab người duyệt Chi nhánh: sơ đồ luồng, hai vùng cấp 1/cấp 2, tìm kiếm, thẻ tên đã chọn có thể bỏ chọn; giữ binding/form và script hiện hữu. Tài khoản chỉ xem có phần tên người duyệt riêng bên ngoài form bị ẩn theo quyền.
- CSS mới `wwwroot/css/branch-workflow.css`; sửa `Views/Branch/Edit.cshtml`, `_WorkflowPanel.cshtml`, `wwwroot/js/branch-workflow.js`.
- Lịch cá nhân dùng chung `Views/MyWork/_CalendarTask.cshtml`: trạng thái (cả trạng thái tùy chỉnh được phép đọc), tiến độ, hạn/bắt đầu/hoàn thành, mã, ưu tiên, không gian; mở modal chi tiết hiện hữu.
- Giữ quyền task/membership/privacy, giới hạn ba thẻ/ngày và liên kết xem thêm. Query preview SQL vẫn giới hạn theo ngày và lọc quyền trước phân trang.
- Trên điện thoại lịch cuộn ngang trong vùng riêng, có hướng dẫn và focus bàn phím, tránh thẻ bị ép thành từng chữ trong bảy cột hẹp.
- Tệp: `Services/PersonalScheduleTasks.cs`, `Controllers/MyScheduleController.cs`, `Views/MySchedule/Index.cshtml`, partial MyWork nói trên, `wwwroot/css/work-schedule.css`.

## 7. Bản tin nội bộ

- Model mới: `NewsArticle`, `NewsRecipient`, `NewsAttachment`; DbSet/config trong `Data/ApplicationDbContext.News.cs`.
- `NewsController`, `NewsArticleForm`, `Views/News/{Index,Details,Edit}.cshtml`, `wwwroot/css/news.css`, `wwwroot/js/news.js`.
- Feed dạng thẻ, bài chi tiết, đoạn giới thiệu, nội dung văn bản có xuống dòng, ảnh đại diện từ ảnh đính kèm đầu tiên, danh sách tài liệu.
- Có thể gửi văn bản, tệp hoặc cả hai; **phải có ít nhất nội dung hoặc một tệp**. Không ép người gửi tệp nhập văn bản giả.
- Chọn toàn bộ nhân viên hoặc các nhân viên đang hoạt động. Nhân viên được chọn chưa có tài khoản vẫn là người nhận bài; thông báo chỉ tạo cho tài khoản hoạt động có liên kết nhân viên đang làm việc.
- Soạn/sửa Draft; công khai gửi thông báo một lần. Bản Published không có sửa trực tiếp trong đợt này.
- Quyền quản lý: `InternalNews.Edit` và `InternalNews.Publish` toàn công ty. Người đọc dùng `PersonalNotifications.View` hiện có, cộng kiểm tra nhân viên hoạt động và đúng audience ở máy chủ.
- Tệp lưu riêng ở `PrivateUploads/News`, tên GUID; tải qua controller kiểm lại quyền người nhận. Không phục vụ như static file. Chấp nhận PDF/DOCX/XLSX/TXT/PNG/JPG/JPEG; tối đa 10 tệp, 10 MB/tệp, 50 MB/bản tin kể cả tệp đã lưu.
- Không render HTML người dùng bằng `Html.Raw`. Nội dung bài và bảng đối chiếu lịch được mã hóa/textContent; file HTML không được nhận. Trang/tệp có no-store; ảnh có MIME cố định và nosniff.
- Tiêu đề bài tối đa 200 ký tự nhưng tiêu đề `Notification` hiện có chỉ 180; đã cắt riêng bản xem trước thông báo, giữ tiêu đề bài đầy đủ và không cắt giữa surrogate pair.
- Nếu lỗi trước commit thì xóa tệp mới của lần lưu; nếu đã bắt đầu commit mà kết quả không xác định thì giữ tệp để đối chiếu, tránh xóa tệp có thể đã được SQL ghi nhận.
- Thêm category/target Notification ở cuối enum để giữ số cũ, sidebar, nhãn/icon, deep link và truy vấn visibility. Mất quyền người nhận phải mất quyền đọc bài, tải tệp và xem thông báo cũ.
- Thêm kiểm tra tham chiếu mới khi xóa chi nhánh/nhân viên, tránh lỗi FK và giữ lịch sử nháp/bản tin.

## 8. Migration và các quy tắc phải giữ

- Ba tệp migration/snapshot: `Migrations/20261208125058_AddScheduleReviewNewsAndAttendanceEditLock.cs`, `.Designer.cs`, `ApplicationDbContextModelSnapshot.cs`.
- Đã áp ngày 08/12/2026. Log: `artifacts/schedule-approval-news/migration-apply.log`, `migration-status-before.log`, `migration-status-after.log`.
- Có thêm bảng nháp/bản tin, ba cột khóa công, FK approval review và mở rộng check constraint đúng một chủ thể của instance; thêm 5 quyền danh mục (IDs 238–242): Schedules.Submit/Approve/Publish, InternalNews.Edit/Publish.
- Không sửa migration đã áp. Không chạy Down/revert, seed, grant tự động, activation, cleanup/backfill cũ hoặc công cụ chữ ký/hash/release gate.
- Chỉ HRM_DB, không tạo/phục hồi database thử, không tự backup. Không tạo bản tin/lịch/nhân viên thử trong HRM_DB.
- Không sửa/khởi động lại ISUP Worker trong đợt này. Không dọn thư mục runtime Worker hoặc dữ liệu nghiệp vụ khi dọn build.
- Phiên trước từng bị automatic approval review chặn thao tác stop/start web thật dù người dùng đã cho phép; không lặp lại hoặc vượt chặn. Không dùng PID trong bàn giao cũ để dừng process hiện tại. Cần đọc lại trạng thái runtime và xử lý đúng quy tắc/ủy quyền khi tiếp tục.

## 9. Kiểm tra đã thực hiện và giới hạn

| Bộ kiểm tra | Kết quả | Bằng chứng |
| --- | --- | --- |
| Build ứng dụng Release cuối | 0 lỗi, 0 cảnh báo | `artifacts/schedule-approval-news/build.log` |
| Authorization V2 + nghiệp vụ mới | 484 đạt | `authorization-checks.log` |
| Nghiệp vụ xếp lịch | 83 đạt | `scheduling-checks.log` |
| Chấm công | 150 đạt | `attendance-checks.log` |
| Razor/Edge headless, 1366px và 390px | 46 đạt | `ui/checks.json`, ảnh `ui/*.png` |
| JavaScript thay đổi | Node --check đạt | schedule-reviews, work-schedule, branch-workflow, news, attendance-closing |
| Diff | `git diff --check` đạt | kiểm cuối trước bàn giao |
| HRM_DB sau migration | 0 pending | `migration-status-after.log` |

Các log ở bảng là đường dẫn tương đối dưới `artifacts/schedule-approval-news` trừ khi ghi đầy đủ.

Kiểm tra mới có: không thay lịch hiệu lực khi lưu/gửi/xác nhận; định tuyến cấp 2 theo nhánh; chặn người ngoài phạm vi và tự duyệt; ID nháp âm sửa tiếp; công khai riêng tự thông báo, chống lặp và ghi đè lịch đã sửa; HCNS xác nhận nháp không chờ trưởng nhánh; paging đối chiếu SQL; quyền khóa sửa; bài nháp/người nhận/tệp riêng/mất quyền; HTML bị từ chối; tin chỉ tệp; tiêu đề dài không vượt cột thông báo.

Fixture UI: `tests/NhatTanHRM.Tests/AuthorizationV2/FeatureUiPreview.cs`, tùy chọn `--serve-feature-ui`, chỉ local `127.0.0.1:6063`, EF InMemory, không chạy Program web thật hoặc Worker. Chặn truy cập controller thật trong fixture; Python chặn HTTP nghiệp vụ bằng phản hồi mẫu. Không dùng làm bằng chứng ghi SQL thành công. Tệp tải lên thử chỉ được tạo dưới artifact, đã xóa sau kiểm tra.

Lệnh tham khảo (không cần lặp tất cả nếu không có thay đổi mới):

```powershell
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/schedule-approval-news --no-restore -p:UseSharedCompilation=false -- --suite authorization
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/schedule-approval-news -p:UseSharedCompilation=false -- --suite scheduling
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/schedule-approval-news -p:UseSharedCompilation=false -- --suite attendance
```

Để chạy lại UI, dùng đúng fixture test trên và `browser-feature-ui.py`. Máy hiện có Playwright tại `artifacts/tools/python-playwright`; cần đặt `PYTHONPATH` đến thư mục đó và `PLAYWRIGHT_NODEJS_PATH` đến `C:/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Microsoft/VisualStudio/NodeJs/node.exe`; dùng Edge channel `msedge`. Không mở fixture SQL/integration khác: một số project acceptance yêu cầu database riêng, trái giới hạn không tạo/phục hồi database của lượt này.

## 10. Việc tiếp theo, theo thứ tự

1. Đọc file này, `AGENTS.md`, phần đầu `docs/DEVELOPMENT_WORKFLOW.md`; kiểm `git status` để bảo toàn toàn bộ thay đổi.
2. Không cần tạo lại hoặc áp lại migration đã hoàn tất. Nếu nguồn đổi thêm, chỉ kiểm pending/model theo luồng chuẩn.
3. Nạp đúng bản mới vào Development bằng F5 theo quy trình được phép, chỉ localhost, không chạy Worker Production. Xác minh process/cổng thực; không suy đoán DLL mới đã được nạp.
4. Cấu hình quyền/phạm vi và người duyệt thực như mục 4, quyền cấp 2 chốt công và quản lý bản tin. Không tự chọn người thật hoặc grant hàng loạt thiếu đối chiếu.
5. Nghiệm thu có chủ đích bằng tài khoản trưởng nhánh/HCNS/cấp 1/cấp 2/nhân viên, không tạo dữ liệu giả tùy tiện trong HRM_DB: nháp chưa đổi lịch cá nhân → gửi → xác nhận vẫn chưa đổi → công khai mới đổi và có thông báo; thử phạm vi nhánh khác; khóa/mở khóa công; tin toàn bộ/chọn người/tệp và quyền tải.
6. Nếu lỗi cần sửa, giữ Serializable/CSRF/RowVersion/snapshot/audit, bảo toàn dữ liệu và không đổi Worker để chữa lỗi web.
7. Sau nghiệm thu, báo rõ kết quả thật và phần chưa kiểm. Chỉ commit/push hoặc publish khi được yêu cầu tiếp theo; đợt này đang ở working tree.

## 11. Những việc cũ không được tự khởi động lại

- Chi tiết sinh trắc học, ID máy, MCCTEST, đồng bộ và thay người giữ nguyên ở [BAN_GIAO_CHAM_CONG_2026-12-08.md](BAN_GIAO_CHAM_CONG_2026-12-08.md). Đây là lịch sử riêng; không coi các PID hoặc tình trạng online ghi ở đó là hiện tại.
- Đã đẩy đợt sinh trắc trước lên main và tạo nhánh mới nêu ở mục 3. Các mục “chưa push” cũ trong file máy chấm công là trạng thái tại thời điểm lịch sử tương ứng.
- Yêu cầu xem SDK QuickNV/Linux và sao lưu đã được người dùng dừng, chuyển sang sửa chức năng. Không tự thay SDK, chuyển Linux, tạo backup hoặc tiếp tục lệnh xóa/đồng bộ máy vì đọc lại hội thoại cũ.
- Trong đợt chức năng này không có kiểm thiết bị thật, không xác nhận thêm trạng thái ID/mẫu nào; không đổi kết quả bàn giao sinh trắc cũ thành kết quả mới.

## 12. Danh sách tệp cần giữ

Danh sách working tree đầy đủ tại thời điểm bàn giao được ghi ở [BAN_GIAO_CHUC_NANG_2026-12-08_FILES.txt](BAN_GIAO_CHUC_NANG_2026-12-08_FILES.txt). Có cả tệp mới chưa tracked; cần đưa đủ migration, model, controller, views, CSS/JS và test khi commit sau này. Artifact/log/ảnh UI là đầu ra cục bộ, không mặc nhiên đưa lên Git.
