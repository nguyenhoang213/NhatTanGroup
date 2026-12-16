# Báo cáo kiểm thử hệ thống — 08/12/2026

## Phạm vi và tiến độ

Đọc hai bàn giao ngày 08/12, AGENTS.md, quy trình Development và Publish; bảo toàn toàn bộ thay đổi chưa commit. Kiểm tra website, các project test hiện có, giao diện RAM desktop/mobile và truy vấn chỉ đọc trên HRM_DB. Không chạy acceptance fixture SQL tạo/ghi dữ liệu thử, công cụ activation/cleanup/backfill cũ hoặc thao tác thiết bị thật.

Mốc **95%** đã báo ở lượt đầu không đủ cơ sở để đại diện cho nghiệm thu toàn hệ thống. Theo yêu cầu kiểm tra lại của người dùng, đã mở rộng sang các phân hệ cũ; xem [báo cáo kiểm thử toàn hệ thống](BAO_CAO_TEST_TOAN_HE_THONG_2026-12-08.md). Các kết quả dưới đây là bằng chứng của lượt đầu, không phải kết luận toàn hệ thống đã được nghiệm thu.

## Lỗi đã sửa

1. **Bản tin không công khai được khi toàn bộ người nhận chưa có tài khoản.** `NewsController.Publish` kiểm nhầm danh sách tài khoản nhận thông báo thay vì nhân viên nhận bài. Đổi sang yêu cầu có nhân viên nhận còn hoạt động; chỉ tạo thông báo cho tài khoản hoạt động như trước. Bổ sung kiểm tra nhân viên chưa có tài khoản, không tạo thông báo thừa và vẫn chặn tập người nhận đã ngừng hoạt động. Test đã tái hiện lỗi trước khi sửa.
2. **Bộ điều phối đồng bộ sinh trắc đăng ký chạy cả trong Development.** Giới hạn `BiometricBulkDispatcher` trong Program ở Production và database đã cập nhật, cùng điều kiện các worker nghiệp vụ khác. Không sửa ISUP Worker hoặc giao thức thiết bị.
3. **Validation RowVersion bản tin không phân biệt tạo mới và chỉnh sửa.** Hidden field rỗng được MVC bind thành null; chuỗi không nullable gây yêu cầu ngầm khi tạo. Chuyển RowVersion thành nullable và kiểm tra có điều kiện bằng IValidatableObject: chỉ bản đã tồn tại phải có token, thông báo tiếng Việt. Giữ đối chiếu RowVersion và transaction ở controller. Bổ sung kiểm tra bằng ObjectModelValidator thật của MVC.

Sửa thêm hai lỗi trong test: assertion Workspace đếm cố định 13 endpoint chốt công đã lỗi thời sau khi thêm khóa/mở khóa; fixture gọi trực tiếp MyWorkController thiếu UrlHelper sau khi thêm URL xuất Excel. Giữ kiểm tra discovery khớp đầy đủ controller và registry; kiểm thêm POST khóa/mở khóa. UrlHelper của probe chỉ phục vụ kiểm tra materialization, không được coi là kiểm thử routing HTTP.

## Kết quả

| Bộ kiểm tra | Kết quả | Bằng chứng dưới artifacts/system-review-20261208 |
| --- | --- | --- |
| Build Release cuối sau cả ba sửa lỗi | 0 lỗi, 0 cảnh báo | build-final.log |
| Authorization V2 và nghiệp vụ, validation MVC sau sửa | 490 đạt | AuthorizationV2-final.log |
| Xếp lịch | 83 đạt | Scheduling.log |
| Chấm công | 150 đạt | Attendance.log |
| Workspace | 1.877 đạt | Workspace-fixed.log |
| Tiền lương | 68 tính toán + 53 schema/workflow/quyền/lịch sử/Excel đạt; PDF tiếng Việt/nhiều trang đạt | Payroll.log |
| Khởi động F5 | 7 đạt | F5Startup.log |
| Thông báo đơn | 34 đạt | WorkRequestNotification.log |
| Địa chỉ hành chính | 20.123 kiểm tra, bao gồm lặp lookup/đồng thời; không phải 20.123 kịch bản người dùng riêng | AdministrativeAddress-fixed.log |
| Thân nhân | 18 đạt | EmployeeRelative-fixed.log |
| Sinh trắc | 321 đạt, chỉ buffer/fixture tổng hợp | Biometric.log |
| Lịch sử ISUP | 16 đạt, không chạy SDK/thiết bị | IsupHistory.log |
| Razor/Edge desktop 1366 và mobile 390 | 46 đạt; HTTP ghi nghiệp vụ được chặn trong fixture RAM | browser-feature-ui.log; ảnh/checks.json dưới artifacts/schedule-approval-news/ui |
| JavaScript | 70 tệp đạt Node --check | javascript.log rỗng: không có lỗi cú pháp |
| Smoke web Development | 19 đạt: đăng nhập/đăng xuất, trang quản trị, CSRF và ranh giới tài khoản không liên kết nhân viên | live-smoke.log |
| Smoke mở rộng web Development | 29 đạt: lịch, chốt công, bản tin, tuyển dụng, tiền lương, phân trang; hai trang cá nhân từ chối đúng tài khoản không liên kết | extended-smoke.log / .json |
| Validation bản tin qua HTTP trên bản cuối | Đạt: POST có CSRF, thiếu tiêu đề trả form lỗi đúng; RowVersion rỗng khi tạo không bị required; không lưu bản ghi | news-validation-http.log |
| Controller với HRM_DB chỉ đọc | 9 đạt | live-controllers.log |
| Đối chiếu truy vấn SQL/quyền thông báo/lịch/chấm công | 1.775 đạt | read-only-query-checks.log |
| Báo cáo và Excel với dữ liệu thực, chỉ đọc | 12 mẫu đạt | read-only-work-reports.log |
| Dashboard công việc với dữ liệu thực, chỉ đọc | 8 mẫu đạt | read-only-work-analytics.log |
| Dashboard nhân viên với dữ liệu thực, chỉ đọc | 1 mẫu đạt | read-only-dashboard-checks.log |
| EF model/snapshot | Không có thay đổi model chưa có migration | model-status.log |
| EF migration history | 89 migration trong nguồn được liệt kê, không có Pending; không áp migration | migrations.log |

Các số đếm giữa suite có thể trùng phạm vi và chứa kiểm tra lặp; không cộng thành số chức năng đã nghiệm thu. File log có hậu tố fixed là lần chạy sau khi sửa; các log trước sửa được giữ để đối chiếu. Một số lượt đầu bị sandbox chặn Event Log/Python/mã hóa SQL; chạy lại ngoài sandbox theo cơ chế phê duyệt đã đạt. NuGet audit không truy cập được api.nuget.org ở lượt restore sinh trắc, kể cả ngoài sandbox; đây không phải kết quả quét lỗ hổng thành công. Đã restore các project thiếu assets bằng cache cục bộ, không nâng package.

## Giới hạn và phần còn lại

- Chưa nghiệm thu transaction ghi SQL, rollback, race/deadlock và RowVersion giữa hai phiên trình duyệt thực. EF InMemory không chứng minh các đặc tính này.
- Chưa thực hiện chuỗi trưởng nhánh lưu nháp → gửi → người duyệt thực xác nhận → công khai, thông báo cho nhân viên trên HRM_DB; chưa thực hiện khóa/mở khóa công và công khai/tải tệp bản tin bằng các tài khoản thực tương ứng. Không tự chọn người duyệt hoặc cấp grants.
- Không chạy hai project SQL acceptance WorkAcceptanceTests/ApprovalWorkflowTests do yêu cầu database và fixture tổng hợp không phù hợp giới hạn hiện tại. Không vận hành máy chấm công, enroll/xóa/sync người thật để test.
- Smoke HTTP dùng tài khoản quản trị cục bộ không liên kết nhân viên; các phần cá nhân chỉ xác minh ranh giới từ chối. Các probe SQL có thiết lập scope theo tài khoản hiện có nhưng không thay thế đăng nhập/Razor/POST của nhân viên.
- Không publish Production, commit/push, backup, tạo database hoặc sửa migration đã áp. Không sửa/dừng ISUP Worker.

Tài liệu này ghi kết quả kiểm tra, không xác nhận toàn bộ hệ thống đã nghiệm thu ghi SQL hoặc triển khai Production.

Trạng thái khi kết thúc: bản Release cuối đang chạy Development tại https://localhost:7191 và http://localhost:5058 để người dùng kiểm tra tiếp. Fixture RAM 6063 đã dừng bằng chính session khởi chạy. Không dừng tiến trình web/Worker có sẵn của người dùng. `git diff --check` đạt; mã và báo cáo chưa commit/push.
