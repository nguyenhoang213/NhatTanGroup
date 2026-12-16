# Bàn giao Công việc định kỳ — 06/12/2026

## Cập nhật modal và nhập liệu 06/12/2026

Đã sửa lỗi mã hóa nhãn “Công việc chính”, “Tạo công việc” và loại bỏ nút sử dụng mẫu bị lặp. Dùng UTF-8 khi sửa Razor; không đưa chuỗi Unicode qua pipeline PowerShell dùng ASCII.

Modal tạo hiện có bốn tab, cây nháp nhiều cấp với khóa không tái sử dụng, sửa từng nút ngay trong modal, checklist/chuyển thành việc con, trình thiết kế báo cáo dùng chung, chọn nguồn từ các việc chưa lưu, tùy chọn báo cáo bắt buộc và tài liệu theo nút. Service blueprint kiểm tra quyền giao việc, quy trình bắt buộc và ánh xạ nguồn trong transaction MVC hiện có. Chọn mẫu qua danh sách AJAX nội tuyến; sao chép tài liệu và ghi lịch sử sử dụng thư viện. Thông tin chung được chia sẻ với form sửa.

Chi tiết đã tách sáu tab (ẩn Báo cáo nếu chưa có cấu hình), header thông tin, menu thao tác, tình trạng báo cáo ở cây con, số liệu tổng hợp, dữ liệu nguồn và lịch sử nộp. Bản nháp được ghi trong lịch sử nghiệp vụ riêng, không được tính như báo cáo đã nộp. Sửa resolver phân quyền báo cáo để nhận RowVersion từ trường ẩn khi TagHelper kiểm tra form; vẫn kiểm quan hệ người giao/người phụ trách và kiểm lại POST.

Ô nhập số hiển thị phân nhóm `111,111,111`, phần trăm `12.5%`; trường ẩn gửi giá trị chuẩn `111111111` / `12.5`. Kiểm kiểu, giới hạn và độ chính xác ở cả trình duyệt và backend. Cấu hình min/max của phần trăm giao với giới hạn 0–100. Áp dụng cả xem trước biểu mẫu và dữ liệu tổng hợp chỉ đọc. Không có migration mới cho lượt modal này.

Bằng chứng: `artifacts/work-acceptance/library-composer-final.txt` (68 SQL/HTTP + 15 kiểm tra thư viện trên trình duyệt); `composer-browser.json` (23 kiểm tra composer, gồm mã hóa, rollback, idempotence, số/phần trăm, nháp/nộp/tổng hợp và hai modal trên mobile); các ảnh `composer-create-desktop.png`, `composer-create-mobile.png`, `composer-detail-modal-desktop.png`, `composer-detail-mobile.png`. Lệnh chạy tập trung: đặt kết nối database test được cho phép như trước, `WORK_LIBRARY_BROWSER_ONLY=1`, `WORK_COMPOSER_BROWSER_ONLY=1`, rồi chạy dự án WorkAcceptanceTests với `--library-only`. Để chạy SQL/thư viện/composer cùng nhau: bỏ hai biến trên, đặt `WORK_LIBRARY_SKIP_AJAX=1`.

**Chưa hoàn tất toàn bộ yêu cầu bổ sung về dùng chung giao diện**: editor thư viện mẫu và editor định kỳ vẫn có phần form riêng; chưa hợp nhất toàn bộ bốn tab composer cho hai editor đó, chưa chuyển trực tiếp cây đang nhập thành cấu hình định kỳ ngay trong composer, chưa sửa toàn bộ cây công việc thực có dữ liệu qua cùng editor. Không coi các kết quả ở trên là nghiệm thu các phần còn thiếu này. Không cập nhật HRM_DB/Production, publish, commit hoặc push.

## Cập nhật hoàn tất lượt tiếp tục 06/12/2026

Các mục định kỳ còn thiếu bên dưới đã được nghiệm thu: **54 SQL/HTTP + 13 trình duyệt đạt**, gồm file hợp lệ, bảo toàn snapshot, rollback sau khi đã ghi cây, runner catch-up/dispatch bằng fixture và số truy vấn danh sách (22). Đã sửa lỗi trùng tên lưu tệp qua các kỳ và preview làm đổi RowVersion.

Đồng thời đã triển khai yêu cầu Quản lý mẫu A–E: **62 SQL/HTTP + 13 trình duyệt đạt**; rà soát và bổ sung AJAX cho 12 trang danh sách/lịch, thêm **29 kiểm tra trình duyệt đạt**. Bộ offline đạt **1.836 kiểm tra**, không mở SQL. Build Release cuối 0 lỗi/0 cảnh báo; model khớp migration.

Biên bản, phạm vi, giới hạn và đường dẫn bằng chứng tại [WORK_ACCEPTANCE.md](WORK_ACCEPTANCE.md), mục cập nhật 06/12/2026. Migration mới `20261205175606_AddWorkTemplateLibrary` đã áp vào database test được cho phép; **chưa áp HRM_DB/Production**. HRM_DB được đọc thấy 71 migration đã áp, còn pending migration thư viện này. Không publish, commit, push, sao lưu hoặc khởi chạy Worker Production.

Nội dung bên dưới là bàn giao ban đầu; các ghi chú “chưa nghiệm thu” của phạm vi định kỳ đã được thay bằng kết quả mới nhất ở trên. Những hạng mục module rộng ngoài phạm vi vẫn giữ như ghi chú ban đầu.

## Trạng thái dừng

Người dùng yêu cầu dừng và bàn giao vì hết limit. Đã dừng tiến trình kiểm thử riêng của phiên này. Chưa nghiệm thu hoàn tất. Không commit, push hoặc cập nhật HRM_DB/Production. Không khởi chạy Worker Production.

## Phạm vi và yêu cầu tiếp tục

Bản yêu cầu định kỳ mới nhất của người dùng là bản chuẩn; giao diện theo các ảnh đã gửi. Modal quản lý khoảng 1200px, tìm kiếm, 4 tab trạng thái, bảng và menu thao tác. Tạo/chỉnh sửa trong cùng modal với 3 tab: Thông tin công việc / Hạng mục thực hiện / Thiết lập lặp lại. Tạo mới độc lập, không bắt buộc có mẫu hoặc công việc nguồn. Hai chế độ theo lịch và tạo trước toàn bộ; UTC+7, cây nhiều cấp, quyền riêng tư, transaction, chống trùng. Giữ nguyên giao diện MyWork chính, quyền, 4 cách tính tiến độ và nghiệm thu. Không tự cập nhật database, commit hoặc push.

## Đã triển khai trong mã nguồn

- Menu Công việc định kỳ trong `Views/MyWork/Index.cshtml` đã có `wm-tools-open`, mode `recurring`. Trước đó vẫn dẫn sang trang cũ, đây là nguyên nhân ảnh người dùng còn thấy giao diện cũ.
- `Repeating?section=schedules` với header `X-Work-Tools: 1` trả partial quản lý; không có header chuyển về MyWork với `tools=recurring` để JS tự mở modal, hỗ trợ URL cũ.
- Controller mới `Controllers/MyWorkController.RecurringManager.cs`: panel quản lý/editor/records dùng action Repeating hiện có; POST SaveRecurring và PreviewRecurring đã thêm manifest, registry và resolver Authorization V2.
- Partial mới `_RecurringManager.cshtml`, `_RecurringEditor.cshtml`, `_RecurringRecords.cshtml`, `_RecurringReportFields.cshtml`. Có tìm kiếm, trạng thái, menu xem/chỉnh sửa/công việc đã sinh/lịch sử/tạo ngay/tạm dừng/tiếp tục/kết thúc/xóa. Form mới 3 tab, cây con cấu hình người phụ trách/thời hạn/trọng số/cách tính tiến độ, checklist, tài liệu mẫu, thiết kế biểu mẫu báo cáo có kiểm quyền.
- `wwwroot/js/work-recurring.js`: điều hướng 3 tab, cây con, nhân sự, xem trước và xác nhận tạo hàng loạt, AJAX lưu, footer ngoài form. `work-tools.css` bổ sung kiểu scoped modal, desktop/mobile; không sửa bảng/cây/filter chính.
- `work-tools.js` sửa race: bộ đếm debounce tìm kiếm có thể ghi đè form khi bấm Tạo mới quá nhanh. Hủy timer khi mở link; chỉ submit tìm kiếm nếu form còn nối DOM.
- `WorkRecurringDraftModel.RowVersion` đổi thành nullable: form mới gửi chuỗi rỗng từng bị MVC coi là required; chỉnh sửa vẫn so sánh RowVersion trong service.
- `WorkTaskRepeatingService.Standalone.cs`: lưu cấu hình độc lập, preview giới hạn 200 công việc, sinh kỳ chung service, transaction, unique occurrence; sửa cập nhật cấu hình để không SetValues vào khóa chính/RowVersion/CreatedAt; kiểm số gốc trước SingleOrDefault.
- `State` thêm `now`, pause/resume/stop/delete; truyền đường dẫn tài liệu từ controller. Không xóa công việc đã sinh.
- Worker gọi chung GeneratePeriod và có dispatch thông báo giao việc đến hạn. Worker vẫn chỉ bật khi Production + cấu hình Enabled; KHÔNG chạy trong phiên này.
- Tài liệu mẫu lưu vật lý tại PrivateUploads/WorkTasks theo policy hiện có, metadata WorkRecurringTemplateFiles, rollback xóa file mới. Khi sinh kỳ thêm attachment của root để dùng download/ACL hiện có; xóa khỏi cấu hình chỉ archive metadata, không xóa file/kỳ trước.
- Biểu mẫu báo cáo tận dụng WorkTaskReportService và JS builder hiện có; UI chỉ hiện khi có ManageReportForms + quyền ReportForm của không gian; backend kiểm lại. Chưa kiểm thử các bổ sung tài liệu/builder mới nhất.

## Migration và database

- Đã tạo migration `20261205170516_AddStandaloneRecurringWork` (cs + Designer + snapshot), bổ sung các cột AssignmentNoticeDueAtUtc / RecurringPeriodUtc / RecurringScheduleId và cấu hình độc lập, file mẫu. Migration trước đó: `20261205162528_AddStructuredTaskReports`.
- Build và `dotnet ef migrations has-pending-model-changes --project NhatTanHRM --configuration Release --no-build` từng đạt sau tạo migration. Script sinh tại `artifacts/work-acceptance/standalone-recurring-migration.sql`.
- Người dùng đã cho phép rõ ràng cập nhật **database test đã có** `HRM_AuthorizationV2Test_20261205_396bb67d`. Đã áp dụng UpOperations của AddStandaloneRecurringWork vào đúng DB này (schema test dùng EnsureCreated, không chạy cả lịch sử migration). Không tạo database mới.
- Kết nối test trong `artifacts/work-acceptance/connection.local.txt`; không đưa chuỗi kết nối vào báo cáo/chat. Không sửa HRM_DB. Trạng thái HRM_DB chỉ được đọc trong harness; không biết người dùng đã tự áp dụng migration hay chưa, phải kiểm chỉ đọc nếu cần.

## Kết quả đã kiểm chứng và giới hạn

**Cập nhật lúc dừng:** trong lúc kiểm tra và dừng tiến trình, lượt kiểm thử cuối đã kịp ghi đủ kết quả: `recurring-sql.json` có **34 checks đạt**; `recurring-http.txt` đã ghi browser đạt cả chỉnh sửa, preview, mobile, URL cũ và không lỗi JavaScript. `recurring-browser.json` là kết quả browser cuối, đã có `recurring-editor-mobile.png` và `recurring-manager-mobile.png`. Vì vậy các ghi chú “chưa chạy xong” bên dưới mô tả trạng thái trước đó; ưu tiên kết quả cuối này. Các case root-only, rollback upload lỗi, sửa định nghĩa giữ nguyên cây cũ và pause/resume/stop/delete đều đã đạt trong 34 SQL checks. Chưa kiểm chứng upload hợp lệ, report builder đầy đủ, worker catch-up/dispatch thực tế bằng fixture, rollback lỗi giữa cây và SQL query count. Không đánh dấu hoàn tất toàn bộ yêu cầu định kỳ.

- Release build từng thành công 0 lỗi/0 cảnh báo cho modal và service ban đầu. Các lệnh dotnet run sau đó cũng đã biên dịch được các thay đổi mới nhất trước khi chạy test, nhưng chưa chốt build Release/nghiệm thu cuối sau lần chỉnh cuối.
- `artifacts/work-acceptance/recurring-sql.json`: lần hoàn chỉnh trước các bổ sung cuối có các kiểm tra đã đạt: partial quản lý/editor; lưu scheduled không cần nguồn; không sinh root dư; giờ 08:30 UTC+7; retry idempotent; hạn chế quyền tạo; từ chối người khác đọc cấu hình/lịch sử; tạo ngay; stale request không tạo kỳ mới; cây 5 cấp; reset progress/checklist; ngày và effective privacy; deferred notices; preview 3 kỳ/15 việc; bắt xác nhận; request đồng thời sinh đúng 3 cây; pre-generated NextRun null; tháng 2 năm nhuận.
- Test privacy cá nhân phải dùng `EffectivePrivacy(task)` vì cột Privacy null hợp lệ cho cá nhân (Visibility Private). Đã sửa assertion, không sửa nghiệp vụ.
- Browser thật Edge đã từng xác nhận: modal không chuyển trang, rộng1200/font13, 4 tab/8 cột; tạo mới cùng modal3tab; giờ mặc định00:00; thụt cây20px; lưu mới AJAX quay lại quản lý. Chưa hoàn tất cả chuỗi browser cuối.
- Browser từng dừng khi tìm link Chỉnh sửa bằng accessible name chính xác. HTML/screenshot xác nhận link có và dropdown hiển thị đúng; icon Bootstrap thiếu aria-hidden có thể làm tên truy cập không khớp. Đã thêm aria-hidden vào icon ở partial mới, **chưa chạy xong kiểm chứng lại sau sửa này**.
- Browser từng dừng khi bấm Tạo mới quá nhanh sau tìm kiếm; đã sửa debounce race nói trên, kiểm chứng sau sửa đã vào được form và lưu mới.
- Thêm các SQL checks mới: scope root-only persist false, rollback khi file exe bị từ chối sau lưu draft, chỉnh sửa không thay cây đã sinh, pause/resume/stop/delete giữ cây. **Lượt chạy cuối bị người dùng yêu cầu dừng khi mới bootstrap/đầu các kiểm tra, chưa xác nhận các case mới này đạt.**
- Chưa kiểm chứng cuối: upload file hợp lệ/thừa kế tải file; builder biểu mẫu quyền hạn; lưu chỉnh sửa trên browser; mobile screenshot; root-only; worker catch-up và dispatch đến hạn bằng fixture; rollback lỗi giữa cây; tránh N+1 ở các action/tag helper. Không gọi hoàn thành.

## Bằng chứng và test

- `tests/NhatTanHRM.Tests/WorkAcceptance/WorkRecurringAcceptance.cs` và `browser-recurring.py` mới, chỉ chạy nhóm định kỳ.
- `Program.cs` thêm `--upgrade-recurring-test --upgrade-only` (guard đúng tên DB được phép; đã áp, không cần lặp), `--recurring-only`.
- `WorkAcceptance.cs` chuyển sang nhóm định kỳ khi env WORK_RECURRING_ONLY; fixture tài khoản owner/manager/second/outsider, host Identity/MVC thật. Không worker Production.
- Browser-only: env `WORK_RECURRING_BROWSER_ONLY=1`; dùng context lần SQL trước. Test browser đã sửa để tạo tên ngẫu nhiên và không giả định số hàng đúng 2 khi test DB có dữ liệu những lần trước.
- Log: recurring-http.txt (lượt cuối bị dừng), recurring-browser-http.txt, recurring-sql.json, recurring-context.json. `recurring-host-errors.txt` từng rỗng (race UI không phải server exception).
- Ảnh tạm: recurring-manager-desktop.png, recurring-editor-desktop.png, recurring-menu-desktop.png trong artifacts/work-acceptance. Chưa có bộ ảnh mobile đạt cuối cùng.

## Lệnh tiếp tục

```powershell
$env:QUANLYNHANSU_INTEGRATION_CONNECTION=Get-Content artifacts/work-acceptance/connection.local.txt -Raw
$env:PYTHONPATH=(Resolve-Path artifacts/tools/python-playwright).Path
$env:PYTHONIOENCODING='utf-8'
Remove-Item Env:WORK_RECURRING_BROWSER_ONLY -ErrorAction SilentlyContinue
dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite work-acceptance --recurring-only *> artifacts/work-acceptance/recurring-http.txt
# Chỉ khi SQL đã đạt và cần sửa/kiểm lại UI:
$env:WORK_RECURRING_BROWSER_ONLY='1'
dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -- --suite work-acceptance --recurring-only *> artifacts/work-acceptance/recurring-browser-http.txt
dotnet build src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-restore
```

Không chạy fixture vào HRM_DB; không tạo DB khác. Không chạy lại các suite toàn hệ thống không liên quan.

## Những phần trước cần giữ

Mẫu công việc đã có modal riêng, SQL và browser18 checks ở enhancements artifacts trước phiên này. Copy single/tree và overview/report đã triển khai; xem báo cáo/log trước để biết phạm vi, không khẳng định toàn bộ yêu cầu rộng đã xong. Còn các yêu cầu module rộng chưa chốt: giao việc hàng loạt, tracking thời gian đầy đủ, thống kê phòng ban/chi nhánh và các case nghiệm thu toàn phần định kỳ. Các thay đổi rất nhiều file từ các phiên trước đều chưa commit; không revert/gộp hoặc xóa ngoài phạm vi. Tài liệu trước: PERFORMANCE_OPTIMIZATION.md, WORK_ACCEPTANCE.md, WORK_UI_REDESIGN.md, WORKSPACE_SETTINGS.md.
