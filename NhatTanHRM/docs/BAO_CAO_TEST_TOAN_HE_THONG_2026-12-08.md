# Kiểm thử toàn hệ thống NhatTanHRM — 08/12/2026

## Phạm vi và cách đọc kết quả

Lượt này mở rộng kiểm tra sang toàn bộ **16 nhóm phân hệ server**, thay cho việc tập trung vào các chức năng mới. MVC discovery tìm được **48 controller**. Theo yêu cầu bổ sung của người dùng, loại trừ kết nối, lệnh, thu nhận dữ liệu và đồng bộ với máy chấm công đang offline. Không khởi động/sửa ISUP Worker.

Tiến độ thực hiện kế hoạch kiểm tra server được liệt kê trong lượt này: **100%**; **16/16 nhóm phân hệ server** đã có kiểm tra. Đây không phải code coverage, tỷ lệ mọi chức năng không có lỗi hay xác nhận mọi luồng ghi SQL đã nghiệm thu. Các trường hợp provider-limited và luồng ghi SQL chưa kiểm vẫn được giữ nguyên ở phần giới hạn, không đánh dấu đạt. Không tiếp tục dùng mốc 95% ở báo cáo trước làm tỷ lệ nghiệm thu toàn hệ thống.

Ba mức bằng chứng được tách rõ:

- **HTTP/RAM:** controller, Razor, model binding, validation MVC, cookie Identity, kiểm security stamp, CSRF và Authorization V2 thật; EF InMemory và dữ liệu tổng hợp. Có kiểm việc bản ghi/audit thực sự thay đổi hoặc không thay đổi trong RAM, không chỉ kiểm mã HTTP. Không chứng minh FK, transaction rollback, khóa SQL hoặc race.
- **HTTP/SQL chỉ đọc:** dùng HRM_DB và hai tài khoản hoạt động hiện có; cookie chỉ tồn tại trong test host localhost. Có interceptor chặn SQL ghi và không gọi đăng nhập bằng mật khẩu thật. Không thay quyền, scope hoặc người duyệt. Các trang nhân viên được truy vấn với đúng nhân viên của tài khoản, không chỉ kiểm việc SuperAdmin không liên kết bị từ chối.
- **Trình duyệt:** Edge headless desktop/mobile. Các script live dùng web Development; script RAM dùng Razor/JS liên kết từ nguồn và phản hồi mô phỏng cho thao tác lưu. Các POST thành công trên fixture không phải bằng chứng đã lưu SQL.

## Ma trận phân hệ

| Phân hệ | Đã kiểm trong lượt mở rộng | Giới hạn còn lại |
| --- | --- | --- |
| 1. Identity, tài khoản, phân quyền | Cookie đăng nhập/đăng xuất thật; tài khoản ngừng hoạt động; CSRF; chặn ẩn danh; quản trị theo vai trò/scope; tạo tài khoản liên kết, kiểm đúng một role và Self scope; mật khẩu băm; trùng tên, mật khẩu yếu, bảo vệ SuperAdmin; đổi/quên mật khẩu và OTP giả; giao diện reset mật khẩu và ma trận quyền | Không reset/đổi mật khẩu thật hoặc thay grants trong HRM_DB |
| 2. Chi nhánh, phòng ban, chức vụ, loại hợp đồng | Trang danh sách/form/modal/filter thật; tạo phòng ban/chức vụ/loại hợp đồng trong RAM; tên bắt buộc, không lưu dữ liệu lỗi; không xóa phòng ban đang được dùng; truy cập khác nhánh bị chặn | Tạo chi nhánh dùng SQL applock, chưa nghiệm thu ghi/đồng thời SQL |
| 3. Nhân viên, học vấn, thân nhân, tài liệu, bảo hiểm | Danh sách, lọc, phân trang, chi tiết/form thật; tạo hồ sơ và audit RAM; số điện thoại sai; FK danh mục không tồn tại hoặc ngừng hoạt động; sửa giữ danh mục cũ ngừng hoạt động; tạo học vấn và chặn ngày đảo; validation thân nhân; các bộ quy tắc upload/quyền xem và modal hiện có | Không tạo nhân viên, tải tài liệu thật hoặc thử xóa hồ sơ trên HRM_DB; chưa có E2E ghi toàn bộ danh sách con trên SQL |
| 4. Hồ sơ cá nhân, yêu cầu sửa hồ sơ | Trang hồ sơ, form đề nghị, danh sách/chi tiết yêu cầu với cookie nhân viên; không đọc yêu cầu của người khác; ánh xạ/quyền xét duyệt trong bộ hồi quy | Chưa gửi/duyệt thay đổi hồ sơ thật qua hai người trên SQL |
| 5. Hợp đồng lao động | Danh sách/chi tiết/cá nhân/form/modal/filter/xuất hiện có; tạo hợp đồng RAM, lương âm bị chặn và không thêm bản ghi; giữ ranh giới sở hữu cá nhân | Chưa thử gia hạn/chấm dứt/hủy hợp đồng và đối chiếu tệp thật trong giao dịch SQL |
| 6. Tuyển dụng nội bộ/công khai | Tạo ứng viên theo chi nhánh trong RAM; form sai trả lại; feed/filter/modal; ẩn danh chỉ vào cổng công khai; CSRF; địa chỉ; nội dung upload giả bị chặn; biểu mẫu nhiều tab và học vấn desktop/mobile | Gửi thành công qua trình duyệt được chặn/mô phỏng, không tạo ứng viên thử trong HRM_DB |
| 7. Địa chỉ hành chính | Catalog/chuyển đổi/validation; truy vấn thiếu tham số; dữ liệu hỏng, thiếu ánh xạ, lookup đồng thời; form đổi địa chỉ và ranh giới truy cập | Không tự chuẩn hóa hoặc backfill địa chỉ thật |
| 8. Ca làm, mẫu lịch, xếp lịch, lịch cá nhân | Nghiệp vụ xếp lịch; trang SQL/form/modal; ngày, preview, quyền nhánh; lịch nháp/duyệt/công khai ở RAM; lịch cá nhân desktop/mobile và chi tiết công việc | Chưa công khai lịch thật hoặc thử xung đột hai phiên ghi SQL |
| 9. Chấm công và giải trình | Dữ liệu server có sẵn, truy vấn cá nhân/quản lý/giải trình; tính công và quy tắc ngày trong bộ hồi quy; đọc dữ liệu SQL theo đúng nhân viên | Không thử nhận dữ liệu từ máy; không ghi điều chỉnh/giải trình thật |
| 10. Duyệt/chốt công | Trang kỳ công/chi nhánh/modal; lọc AJAX không điều hướng; quy tắc khóa sửa, snapshot/quyền từ bộ nghiệp vụ | Chưa tính lại, duyệt, khóa/mở khóa hoặc đóng kỳ thật trên SQL |
| 11. Nghỉ phép, tăng ca, số dư, ngày lễ | Trang cá nhân/quản lý/loại/số dư/báo cáo; phân quyền và quy tắc trùng thời gian/duyệt/thông báo từ hồi quy; tạo ngày lễ trong RAM, ngày đảo không lưu | Chưa tạo/duyệt/hủy đơn thật, cập nhật số dư hoặc xác nhận tăng ca thật trên SQL |
| 12. Quy trình phê duyệt, hộp thư duyệt | Trang SQL, hàng chờ/đã xử lý, snapshot người duyệt và scope trong kiểm tra nghiệp vụ; biểu mẫu người duyệt chi nhánh | Chưa nghiệm thu ghi SQL nhiều cấp, reassignment và race cùng duyệt |
| 13. Công việc, Workspace, cộng tác, lịch, báo cáo | 1.877 kiểm tra nghiệp vụ; trang cá nhân/management/report SQL; form tạo/sửa/checklist/cây/lịch/privacy, giữ bản nháp khi lỗi; báo cáo, analytics, AJAX desktop/mobile | POST tạo công việc qua MVC có filter dùng SQL applock nên RAM không chạy được; chưa chạy lại bộ SQL acceptance ghi dữ liệu |
| 14. Tiền lương, mẫu/thành phần, thu chi, phiếu lương | Trang SQL; tính toán, workflow, lịch sử, Excel/PDF; tạo thành phần lương qua MVC/RAM; bảo vệ mã hệ thống; số tiền chính xác; import preview, bảng lương, chi tiết, công thức, xác nhận thủ công; lỗi tải lại bảng sau lưu lương | Không tính/chốt/công bố kỳ lương thật hoặc ghi thanh toán trong HRM_DB |
| 15. Thông báo, bản tin, Browser Push | Trang/cơ chế visibility theo quyền/đối tượng; empty state; thông báo đơn; giới hạn người nhận/tệp từ hồi quy; CSRF; Browser Push key chỉ ở artifact RAM riêng | Không gửi push/email thật hoặc công khai bài thử trên HRM_DB |
| 16. Tổng quan, dashboard điều hành, báo cáo quản lý | Trang và block/drilldown thật; đối chiếu KPI với SQL SELECT hiện tại; đổi nhánh AJAX, modal, mobile; trạng thái thiếu dữ liệu; số liệu công việc, nhân sự, lương, đơn và báo cáo | Cảnh báo thiết bị chỉ đọc metadata hiện có, không dùng làm kết quả kiểm tra kết nối thiết bị |

## Lỗi tìm được và sửa thêm trong lượt mở rộng

1. **Danh mục địa chỉ trả 500 khi thiếu `level`.** `AdministrativeAddress/Units` gọi `StartsWith` trên null. Đổi tham số thành nullable và chặn null/rỗng trước khi truy vấn; trả 400. Có HTTP regression trong lượt quét endpoint.
2. **Form nhân viên không kiểm tra FK danh mục gửi từ client.** Người có quyền toàn công ty gửi ID chi nhánh/phòng ban/chức vụ không tồn tại có thể đến bước lưu và lỗi FK trên SQL; RAM tái hiện việc bản ghi không hợp lệ vẫn được thêm. Bổ sung kiểm tra tồn tại/hoạt động cho tạo và sửa. Giữ lựa chọn cũ đã ngừng hoạt động khi sửa và hiển thị lại trong dropdown. Đã kiểm ba ID giả, ba lựa chọn ngừng hoạt động mới và sửa giữ nguyên ba lựa chọn cũ; không có bản ghi sai được lưu sau sửa.
3. **Mất phản hồi đã lưu lương khi tải lại bảng thất bại.** Sau save, editor đã được thay bằng nội dung chỉ xem, nên status/error bị ghi vào DOM đã tháo. Giữ thông báo đã lưu và hướng dẫn tải lại ngay trong modal còn hiển thị; không mở lại form để gửi trùng. Có regression browser với request tải lại bảng bị ngắt, desktop và mobile.
4. **Tạo thành phần lương qua form MVC bị chặn do RowVersion ngầm.** Hidden field rỗng được bind thành null, trong khi model dùng chuỗi không nullable. Test HTTP tái hiện trả form và không thêm thành phần. Dùng token nullable và kiểm có điều kiện khi Id khác 0; đồng bộ quy tắc với mẫu lương, giữ đối chiếu token tại service và thông báo tiếng Việt. Có kiểm MVC tạo/sửa/thiếu token và kiểm bản ghi RAM.

Ba lỗi đã sửa ở lượt trước vẫn được giữ: người nhận bản tin chưa có tài khoản; dispatcher sinh trắc chạy trong Development; validation RowVersion bản tin. Không sửa migration hoặc ISUP Worker.

Một số kiểm thử cũ cũng được cập nhật đúng hành vi hiện tại: thông báo rỗng hợp lệ; selector lịch dùng thẻ chi tiết; fixture component editor theo form hiện hành; fixture RAM có thư mục riêng mỗi lượt để không dùng nhầm key ephemeral cũ. KPI baseline cũ được làm mới bằng script SELECT độc lập hiện có trước khi so sánh; không coi chênh lệch dữ liệu theo thời gian là bug sản phẩm.

## Bằng chứng thực thi

Log và JSON nằm trong `artifacts/full-system-20261208/`:

| Nhóm | Kết quả cuối | Bằng chứng |
| --- | --- | --- |
| Build web Release | 0 lỗi, 0 cảnh báo | build.log |
| HTTP/RAM toàn controller và nghiệp vụ | 710 đạt, 0 lỗi, 2 provider-limited; gồm surface quản trị phân quyền | system-http.log, system-http-checks.json, mvc-inventory.json |
| HTTP/SQL chỉ đọc | 77 đạt, 13 từ chối do thiếu quyền/scope hiện có, 0 lỗi; 2 tài khoản thực | system-sql-read.log, system-sql-read-checks.json |
| Authorization V2/MVC/nghiệp vụ | 496 đạt | authorization-final.log |
| Xếp lịch | 83 đạt | Scheduling.log |
| Chấm công | 150 đạt | Attendance.log |
| Workspace | 1.877 đạt | Workspace.log |
| Tiền lương | 68 tính toán + 53 schema/workflow/quyền/lịch sử/Excel; PDF đạt | Payroll.log |
| Thông báo đơn | 34 đạt | WorkRequestNotification.log |
| Địa chỉ | 20.123 kiểm tra lookup/quy tắc/đồng thời, có lặp | AdministrativeAddress.log |
| Thân nhân | 18 đạt | EmployeeRelative.log |
| Startup | 7 đạt | F5Startup.log |
| Giao diện tài khoản, danh mục, bộ lọc, mật khẩu, lương thật | 74 đạt | live_account_ajax_checks.log |
| Modal biểu mẫu thật | 45 đạt | live_record_modal_checks.log |
| Bộ lọc chốt công thật | 25 đạt | live_closing_ajax_checks.log |
| Dashboard công việc/quyền thật | 32 đạt | live_work_analytics_checks.log |
| Dashboard điều hành thật, so SQL độc lập | 50 đạt | live_executive_dashboard.log |
| Tuyển dụng công khai | 28 đạt | browser_public_recruitment.log |
| Quên mật khẩu/OTP sai | 20 đạt | browser_password_recovery.log |
| Form công việc RAM | 38 đạt | browser_task_forms.log |
| Báo cáo RAM | 25 đạt | browser_work_reports.log |
| Dashboard công việc RAM | 23 đạt | browser_work_analytics.log |
| Lịch cá nhân RAM | 36 đạt | browser_schedule_tasks.log |
| AJAX dùng chung | 15 đạt | browser_ajax_lists.log |
| Giao diện lương RAM | 68 đạt | payroll-browser.log |
| Định dạng số tiền lương | 15 đạt | payroll-salary-format.log |
| EF model | Không thay đổi model so với migration cuối | model-status.log |

14 nhóm browser trên có tổng 494 assertion; không đồng nghĩa 494 chức năng khác nhau. Các số đếm giữa bộ .NET có thể trùng phạm vi hoặc kiểm lặp, không cộng làm số chức năng đã nghiệm thu. Bộ HTTP negative cho endpoint GET/POST chỉ chứng minh ranh giới xác thực/robustness; không được coi là đã chạy thành công mọi workflow.

77 PASS SQL có cả kiểm tra ranh giới truy cập hợp lệ; 13 kết quả `NOT_GRANTED` của lượt duyệt trang được tách riêng. Một phản hồi 302/403/404 đúng quyền không được dùng để khẳng định tài khoản đã mở và thao tác thành công trên trang nghiệp vụ đó. Kiểm tra chỉ đọc cũng không thay thế việc người dùng đăng nhập và hoàn tất workflow ghi SQL.

## Phần chưa được chứng minh

- Hai trường hợp HTTP/RAM phụ thuộc relational: trang chấm công cá nhân dùng truy vấn SQL; POST tạo công việc đi qua mutation filter có SQL applock. Trang chấm công cá nhân đã được kiểm thành công với SQL chỉ đọc; việc ghi công việc/concurrency không được coi là đã kiểm qua RAM.
- Không tạo database mới, không nạp dữ liệu giả vào HRM_DB. Vì vậy chưa chạy hai bộ SQL acceptance ghi dữ liệu, chưa chứng minh toàn bộ rollback, deadlock/race, RowVersion liên phiên và các luồng duyệt nhiều người khi ghi SQL. Đây là giới hạn của nghiệm thu, không được đánh dấu đạt bằng số lượng assertion lớn.
- Các tài khoản thật thiếu quyền không được tự cấp thêm quyền để lấy kết quả xanh; 13 kết quả `NOT_GRANTED` được báo riêng.
- Kết nối/thu nhận/đồng bộ thiết bị được **bỏ qua theo yêu cầu người dùng**, không tính là lỗi hay phần cần kết nối máy lại trong lượt này.
- Không publish Production, commit/push, backup hoặc áp migration. Development dùng localhost và không chạy worker nghiệp vụ Production.

Chạy lại HTTP/RAM: `dotnet run --project tests/NhatTanHRM.Tests -c Release -- --suite authorization --system-http-checks`.

Chỉ đọc SQL bằng test host có interceptor chặn ghi: cùng lệnh với `--system-sql-read-checks`. Đây là fixture Identity của test host, không phải đăng nhập bằng mật khẩu thật và không chạy Program/Worker của ứng dụng.

Trạng thái kết thúc: bản Release hiện tại chạy Development tại https://localhost:7191 và http://localhost:5058. Các host UI RAM 5076/5077 đã dừng sau kiểm tra. Mã và báo cáo chưa commit/push; không publish Production. `git diff --check`, Node syntax của payroll-setup.js và EF model/snapshot đều đạt.
