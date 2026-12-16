# Nghiệm thu module Công việc — cập nhật 06/12/2026

## Điều hướng mobile, báo cáo và thông báo — 06/12/2026

Đã publish bốn chỉnh sửa giao diện mới nhất lên HTTPS 7190 (website PID 22568, ISUP Worker 10644 giữ nguyên):

- Thanh mobile có đúng thứ tự Trang chủ, Công việc, Lịch, Chấm công, Chức năng. Các lối tắt dùng route đã qua Sidebar V2, ưu tiên trang cá nhân và dùng trang quản lý khi phù hợp; mục không được phép truy cập hiển thị bất hoạt. Chức năng mở sidebar hiện có, có trạng thái active và aria-expanded. Desktop giữ nguyên.
- Bỏ mục Đề nghị thay đổi hồ sơ khỏi định nghĩa sidebar dùng chung; giữ endpoint, quyền, dữ liệu và các thao tác trong trang hồ sơ.
- Nhóm thông báo Work trước đây rơi vào nhãn mặc định Hệ thống; đã bổ sung nhãn Công việc và icon riêng, không gộp/xóa hay sửa dữ liệu thông báo.
- Thiết kế trường báo cáo dùng một partial card chung cho các editor. Hai cột desktop/một cột mobile, tên trường một hàng riêng, danh sách lựa chọn chỉ hiện đúng kiểu dữ liệu, cấu hình tổng hợp chỉ hiện khi chọn tổng hợp, trọng số hiện theo phương thức tính. Hướng dẫn/ràng buộc và ID kỹ thuật được thu gọn, nút thao tác có footer rõ ràng. Lưu thành biểu mẫu chuyển xuống phần thu gọn dưới trình thiết kế. Giữ các thuộc tính data-report-name, ID trường, dữ liệu ràng buộc và công thức cũ. Sửa header modal mobile để nút đóng nằm bên phải và giữ tab đang chọn trong vùng nhìn thấy.

Kiểm tra: 15 luồng thư viện và 31 luồng composer/navigation/notification trên trình duyệt đạt; 134 kiểm tra phân quyền, 1.836 kiểm tra Workspace offline đạt; build Release website 0 cảnh báo/0 lỗi. Sáu kiểm tra trình duyệt Production đạt, gồm năm nhãn mobile, mở Chức năng, sidebar không còn link đề nghị thay đổi hồ sơ và nhóm thông báo không trùng. Domain đăng nhập trả HTTP 200. Tài khoản Production kiểm tra không liên kết nhân viên nên phần sửa/nhập báo cáo được nghiệm thu trên database test đã cho phép, không tạo dữ liệu giả trên HRM_DB.

Bằng chứng: `mobile-report-http.txt`, `mobile-report-final.txt`, `mobile-report-authorization.txt`, `mobile-report-offline.txt`, `mobile-report-build.txt`, `mobile-report-production.json` trong `artifacts/work-acceptance`. Ảnh: `report-designer-clean-desktop.png`, `report-designer-clean-mobile.png`, `mobile-notifications-production.png`, `mobile-functions-production.png`. Không migration, commit hoặc push; giữ cấu hình Production hiện có.

## Sửa chọn nhóm vai trò khi tạo tài khoản — 06/12/2026

Đã mở select vai trò trên `AccountManagement/Create`, lấy danh sách nhóm đang hoạt động và lưu đúng vai trò được chọn thay vì ép Employee. SuperAdmin đã được V2 xác minh có thể chọn các nhóm thông thường; người chỉ có quyền tạo tài khoản vẫn chỉ gán Employee, không được dùng POST giả để tự cấp nhóm quản trị. Không hiển thị hoặc cho gán SuperAdmin qua luồng này. Kiểm tra trạng thái nhóm lại trong transaction tạo tài khoản, giữ scope Self và audit hiện có, nạp lại lựa chọn sau lỗi validation. Nếu nhóm Employee không còn hoạt động/tồn tại, hiển thị placeholder yêu cầu chọn nhóm, không tự chọn Admin hay kích hoạt lại nhóm.

13 kiểm tra SQL/HTTP trong database test được cho phép, 5 kiểm tra trình duyệt desktop/mobile và 134 kiểm tra Authorization V2 đều đạt. Đã publish riêng website lên HTTPS 7190; PID website mới 2920, ISUP Worker 10644 giữ nguyên. Ba kiểm tra trình duyệt Production xác nhận ô chọn hoạt động và chọn được nhóm thực tế của hệ thống; không tạo tài khoản hoặc đổi quyền trên Production để kiểm thử. Không có migration, commit hoặc push.

Bằng chứng tại `artifacts/work-acceptance/account-role-build.txt`, `account-role-http.txt`, `account-roles.json`, `account-role-browser.json`, `account-role-authorization.txt`, `account-role-publish.txt`, `account-role-production.json` và ảnh `account-role-production.png`. Chạy lại bộ test bằng `--account-roles-only` của WorkAcceptanceTests với kết nối database test cũ đã được cho phép.

## Publish Production ngày 06/12/2026

Theo yêu cầu “đẩy tất cả code mới lên sản phẩm publish”, đã publish toàn bộ mã website hiện có vào `%LOCALAPPDATA%\NhatTanHRM\Production` và khởi động tại `https://0.0.0.0:7190`. Domain `https://nhattannhahang.cameraddns.net:7190/Account/Login` và localhost đều trả 200. Tiến trình website cuối PID 10288; ISUP Worker PID 10644 giữ nguyên, tiếp tục nghe TCP 7660/7661.

- Build Release riêng dự án website: 0 lỗi/0 cảnh báo. Build solution ban đầu bị khóa assembly tại output ISUP Worker đang chạy; không dừng Worker, chuyển sang build/publish website.
- 134 kiểm tra Authorization V2 và 1.836 kiểm tra Workspace offline đạt. EF báo không có migration pending, migration cuối trong mã `20261205175606_AddWorkTemplateLibrary` đã áp sẵn; lượt publish này không chạy database update.
- 17 kiểm tra smoke Production đạt: đăng nhập bằng tài khoản có sẵn, các GET nghiệp vụ, biên nhân viên, CSRF đăng xuất và đăng xuất. Không gửi POST thay đổi nghiệp vụ hay quyền.
- 8 kiểm tra trình duyệt/asset Production đạt, gồm chọn/bỏ chọn nhóm quyền và tải composer, định dạng số, thư viện mẫu, AJAX. Thao tác nhóm chỉ thay DOM, reload xác nhận grants không thay đổi. Tài khoản SuperAdmin sẵn có không liên kết nhân viên nên không thay thế nghiệm thu tạo/sửa công việc trên Production; nghiệm thu nghiệp vụ trước đó dùng database test được cho phép.
- Giữ nguyên `appsettings.Production.json` và metadata tệp trong `PrivateUploads`, `wwwroot/uploads`, `App_Data`. Không sao lưu, commit hoặc push. Launcher `tools/Start-Website.ps1` hỗ trợ `-Urls` để khởi động đúng 7190.
- Phát hiện cấu hình Production thiếu contact cho BrowserPush. Đã bổ sung `WebPush__Subject` vào môi trường host từ email quản trị đã cấu hình sẵn; không đưa email hay bí mật vào tài liệu/Git. Restart và chạy lại smoke đạt; stderr rỗng và không có log mức fail tại kiểm tra cuối.

Bằng chứng: `artifacts/work-acceptance/publish-web-build.txt`, `publish-authorization.txt`, `publish-workspace.txt`, `publish-migrations.json`, `publish-output.txt`, `publish-smoke.txt`, `publish-browser.json`, `publish-permission-groups.png`. HTTP smoke bỏ kiểm chứng chứng chỉ để dùng cấu hình HTTPS hiện có; không xác nhận chứng chỉ được mọi máy khách tin cậy hay khả năng truy cập từ mạng ngoài.

Publish này phát hành mã hiện tại; các hạng mục dùng chung composer với editor mẫu/định kỳ chưa hoàn tất vẫn được ghi tại `WORK_RECURRING_HANDOFF.md`, không được xem là đã nghiệm thu chỉ vì đã publish.

## Kết quả mới nhất: định kỳ, thư viện mẫu và AJAX

Đã hoàn tất phạm vi bàn giao định kỳ, yêu cầu Quản lý mẫu A–E và rà soát các tương tác cần AJAX trong lượt tiếp tục này. Phần bên dưới mục này là lịch sử nghiệm thu trước đó; số liệu và migration tại mục mới nhất được ưu tiên.

Không cập nhật HRM_DB hoặc Production, không publish, commit, push, sao lưu hoặc tạo database mới. Chỉ cập nhật schema và dữ liệu tổng hợp của database test đã được cho phép: `HRM_AuthorizationV2Test_20261205_396bb67d`. Không khởi động Worker Production; kiểm thử bộ xử lý định kỳ bằng các lượt gọi runner trực tiếp, đồng hồ giả lập và DI/SQL của fixture test.

### Quản lý mẫu

- Menu mở một modal có hai tab Mẫu công việc / Biểu mẫu báo cáo. Có tìm kiếm, phạm vi cá nhân/không gian/toàn hệ thống, phân loại, trạng thái, tạo mới, chi tiết, sửa, nhân bản, sử dụng, lịch sử, chia sẻ, lưu trữ, khôi phục và xóa. Các bước thay nội dung trong cùng modal, lưu xong cập nhật danh sách bằng AJAX. Giữ đường truy cập mẫu cũ.
- Mẫu công việc có 5 tab; tạo độc lập, lưu cây hiện có hoặc nhân bản một phiên bản cố định. Lưu cây tối đa 100 việc/8 cấp, cấu hình tiến độ, checklist, mô tả, người phụ trách/theo dõi/phối hợp/nghiệm thu, trọng số, quyền hiển thị, quy trình, biểu mẫu và tài liệu. Người phụ trách hỗ trợ cố định, người dùng mẫu, kế thừa cha hoặc chọn lúc sử dụng; chọn nhân sự bằng tìm kiếm tên/mã trong phạm vi backend cho phép.
- Thời gian của mẫu là độ lệch tương đối, không lấy ngày tuyệt đối cũ làm mặc định. Khi dùng có thể đổi tên, đích/nhóm, thời điểm bắt đầu, chọn gốc hoặc nhánh, thay người và chọn phần sao chép; có xem trước số việc, thời hạn và tùy chỉnh cây. Có thể tạo ngay hoặc lưu cấu hình định kỳ độc lập. Nguồn tổng hợp bị mất do bỏ nhánh/biểu mẫu sẽ bị chặn.
- Bản sao luôn bắt đầu lại tiến độ, trạng thái, checklist và quy trình; không mang kết quả báo cáo, bình luận, nghiệm thu hoặc lịch sử thực hiện cũ. Tài liệu của công việc con giữ đúng hạng mục khi lưu từ cây, nhân bản, sử dụng và sinh kỳ; bỏ nhánh thì bỏ tài liệu tương ứng khỏi lần tạo đó. Các bản sử dụng có tệp vật lý riêng.
- Biểu mẫu báo cáo có 3 tab Thông tin chung / Thiết kế / Xem trước. Trường có thể mở/thu gọn, thêm, sửa, xóa, nhân bản, di chuyển bằng nút hoặc kéo thả; nhân bản tạo ID mới. ID ổn định tách khỏi mã chỉ tiêu chung; hỗ trợ tên, mô tả, hướng dẫn, đơn vị, mặc định, bắt buộc, min/max, độ dài, độ chính xác, lựa chọn và thứ tự.
- Hỗ trợ 13 kiểu: văn bản, nhiều dòng, số, tiền, phần trăm, ngày, ngày giờ, một lựa chọn, nhiều lựa chọn, có/không, email, URL và tệp. Kiểm tra kiểu và ràng buộc tại backend, dùng chung trình thiết kế và service báo cáo.
- Tổng hợp theo mã chỉ tiêu và kiểu/đơn vị tương thích; nguồn là con trực tiếp, lá nhiều cấp hoặc khóa nhánh được chọn. Có tổng, trung bình, lớn/nhỏ nhất, đếm và trung bình theo trọng số; điều kiện đã nộp hoặc hoàn thành/nghiệm thu, tùy chọn phải đủ nguồn. Thư viện chỉ giữ khóa trừu tượng; khi sử dụng mới ánh xạ ID của đúng cây thực tế. Không tổng hợp nguồn ngoài quyền xem, báo cáo cũ khác phiên bản hoặc dữ liệu không hợp lệ.
- Các quyền `PersonalWorkTasks.UseTemplates`, `ManageTemplates`, `ShareTemplates`, `ArchiveTemplates`, `RestoreTemplates`, `DeleteTemplates`, `PublishTemplates` được tách riêng và không có cấp mặc định mới. Sửa/chia sẻ/quản lý trạng thái vẫn cần sở hữu; không gian cần quyền quản lý tương ứng. Xuất bản hệ thống cần quyền riêng và phạm vi tài khoản toàn công ty. Có quyền sử dụng hoặc tạo bản sao không trao quyền sửa mẫu gốc. Đổi phạm vi tạo phiên bản mới, không mở quyền cho phiên bản riêng tư cũ.
- Snapshot độc lập ở mẫu công việc, công việc thật và lịch định kỳ; sửa mẫu không tự thay bản đã dùng. Có cập nhật chủ động với xem trước và RowVersion. Cập nhật cả cấu hình cây chỉ nhận cây chưa bắt đầu, cấu trúc tương thích, chưa có báo cáo/yêu cầu chờ; trường hợp không tương thích yêu cầu tạo bản sao. Cập nhật biểu mẫu kiểm tra ID/kiểu/đơn vị của báo cáo đã nộp. Cập nhật lịch chỉ thay định nghĩa cho kỳ sau, giữ con trỏ và các kỳ cũ. Lưu trữ/xóa thư viện không xóa lịch sử, công việc, báo cáo hoặc tệp đã dùng.

### Định kỳ và hiệu năng

Đã sửa lỗi dùng chung `StoredName` khi sao chép tài liệu mẫu sang nhiều kỳ, vốn vi phạm chỉ mục duy nhất của tệp công việc. Mỗi bản có tên riêng; rollback dọn các tệp mới. Đã kiểm thử upload hợp lệ, tải có phân quyền, bỏ tài liệu/biểu mẫu mà giữ bản cũ, rollback sau khi đã ghi cây, chạy bù All/Latest/Skip, con trỏ và thông báo đến hạn không trùng.

Các action xem trước kết thúc transaction mà không lưu, tránh làm đổi RowVersion chỉ vì đã đọc checklist. Danh sách định kỳ đo được **22 lệnh đọc SQL**, gồm phân quyền và render. Form thao tác dùng các hàng đã lọc/kiểm quyền ở controller; endpoint POST vẫn kiểm lại chủ sở hữu, quyền, RowVersion, CSRF và transaction, tránh truy vấn lại theo từng nút của mỗi hàng.

### Rà soát AJAX

Đã bổ sung cập nhật riêng vùng kết quả cho 12 trang: ứng viên; đơn từ; giải trình cá nhân; duyệt giải trình; hộp thư duyệt; quản lý chấm công; thông báo; ca làm; ngày lễ; quản lý công việc; báo cáo công việc; lịch cá nhân. Lọc, phân trang, chuyển kỳ hoặc tab cùng trang giữ form và handler hiện có, có hủy yêu cầu cũ, giữ focus, phản hồi lỗi và hỗ trợ Back/Forward. AJAX nhận nội dung MVC không kèm layout; phân quyền backend giữ nguyên.

Thao tác đọc/ghim/xóa thông báo gửi POST kèm token và đúng giá trị nút; giữ trạng thái nhóm đang mở. Đã sửa trang loại hợp đồng nạp nhầm script. Danh sách nhân viên/tài khoản/hợp đồng đã có AJAX từ trước; danh mục lọc trên dữ liệu đã tải giữ cơ chế phía trình duyệt. Luồng đăng nhập, tải/xuất tệp và các biểu mẫu nghiệp vụ đầy đủ vẫn giữ cách điều hướng phù hợp.

### Bằng chứng nghiệm thu

| Nhóm | Kết quả | Bằng chứng trong `artifacts/work-acceptance/` |
|---|---:|---|
| Định kỳ SQL/HTTP | 54 đạt | `recurring-sql.json`, `recurring-http.txt` |
| Thư viện SQL/HTTP | 62 đạt | `library-sql.json`, `library-http.txt` |
| Trình duyệt định kỳ | 13 đạt | `recurring-browser.json` |
| Trình duyệt thư viện | 13 đạt | `library-browser.json` |
| Trình duyệt AJAX | 29 đạt | `ajax-browser.json`, `library-browser-http.txt` |
| Offline, không kết nối SQL | 1.836 đạt | `workspace-offline-final.txt` |

Build Release cuối: 0 cảnh báo, 0 lỗi (`build-release-final.txt`). EF báo model khớp migration, không có thay đổi model chưa tạo migration. Đã xem ảnh desktop/mobile; có ảnh thư viện, trình thiết kế và thông báo. Không phát hiện lỗi JavaScript trong các luồng trình duyệt trên. Log của những lần thử trước có thể còn lỗi chủ động/đã sửa; ưu tiên kết quả hoàn chỉnh mới nhất.

### Migration và sử dụng

Migration mới: `20261205175606_AddWorkTemplateLibrary`, thêm bốn bảng thư viện và bảy quyền không cấp mặc định; không tự cấp role/user hoặc sửa dữ liệu nghiệp vụ cũ. Script: `artifacts/work-acceptance/library-migration.sql`. Đã áp UpOperations vào đúng database test hiện có, vốn dựng schema bằng EnsureCreated; không tạo hoặc khôi phục database.

Lần kiểm HRM_DB chỉ đọc ghi nhận **71 migration đã áp**, cuối `AddStandaloneRecurringWork`; còn pending `AddWorkTemplateLibrary`. Phiên này không áp migration vào HRM_DB. Cần thực hiện migration và publish theo quy trình phát triển/phát hành thông thường khi được yêu cầu; không dùng công cụ activation/cleanup cũ. Sau triển khai, quản trị viên cấp các quyền thư viện cần thiết qua giao diện phân quyền hiện có.

Phạm vi nghiệm thu này không tự kết luận các hạng mục module rộng trong bàn giao cũ như giao việc hàng loạt, tracking thời gian hay thống kê phòng ban/chi nhánh đã hoàn thành.

---

## Lịch sử nghiệm thu ngày 05/12/2026

Phạm vi: SQL Server test độc lập theo yêu cầu mới của người dùng; không cập nhật HRM_DB, không triển khai, commit hoặc push. Database test: `HRM_AuthorizationV2Test_20261205_bf2120de`, dữ liệu tổng hợp, schema theo model hiện tại. Database dựng dở từ lần thử migration lịch sử đã được kiểm tra không có tài khoản/nhân viên và xóa riêng; không chạy lại công cụ activation/cleanup cũ.

## SQL, HTTP và phân quyền

125 kiểm tra đạt, dùng đăng nhập Identity thật, MVC/Authorization V2/CSRF/RowVersion và transaction SQL Server thật:

- Chủ sở hữu, quản lý, nhân viên hạn chế và người ngoài không gian.
- Manual, Checklist, ChildrenAverage, WeightedChildren; hạng mục rỗng bằng 0; không trộn checklist với công việc con, chặn ghi phần trăm trực tiếp khi tự động.
- Cây 5 cấp: cập nhật lá lưu đúng 50% rồi 100% qua toàn bộ tổ tiên.
- 100% vẫn cần hoàn thành rõ ràng hoặc gửi nghiệm thu và người nghiệm thu xác nhận.
- Chuyển checklist: lỗi validation giữ nguồn, thành công mới lưu trữ nguồn; gửi lại cùng RequestId trả cùng ID; hai request đồng thời cùng key tạo một công việc; khác key trên cùng nguồn chỉ một thành công, một 409.
- Lỗi SQL tại audit sau khi đã ghi công việc con: rollback không để sót công việc con/audit, giữ checklist và RowVersion; retry thành công.
- Công việc riêng tư không lộ tiêu đề, chi tiết, số lượng hoặc tiến độ nhóm cho chủ sở hữu/quản lý không thuộc đối tượng được xem. Nhân viên được giao nhìn đúng phạm vi của mình. Công việc con riêng tư không được tạo dưới cha tổng hợp có phạm vi xem rộng hơn.

Không phát hiện lỗi nghiệp vụ cần sửa qua các kiểm tra trên. Lỗi 51991 trong log là lỗi cố ý để thử rollback.

## Các chỉnh sửa giao diện bổ sung theo yêu cầu

- Bỏ Xem thêm, dòng Không gian cá nhân/Báo cáo và nút ghim; phục hồi tab thư mục Cá nhân/biểu tượng nhóm của không gian, giữ kéo thả sắp xếp.
- Ẩn bộ lọc nâng cao; bỏ Lọc/Xóa lọc; các trường dùng `change` để lọc AJAX.
- Thêm Đang vướng mắc, Tạm dừng, Đã hủy đúng thứ tự; cùng truy vấn đếm có phân quyền, không thêm truy vấn theo từng dòng.
- Ô trạng thái đang chọn có nền đỏ nhạt/viền đỏ; bấm ô giữ các bộ lọc hiện tại, đặt lại trang 1; Tổng gửi trạng thái rỗng rõ ràng để không khôi phục bộ lọc trạng thái đã lưu.
- Sửa bộ đếm bị thay đổi khi chọn trạng thái: tính thống kê trước điều kiện trạng thái; đếm số bản ghi khớp trạng thái trong cùng truy vấn SQL để danh sách/phân trang vẫn đúng, không thêm truy vấn. Tổng và các ô thống kê giữ nguyên khi chuyển ô trạng thái, trong phạm vi quyền và bộ lọc khác hiện tại.
- Tạo/sửa nhóm cá nhân qua AJAX; tự lưu khi thay đổi, cập nhật RowVersion và xếp hàng thay đổi trong lúc request đang chạy. Bỏ nút Lưu.
- Sửa lỗi phát hiện khi thử trình duyệt: thay toàn bộ vùng danh sách làm mất form nhóm đang chỉnh và hàng đợi tự lưu. Giữ lại form nhóm khi thay partial; cập nhật cây nhóm từ dữ liệu máy chủ. Không chặn submit của nhóm chung.

File ứng dụng chỉnh thêm trong lượt này: `Views/MyWork/Index.cshtml`, `wwwroot/css/work-management.css`, `wwwroot/js/work-management.js`, `Controllers/MyWorkController.cs`, `Models/ViewModels/WorkManagementViewModels.cs`, `Services/WorkTaskListQuery.cs`. Bộ SQL test ở `tests/NhatTanHRM.Tests/WorkAcceptance`; `BusinessHost.cs` dùng lại được mở thêm tùy chọn đăng ký dịch vụ test.

## Migration và sử dụng phiên bản mới

HRM_DB có 69 migration đã áp, cuối `20261205160000_OptimizeAttendanceReadIndex`; pending rỗng, `HasPendingModelChanges=false`. **Không cần chạy Update-Database cho thay đổi này.** Không sửa migration đã áp.

Build Release solution: thành công, 0 warning, 0 error. Bằng chứng trong `artifacts/work-acceptance/build-release.txt`. 28 kiểm tra trình duyệt tập trung các luồng vừa chỉnh bằng Edge/Playwright đã đạt, dùng host SQL/Identity nói trên; gồm bộ đếm Tổng giữ nguyên khi chọn ô trạng thái, nền ô đang chọn, tự lưu nhóm hai lần liên tiếp và đổi trạng thái dòng. Không có lỗi JavaScript; mobile 390px không tràn ngang trang. Kết quả cuối và ảnh tại `browser-final.json`, `final-desktop.png`, `final-mobile.png`. Không chạy lại toàn bộ suite giao diện cũ.

Sau khi dừng đúng website/F5 (giữ ISUP Worker), có thể cập nhật bằng quy trình publish hiện có:

```powershell
dotnet publish src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release -o "$env:LOCALAPPDATA/NhatTanHRM/Production"
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Start-Website.ps1
```

Chưa chạy hai lệnh triển khai này. Test database dựng từ schema model, không kiểm lại toàn bộ chuỗi migration lịch sử trên database trống; không thay thế smoke cấu hình/mạng sau publish. TTFB của phiên F5 người dùng chưa được đo lại trong đợt nghiệm thu này.
