# Bàn giao phân hệ tiền lương — đang triển khai

## Tiếp tục giao diện modal — 07/12/2026

Mốc tiếp tục mới nhất nằm ở đầu `DEVELOPMENT_WORKFLOW.md`. Thiết lập lương sau lưu nay tải lại chi tiết chỉ đọc ngay trong modal hiện có; nút sửa dùng quyền đã có, đóng lúc đang lưu không tự mở lại. Bổ sung vùng refresh danh sách mẫu lương và liên kết Details; giữ phiên bản, decimal, công thức và quyền riêng View/Manage.

`tools/payroll-preview/browser_salary_format.py` đạt **15** kiểm tra RAM, gồm payload decimal chính xác và lưu→readonly→sửa. `live_record_modal_checks.py` kiểm GET form thành phần/mẫu lương thật; không có mẫu lương sẵn phù hợp để kiểm GET chi tiết trong lần này. Không gửi POST lương lên HRM_DB, không áp migration hoặc cập nhật Production. Các giới hạn SQL/concurrency/nghiệp vụ dưới đây vẫn còn hiệu lực.

## Bàn giao mới nhất, đợt modal chưa hoàn tất — 07/12/2026

Người dùng yêu cầu dừng và bàn giao vì còn4% hạn mức. Trạng thái tổng thể mới nhất và thứ tự tiếp tục nằm ở đầu [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), thay thế các mô tả localhost ở mốc cũ.

- Chốt công tự động lọc AJAX đã commit/push tại `adcc759`, có25 kiểm tra đọc localhost và48 kiểm tra trình duyệt RAM như tài liệu tổng thể. Không đổi công thức/phạm vi chốt công.
- Đợt **chưa commit** hiện tại đang chuyển tạo/sửa/chi tiết sang modal: PayrollTemplates thêm Details readonly, `PayrollSetupService.TemplateEditor` có chế độ readOnly vẫn kiểm View; PayrollComponents thêm MVC Edit/Details, `SaveComponent` trả id, API Save trả id, Index dùng liên kết vào modal chung thay editor cũ. Quyền View/Manage vẫn riêng; route/manifest được bổ sung.
- `payroll-setup.js` chuyển sang lifecycle `AppForms`, lưu mẫu trong modal chuyển về Details; `payroll-settlement.js` dùng refresh modal khi nằm trong fragment; ngoài fragment giữ luồng chuyên biệt hiện hành. **Chưa kiểm đủ save→Details cho mọi modal lương**; editor thiết lập lương hiện có vẫn có đường đóng rồi refresh grid, cần rà trước khi tuyên bố đáp ứng toàn bộ yêu cầu mới.
- Build Release mã mới nhất đạt0 lỗi/0 cảnh báo. Bộ334 kiểm tra offline là mốc trước một số chỉnh sửa cuối; chưa chạy lại hết sau sửa PayrollComponents. Chưa nghiệm thu ghi thiết lập/mẫu/thanh toán/duyệt hoặc cạnh tranh SQL. Không tạo dữ liệu lương thử, không áp migration mới, không cập nhật Production.
- Localhost PID9684 còn chạy Debug cũ một phần, chưa có đủ mã mới. Release mới nằm trong `artifacts/calendar-build`; chỉ restart Development sau khi kiểm đúng process/cổng. Production và Worker không thay đổi.
- Các chức năng tiền lương còn thiếu và giới hạn dữ liệu/kiểm thử ghi ở các mục dưới **vẫn còn hiệu lực**, gồm scope phòng ban/bản thân, tùy chỉnh cột đầy đủ, sửa ô trực tiếp/bulk/sao chép kỳ trước/báo cáo biến động chuyên biệt và chính sách phân bổ/nguồn dữ liệu chưa đủ. Không coi đổi modal hoặc test UI là nghiệm thu toàn phân hệ.

## Bộ lọc AJAX và cột Chốt công — 07/12/2026

- Thiết lập lương, tổng quan/báo cáo/thanh toán lương và chọn kỳ bảng lương sử dụng cơ chế AJAX dùng chung, giữ URL và bộ lọc khi thao tác Back. Giữ các modal chi tiết/nhập Excel và file đã chọn; không gán lại giá trị file input khi thay danh sách. Tìm nhân viên/lọc lỗi bảng lương cũng gửi GET AJAX, tiếp tục chỉ ẩn dòng; tổng tiền và thao tác toàn chi nhánh giữ ngữ nghĩa hiện hành. Chuyển bộ lọc khi đang sửa số tiền chưa lưu có xác nhận để tránh mất bản nhập.
- Chốt công bỏ tùy chọn Hiện cột tổng hợp và các cột tổng hợp phụ; vẫn giữ Tổng công, dữ liệu ngày, chi tiết và Excel. Không sửa tính công hoặc tiền lương.
- Đây là thay đổi giao diện/GET; không dùng các kiểm tra này để nghiệm thu lưu lương, duyệt, thanh toán hoặc cạnh tranh ghi SQL. Các chức năng còn thiếu và giới hạn nghiệm thu bên dưới vẫn còn hiệu lực. Migration danh mục quyền mật khẩu được áp theo xác nhận riêng của người dùng, không phải migration tiền lương; không publish Production.

## Tiếp tục và sửa lỗi lọc thanh toán — 07/12/2026

Người dùng đã yêu cầu chạy tiếp. Trạng thái dừng bên dưới là lịch sử; bản localhost mới nhất và thứ tự tiếp tục ở đầu [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md). Không cập nhật Production, không áp thêm migration hoặc tạo dữ liệu lương thử trong HRM_DB.

- Phát hiện `PaymentPage` chỉ kiểm `branchId` thuộc quyền nhưng chưa đưa vào WHERE, nên chọn một chi nhánh vẫn có thể lấy các chi nhánh khác mà tài khoản cũng được cấp. Đã tách `PayrollBatchQueries.PaymentResults` để đồng thời giao phạm vi được phép, chi nhánh yêu cầu, tháng và phiên bản chính thức đã chốt. Danh sách và xuất Excel đối soát dùng cùng kết quả; form đổi kỳ giữ lại chi nhánh đã chọn.
- Gom giao dịch bằng lookup nhân viên/kỳ, giữ cả giao dịch cũ qua các phiên bản để đối soát; không thay quy tắc cộng tiền hoặc ghi/xóa giao dịch.
- Bảng lương giải thích rõ số nhân viên/tổng tiền là toàn dữ liệu của các chi nhánh được chọn, tổng tiền chỉ cộng dòng không có lỗi. Tìm kiếm/lọc lỗi chỉ ẩn dòng; thao tác vẫn áp dụng cho toàn bảng lương chi nhánh.
- Build Release đạt 0 lỗi/0 cảnh báo. 68 kiểm tra lõi, **53** kiểm tra schema/workflow/quyền/lịch sử/Excel và sinh PDF fixture đạt; 5 kiểm tra mới xác nhận lọc chi nhánh, giao quyền, kỳ, phiên bản và SQL translation. Log: `artifacts/work-ui/payroll-resume-build.log`, `payroll-resume-tests.log`.
- Đã chạy lại 50 kiểm tra đọc trên MVC/SQL localhost sau bản sửa. Không nghiệm thu luồng ghi/tạo bảng lương, concurrency SQL, duyệt hai cấp hoặc thanh toán từ kết quả đọc/fixture. Chưa có số đo đủ để kết luận hoàn tất tối ưu projection thanh toán/phiếu lương/báo cáo.

Chức năng còn thiếu vẫn gồm: phạm vi phòng ban/bản thân cho bảng lương quản trị; kéo thả/độ rộng cột/chạy thử toàn mẫu; sửa ô thiết lập trực tiếp; bulk thiết lập lần đầu; sao chép chủ động giá trị kỳ trước; báo cáo biến động/lịch sử tăng lương chuyên biệt. Chính sách phân bổ giữa tháng/nhiều chi nhánh và dữ liệu nguồn OT/giờ làm/nghỉ không lương vẫn chưa đủ; giữ chặn trường hợp chưa có chính sách, không mặc định thiếu bằng 0. **Chưa nghiệm thu toàn bộ phân hệ.**

## Dừng và bàn giao toàn bộ công việc 07/12/2026

Người dùng đã yêu cầu dừng công việc và bàn giao tất cả phần đang dở. Trạng thái điều phối mới nhất, bản chạy localhost, sửa đổi Quản lý công việc/admin/phân quyền chưa hoàn thiện và thứ tự tiếp tục được ghi ở đầu [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md). Phân hệ tiền lương vẫn chưa nghiệm thu toàn bộ; không suy ra hoàn thành từ việc đã áp bốn migration hoặc các số lượng test PASS bên dưới.

Đã SELECT xác nhận HRM_DB có đủ bốn migration tiền lương, cùng hai migration công việc mới `20261207033724_AddWorkTaskCancellationRequests` và `20261207043313_AddWorkManagementDashboardPreference`. Không tiếp tục áp dụng/sửa schema hoặc triển khai Production chỉ dựa trên tài liệu này. Các câu “chưa áp migration” trong phần ghi chép cũ dưới đây là lịch sử.

## Cập nhật áp dụng migration và giao diện 07/12/2026

Theo yêu cầu trực tiếp của người dùng, đã áp thành công cả bốn migration tiền lương lên **HRM_DB**, kết thúc ở `20261206172629_AddPayrollImportAndRounding`. Đã kiểm lại danh sách EF: không còn migration pending. Không tạo database, không sao lưu, không seed/cấp grant, không thêm dữ liệu lương mẫu và không thay ISUP Worker. Các mô tả “chưa áp migration” bên dưới là lịch sử trước yêu cầu này.

Đã khởi động lại website **Development** bằng binary mới trên `https://localhost:7191` / `http://localhost:5058`; không publish Production trong đợt này. Sidebar hiển thị đủ bảy mục Quản lý tiền lương theo quyền hiện có. Phiếu lương cá nhân chỉ khả dụng cho tài khoản liên kết nhân viên có quyền tương ứng.

Build Debug cuối đợt đạt 0 lỗi/0 cảnh báo. Sau khởi động lại, `tools/Check-Website.py http://localhost:5058` đạt kiểm tra đăng nhập/đăng xuất, CSRF và các trang nhân viên/danh mục/hợp đồng/tài khoản/phân quyền/hộp duyệt hiện có; quyền truy cập Workspace của tài khoản không liên kết nhân viên vẫn bị chặn đúng.

Kiểm tra trên ứng dụng MVC/SQL thật bằng Edge: 50 kiểm tra đọc đạt, gồm bảy trang tiền lương, trang thiết kế mẫu, menu, cache no-store, tải modal thiết lập lương từ SQL, desktop/mobile, không có lỗi JavaScript, CSRF chặn POST không token, khách chưa đăng nhập bị chuyển về Login và tài khoản không liên kết nhân viên không được giả danh xem phiếu lương. Script `tools/payroll-preview/live_checks.py`; ảnh và kết quả tại `artifacts/payroll-live`. Chưa tạo bảng lương hoặc giao dịch thật để nghiệm thu luồng ghi/duyệt/thanh toán; các kiểm tra này chưa chứng minh toàn bộ phân hệ đã hoàn tất. Cần cấp quyền cho người dùng nghiệp vụ bằng màn hình Phân quyền hiện có, không ngầm cấp từ quyền hồ sơ nhân viên.

## Cập nhật tiếp nối 07/12/2026

Phần dưới mục cập nhật này lưu kết quả đợt thiết lập ban đầu; các nhận định “chưa có bảng lương/workflow/phiếu lương/thanh toán/báo cáo” ở phần cũ đã được thay thế bằng tình trạng sau. Phân hệ vẫn **chưa nghiệm thu toàn bộ**, chưa áp migration và chưa kiểm chứng các luồng ghi SQL thực tế trên HRM_DB.

- Đã bổ sung PayrollBatchService, các phần Workflow/Settlement/Inquiries/Excel, PayrollReportingService và PayrollPayslipPdf. Bảng lương dùng snapshot Chốt công chính thức, kiểm phiên bản nguồn, giữ dữ liệu thủ công khi tính lại, snapshot khi gửi duyệt và tạo phiên bản nháp mới khi trả lại/thu hồi/mở lại.
- Đã tích hợp loại yêu cầu Payroll vào ApprovalWorkflowService/ApprovalInstance hiện có. Riêng payroll bắt buộc hai cấp có người duyệt độc lập, không bỏ qua cấp 1 hoặc tự duyệt cho người gửi. Không thay chính sách bỏ qua cấp của đơn từ khác.
- Đã có phát hành riêng, phiếu lương theo chủ sở hữu, xác nhận nhận phiếu, yêu cầu/giải đáp giải trình, PDF tiếng Việt, thông báo chung không chứa tiền. Sổ thanh toán giữ giao dịch cũ, hỗ trợ nhiều lần, trạng thái lỗi/đối soát, chứng từ private và xuất danh sách; không chuyển tiền thật.
- Đã có tổng quan/báo cáo theo phiên bản chính thức, phạm vi quyền và xuất Excel; không cộng nhiều phiên bản. Excel bảng lương chỉ cập nhật thành phần thủ công qua xem trước/xác nhận, token gắn người dùng/thời hạn/phiên bản và tái kiểm tra quyền khi ghi.
- Entity mới ngoài thiết lập: PayrollBatch, PayrollBatchVersion, PayrollEmployeeResult, PayrollEmployeeValue, PayrollManualInput, PayrollPayslip, PayrollPayment, PayrollPayslipInquiry. Không tạo bảng riêng theo loại phụ cấp/thưởng.
- Migration chưa áp: 20261206160445_AddPayrollSetup; 20261206164444_AddPayrollBatches; 20261206171510_AddPayrollSettlement; 20261206172629_AddPayrollImportAndRounding. Không sửa migration lịch sử đã áp, không cấp grant tự động. Quy tắc làm tròn tổng hợp có trong phiên bản mẫu (0–12 chữ số).
- Controller bổ sung: Payroll (Index/Detail/Inquiries/Export và các POST nghiệp vụ/import); MyPayslips (Index/Detail/Pdf/Acknowledge/Inquiry); PayrollPayments (Index/Receipt/Export/Record/Attach); PayrollOverview (Index); PayrollReports (Index/Export). Endpoint registry/manifest/resolver V2 đã khai báo, POST có CSRF, dữ liệu lương no-store. Danh mục quyền nguồn chính xác tại PermissionCatalogV2; không có quyền nhân sự nào ngầm cấp quyền tiền lương.
- Đủ bảy mục menu quản trị và mục cá nhân Phiếu lương của tôi. View/script tương ứng nằm trong Views/Payroll*, Views/MyPayslips và wwwroot/js/payroll-{batch,settlement,setup}.js; cấu hình EF trong ApplicationDbContext.Payroll*.cs, DTO trong Models/ViewModels/Payroll*.cs.

### Kết quả kiểm tra mới và giới hạn

Build Debug đạt 0 lỗi/0 cảnh báo ngày 07/12. Bộ offline đạt 68 kiểm tra lõi và 48 kiểm tra schema/workflow/quyền/lịch sử/Excel; sinh PDF mẫu một trang và sáu trang thành công. Đã render/kiểm ảnh PDF mẫu và trang cuối: tiếng Việt, tiền, phân trang và tổng thực lĩnh mẫu A 10.485.385 hiển thị đúng. Artifact: artifacts/payroll-pdf. PDF dùng PDFsharp **6.2.4** (MIT theo https://www.nuget.org/packages/PDFsharp/6.2.4); không tự nâng phiên bản. Font cấu hình Payroll:PdfFontPath/PdfBoldFontPath hoặc Arial trên Windows. Không lưu tiền lương vào cache công khai.

Preview RAM trước đó đạt 66 kiểm tra desktop/mobile cho thiết lập và bảng lương, gồm sửa ô thủ công, modal giữ tab và xác nhận gửi duyệt. Chưa kiểm giao diện các màn hình thanh toán/báo cáo/phiếu lương mới hoặc import bảng lương mới. Preview không chứng minh lưu SQL, quyền HTTP thực tế, CSRF hay race giữa hai người duyệt. Microbenchmark mới 1.000 phép tính thuần khoảng 25,12 ms; chưa đo SQL/HTTP. Các con số này không phải bằng chứng nghiệm thu toàn bộ.

Còn thiếu: nghiệm thu luồng thật sau cập nhật schema được cho phép; phạm vi phòng ban/bản thân cho bảng lương quản trị (hiện yêu cầu phạm vi cả chi nhánh); kiểm tối ưu projection thanh toán/phiếu lương và truy vấn báo cáo; kéo thả/độ rộng cột/chạy thử toàn mẫu; sửa ô thiết lập lương trực tiếp; bulk lần đầu; sao chép chủ động giá trị kỳ trước; báo cáo biến động/lịch sử tăng lương chuyên biệt. Tổng nhánh trên bảng hiện theo toàn nhánh kể cả lọc dòng cục bộ, cần làm rõ giao diện hoặc tính theo phạm vi lọc. Không báo hoàn thành khi còn các mục này.

Chưa có chính sách phân bổ công yêu cầu giữa tháng và phân bổ nhiều chi nhánh nên chặn các trường hợp này. Chưa có dữ liệu Chốt công đáng tin cho giờ làm việc, nghỉ không lương, phân loại OT ngày thường/nghỉ/lễ và OT đêm; không mặc định thiếu bằng 0. Không tự cập nhật HRM_DB, không chạy host Production, không commit/push.

Yêu cầu bổ sung **Công việc hôm nay** trong **Lịch của tôi** đã triển khai ngày 07/12/2026, dùng WorkWorkspaceAccess và quyền công việc hiện có, không đổi schema. Danh sách đi theo ngày chọn trên lịch; chi tiết tại docs/DEVELOPMENT_WORKFLOW.md.

## Ghi chép đợt triển khai thiết lập ban đầu

Cập nhật 06/12/2026. **Chưa hoàn thành toàn bộ phân hệ, chưa đủ điều kiện nghiệm thu hoặc triển khai Production.** Đã có lõi tính toán và phần thiết lập lương/mẫu/thành phần với MVC, quyền V2, lưu trữ EF và Excel. Migration mới chỉ tạo trong mã nguồn; chưa áp lên HRM_DB. Chưa chạy luồng ghi SQL thực tế. Không commit/push, không sửa ISUP Worker/HTTP Push hoặc dữ liệu công.

## 1. Kiến trúc và thành phần tái sử dụng

Ứng dụng giữ ASP.NET Core MVC/Identity, EF Core SQL Server .NET 10 và HRM_DB hiện có. Controller chỉ nhận/kiểm đầu vào; PayrollSetupService xử lý quyền, version, transaction, Excel và audit. PayrollCalculationService cùng PayrollFormulaEngine xử lý tính toán thuần decimal tại backend. JavaScript chỉ xử lý bảng, modal và xem trước đơn giá; không dùng kết quả JavaScript để ghi kết quả tính lương.

- Employee dùng EmployeeID/EmployeeCode, BranchID/DepartmentID/PositionID tùy chọn. EmployeeProfile không được thêm cột phụ cấp. Không loại nhân viên theo trạng thái tài khoản.
- Branch có SortOrder; Department/Position là danh mục có sẵn. Bộ lọc lấy tên tổ chức trong phạm vi quyền trước phân trang, không chỉ lấy tùy chọn từ trang hiện tại.
- EmployeeContract.BasicSalary vẫn là lương thỏa thuận trên hợp đồng; không tự đồng bộ sang lương tháng. Hợp đồng có ngày bắt đầu/kết thúc/chấm dứt và file private.
- WorkSchedule/WorkShift, PersonalAttendanceReport/Calculator và WorkRequest/AttendanceExplanationFinalApprovalService được kiểm kê để tích hợp; payroll không ghép lượt chấm công hoặc tính ca lại.
- Authorization V2: dùng PermissionCatalogV2, registry/resolver, engine, scope, query filter, sidebar và Tag Helpers hiện hành. Quyền nhân viên không cấp quyền lương.
- ApprovalWorkflowService/ApprovalInstance/Step/Approver/ActionLog đã có. Chưa tích hợp loại yêu cầu bảng lương. Workflow hiện có thể bỏ qua cấp 1 khi người gửi thuộc cấp 1 hoặc không có người duyệt; payroll cần chính sách riêng bắt buộc hai cấp và không tự duyệt, không đổi chính sách đơn từ khác.
- Notification đã có category Payroll, chưa có target phiếu/bảng lương. Chưa gửi thông báo payroll.
- AuditLogs hiện có được dùng cho các thao tác thiết lập. Các luồng đọc audit hiện hành tìm theo entity riêng của lịch/Chốt công, chưa thấy luồng đọc toàn bộ audit nhân viên công khai. Không thêm endpoint audit lương chung.
- ClosedXML đã có, không thêm thư viện xử lý Excel. File import chỉ xử lý trong RAM. WorkRequestAttachmentService/App_Data, PrivateUploads hợp đồng và AuthorizationUploadBoundaryV2 là các điểm tái sử dụng khi triển khai chứng từ; chưa có upload chứng từ lương.
- UI dùng layout/sidebar V2, Bootstrap 5.3.3, màu đỏ và tiếng Việt hiện có. Hiện thêm ba menu chức năng thực tế: Thiết lập lương nhân viên, Mẫu bảng lương, Thành phần lương. Chưa tạo các menu chưa có backend.

## 2. Nguồn Chốt công đã đối chiếu

- AttendanceClosingPeriod: Id, BranchId, Month, Status, Revision, LatestVersion, OfficialVersion, SourceChanged, RowVersion.
- AttendanceClosingVersion: Id, PeriodId, Number, Status, ChecksJson và metadata gửi/chốt.
- AttendanceClosingResult: PeriodId, VersionId, EmployeeId, EmployeeCode/Name, ReportJson, SourceJson, SummaryJson, IssuesJson. VersionId null là dữ liệu nháp; khác null là snapshot.
- AttendanceClosingSummary.Days chứa Planned, Actual nullable, PaidLeave, Holiday, OtherPaid, Adjustment, Total nullable, OvertimeHours, HolidayHours, NightHours, LateMinutes, EarlyMinutes theo ngày.
- PayrollAttendanceProjection chỉ nhận kỳ Closed, official version mới nhất, nguồn không đổi, không pending refresh; hai cấp duyệt Approved với người thực hiện khác nhau, không blocking issue. Kiểm từng Total/Actual trước khi dùng tổng để tránh Summary.Total cộng null thành 0.
- Caller tương lai phải kiểm quyền, nạp approval steps và truy vấn hàng đợi AttendanceClosingRefresh đầy đủ, đối chiếu nguồn trong cùng transaction khi gửi/duyệt. Adapter thuần chưa tự đọc database hoặc thực thi các khóa đó.
- WorkRequest có loại ngày tăng ca, phút đêm, OvertimePayrollSnapshot; SummaryJson chính thức chưa chứa đủ các phân loại tương ứng. Không tự nối dữ liệu đơn hiện tại để thay snapshot cũ.
- Snapshot có metadata phòng ban nhưng chưa đủ lịch sử điều chuyển/chức vụ để tự phân bổ lương qua chi nhánh.

## 3. File mới

Đường dẫn tính từ gốc repository:

- src/NhatTanHRM.Web/Models/PayrollSetup.cs.
- src/NhatTanHRM.Web/Models/ViewModels/PayrollSetupModels.cs.
- src/NhatTanHRM.Web/Data/ApplicationDbContext.Payroll.cs.
- src/NhatTanHRM.Web/Controllers/PayrollSetupControllerBase.cs.
- src/NhatTanHRM.Web/Controllers/PayrollComponentsController.cs.
- src/NhatTanHRM.Web/Controllers/PayrollTemplatesController.cs.
- src/NhatTanHRM.Web/Controllers/SalarySettingsController.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollFormulaEngine.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollCalculationService.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollAttendanceProjection.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollEffectiveConfiguration.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollWorkCreditPolicy.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollSetupService.cs và các partial .Salaries.cs, .Excel.cs.
- src/NhatTanHRM.Web/Services/Payroll/PayrollSetupQueries.cs, PayrollSalaryExcel.cs, PayrollDisplay.cs.
- src/NhatTanHRM.Web/Views/PayrollComponents/Index.cshtml.
- src/NhatTanHRM.Web/Views/PayrollTemplates/Index.cshtml, Edit.cshtml.
- src/NhatTanHRM.Web/Views/SalarySettings/Index.cshtml, _Detail.cshtml.
- src/NhatTanHRM.Web/wwwroot/js/payroll-setup.js, wwwroot/css/payroll-setup.css.
- src/NhatTanHRM.Web/Migrations/20261206160445_AddPayrollSetup.cs và .Designer.cs.
- tests/NhatTanHRM.Tests/NhatTanHRM.Tests.csproj, Program.cs, PayrollSetupChecks.cs.
- tools/payroll-preview/payroll-preview.csproj, Program.cs, Views/_ViewImports.cshtml, browser_checks.py.
- docs/PAYROLL_HANDOFF.md.

## 4. File hiện có được sửa cho payroll

- NhatTanHRM.slnx: thêm project kiểm thử payroll.
- src/NhatTanHRM.Web/Program.cs: đăng ký ba service payroll, không đổi startup/migrate/worker.
- src/NhatTanHRM.Web/Data/ApplicationDbContext.cs: cấu hình model và guard lịch sử payroll tại SaveChanges/Async.
- src/NhatTanHRM.Web/Data/ApplicationDbContext.AuthorizationScopeV2.cs: scope SalarySettings và query filter cấu hình/tham số lương.
- src/NhatTanHRM.Web/Migrations/ApplicationDbContextModelSnapshot.cs: model mới.
- src/NhatTanHRM.Web/Services/AuthorizationV2/PermissionCatalogV2.cs: chỉ append quyền.
- src/NhatTanHRM.Web/Services/AuthorizationV2/AuthorizationAdministrationDisplayV2.cs: nhãn tiếng Việt.
- src/NhatTanHRM.Web/Services/AuthorizationV2/SidebarServiceV2.cs: ba liên kết mới.
- src/NhatTanHRM.Web/Services/AuthorizationV2/Endpoints/EndpointRegistryV2.cs, EndpointResourceResolverV2.cs, endpoint-manifest.json: mapping chính xác action/phương thức/phạm vi.

Các file này có thể đã có thay đổi khác từ trước khi bắt đầu payroll; không coi toàn bộ git diff của chúng là thay đổi riêng của payroll. Không sửa migration lịch sử đã áp.

## 5. Entity và migration

Sáu bảng mới:

| Entity | Mục đích và ràng buộc |
|---|---|
| PayrollComponent | Mã duy nhất, nguồn/nhóm/default/formula, đơn vị, làm tròn, hiển thị, trạng thái, metadata và RowVersion. Mã không đổi; không có action xóa. |
| PayrollTemplate | Header mã duy nhất, tên/mô tả, trạng thái, LatestVersion, RowVersion. |
| PayrollTemplateVersion | TemplateId/Number unique, bản chụp tên/mô tả, chính sách, ngày hiệu lực, người/thời điểm tạo. Không sửa/xóa qua EF. |
| PayrollTemplateComponent | TemplateVersionId/Code unique, ComponentId FK, snapshot tên/nhóm/nguồn/công thức/default/đơn vị/hiển thị/thứ tự. Không sửa/xóa qua EF. |
| EmployeeSalaryVersion | EmployeeId, template version FK, lương/công, ngày hiệu lực, lý do/ghi chú, tác giả, RequestId và payload thao tác phục vụ replay, RowVersion. Unique employee/ngày bắt đầu và employee/request. |
| EmployeeSalaryParameter | Khóa salary version/code, giá trị decimal; không tạo cột riêng cho phụ cấp. Không sửa/xóa qua EF. |

FK dùng Restrict; lương decimal(28,6), công/hệ số/tham số/default decimal(29,10). Check constraint bảo vệ lương không âm, công > 0, khoảng ngày và enum/làm tròn. Đơn giá không lưu số đã làm tròn.

Migration `20261206160445_AddPayrollSetup` thêm sáu bảng, chỉ mục, constraint và metadata 11 quyền (ID 192–202). Up không xóa/đổi bảng nghiệp vụ cũ hoặc cấp grants. Migration chưa áp; chỉ được sửa trong giai đoạn chưa áp này. Không chạy Down trên dữ liệu nghiệp vụ đã phát sinh.

Dịch vụ dùng Serializable transaction, kiểm expected version và RowVersion; các phiên bản lương mới chỉ được đóng khoảng hiệu lực cũ đang mở. Không viết lại lương/công/tham số cũ. Khoảng đã có ngày cuối mà bị chồng lấn được từ chối. Chưa có kiểm chứng concurrency SQL thực tế; guard EF không thay thế ràng buộc với người có quyền chạy SQL trực tiếp.

## 6. Quyền và endpoint

Quyền mới, không tự gán cho ai:

- SalarySettings.View, Edit, Bulk, History, Export, Import.
- PayrollComponents.View, Manage.
- PayrollTemplates.View, Manage, Formula.

Danh mục/mẫu dùng chung hiện yêu cầu phạm vi All. Thiết lập lương dùng All/OwnBranch/CustomBranches/OwnDepartment/Self qua V2. Mọi thao tác ghi yêu cầu thêm View; bulk/import kiểm từng nhân viên. History riêng kiểm trước khi trả toàn bộ phiên bản; nếu thiếu quyền chỉ trả cấu hình gần nhất. Export giao phạm vi View và Export. Quyền formula được kiểm cả khi lưu thành phần có công thức và khi lưu mẫu.

| Controller | GET | POST có CSRF |
|---|---|---|
| PayrollComponents | Index | Save |
| PayrollTemplates | Index, Edit (id/copy) | Save, Preview |
| SalarySettings | Index, Detail, Export | Save, Bulk, ImportPreview, ImportConfirm |

Các controller trả private/no-store, backend kiểm scope độc lập với nút hiển thị. AJAX không đưa số tiền vào URL, localStorage hoặc cache công khai. Các lỗi không trả nội dung SQL. Form import dùng multipart/form-data; xác nhận dùng payload mã hóa có thời hạn 15 phút, gắn người dùng và được kiểm lại quyền/phiên bản khi lưu. Đây là bảo vệ dữ liệu nhập, không phải cơ chế release gate.

## 7. Hướng dẫn thành phần, mẫu và công thức

1. Thành phần lương → Thêm thành phần: nhập mã chữ hoa duy nhất, tên, nhóm, đơn vị, nguồn, default/công thức và làm tròn. Thưởng/thuế/bảo hiểm/khấu trừ kỳ chọn nguồn Manual. Phụ cấp cá nhân chọn Personal. Lưu hoặc ngừng hoạt động qua modal. Hệ thống không tính thưởng/thuế/bảo hiểm tự động.
2. Mẫu bảng lương → Tạo mẫu: chọn chính sách thiếu/vượt; thêm các thành phần tùy chỉnh, sửa tên cột/nguồn/công thức/default/required/hiển thị; đổi thứ tự bằng nút lên/xuống.
3. Công thức: chọn ô cần sửa, chèn biến/hàm, hoặc nhập vào vùng chạy thử. Nhấn Nhập dữ liệu mẫu rồi Kiểm tra và chạy thử. Xử lý lỗi trước khi lưu. Ví dụ `ROUND(LUONG_THANG/CONG_YEU_CAU*CONG_HUONG_LUONG,0)`.
4. Lưu phiên bản mới: bộ tính kiểm cú pháp, biến, vòng phụ thuộc và biểu thức hằng lỗi trước khi lưu. Giá trị phụ thuộc dữ liệu thật vẫn phải được kiểm khi tính lương. Mẫu cũ/nhân viên tham chiếu version cũ không tự đổi.
5. Sao chép từ danh sách mẫu tạo header mới; không sửa mã header đã tồn tại. Ngừng sử dụng mẫu bằng trạng thái trong form; không xóa vật lý.

Hàm hỗ trợ: IF, AND, OR, NOT, MIN, MAX, ROUND, ROUNDUP, ROUNDDOWN, ABS, SUM, LOOKUP. IF/AND/OR ngắn mạch. Phép toán + - * /, so sánh = == != <> < <= > >=, ngoặc, decimal dấu chấm. Điều kiện trả 0/1. LOOKUP(value, threshold1, result1, …, default) dùng bậc dưới tăng dần. ROUND AwayFromZero; ROUNDUP ra xa 0; ROUNDDOWN về 0; precision 0–12.

Giới hạn: 2.048 ký tự, 256 node AST, 32 tầng cú pháp, 256 thành phần, giá trị tuyệt đối tối đa 10^18, CancellationToken. Không có eval C#/JS/SQL, file/network/reflection trong engine. Chưa có budget wall-clock riêng/cache expression. Hiện dữ liệu thành phần chỉ decimal; chưa có kiểu text/date cấu hình. Mỗi Calculate tính toàn đồ thị, chưa tính incremental theo node bị ảnh hưởng.

## 8. Biến hệ thống

- Tự tính: LUONG_THANG, CONG_YEU_CAU, DON_GIA_CONG, CONG_THIEU, CONG_VUOT.
- Adapter Chốt công cung cấp: CONG_KE_HOACH, CONG_THUC_TE, CONG_PHEP_HUONG_LUONG, CONG_LE_HUONG_LUONG, CONG_DIEU_CHINH, CONG_HUONG_LUONG, GIO_TANG_CA, GIO_LAM_DEM.
- Được giữ chỗ nhưng chưa cấp dữ liệu: CONG_NGHI_KHONG_LUONG, GIO_LAM_VIEC, GIO_TANG_CA_NGAY_THUONG, GIO_TANG_CA_NGAY_NGHI, GIO_TANG_CA_NGAY_LE, GIO_TANG_CA_BAN_DEM. Không biến thiếu thành 0. HolidayHours không phải tăng ca ngày lễ.
- Thành phần hệ thống sinh khi người dùng lưu mẫu: LUONG_THEO_CONG, TIEN_CONG_VUOT và HE_SO_CONG_VUOT khi tách công vượt. Không seed lúc startup. Không cho người dùng đổi mã/nguồn hệ thống tùy tiện.
- TONG_THU_NHAP/TONG_KHAU_TRU/THUC_LINH được bảo vệ: chỉ cộng Income/Deduction, không cộng Input/Intermediate hoặc tổng hai lần, không tham chiếu ngược từ thành phần vào tổng cuối.

Chính sách thiếu công: tỷ lệ, trừ công thiếu, cố định có điều kiện, tùy chỉnh. Vượt công: toàn bộ, cap lương theo công, tách khoản có hệ số, tùy chỉnh. Compiler tạo đúng một công thức lương cơ bản để hai chính sách không ghi đè nhau. Tùy chỉnh yêu cầu HCNS xác nhận không trùng; chưa có kiểm chứng đại số hoặc tính hợp pháp tự động.

## 9. Hướng dẫn thiết lập lương và Excel

- Thiết lập lương nhân viên: tìm kiếm, lọc ngày/chi nhánh/phòng ban/chức vụ/mẫu/chưa thiết lập; danh sách nhóm chi nhánh thu gọn/mở rộng; phân trang 100 người.
- Mở Thiết lập/lịch sử: nhập lương tháng, công yêu cầu > 0, chọn template version, tham số cá nhân sinh động, ngày bắt đầu/ngày cuối nếu có, ghi chú/lý do. Đơn giá UI chỉ xem trước; backend decimal mới là dữ liệu dùng tính.
- Lưu tạo version mới; kiểm expected version, overlap và request replay. Không mặc định 26 hoặc lấy công từ lịch. Thiết lập tương lai được lưu với ngày hiệu lực. Không có chỉnh sửa trực tiếp trên ô danh sách trong phiên này; dùng modal.
- Hàng loạt: chọn nhân viên đã có cấu hình; sửa công, gán mẫu, tăng/giảm theo tiền hoặc %. Giữ tham số phù hợp với mẫu mới; thiếu tham số bắt buộc chặn cả transaction. Chưa hỗ trợ tạo cấu hình lần đầu hàng loạt vì cần nhập đủ lương/công/tham số từng người.
- Excel: Xuất Excel/file mẫu giữ đúng bộ lọc và quyền, tối đa 5.000 nhân viên. File có mã EmployeeCode/TemplateCode/TemplateVersion và các cột PARAM:CODE. Giá trị số chính xác lưu dạng text để tránh giới hạn 15 chữ số của Excel. Ghi rõ Reason, ngày hiệu lực mới trước khi nhập.
- Import tối đa 5 MB/500 dòng, kiểm cấu trúc và kích thước giải nén, mã nhân viên/mẫu, phạm vi, trùng dòng, số/ngày/overlap/tham số. Không dùng công thức Excel và không nhập tham số của thành phần tự tính/manual theo kỳ. Ô trống giữ là thiếu dữ liệu; 0 được giữ riêng.
- Kiểm tra và xem trước chỉ trả kết quả. Sửa file sẽ hủy kết quả trước đó. Chỉ Xác nhận lưu toàn bộ mới ghi; token hết hạn hoặc version/quyền thay đổi phải xem trước lại. Import là all-or-nothing. Export >500 dòng cần chia file nếu muốn nhập lại.
- JSON lương/tham số nhập gửi chuỗi decimal và được backend đọc chính xác, không qua phép tính Number của JavaScript. Giá trị công/default trong metadata động cũng serialize dưới dạng chuỗi. Kết quả xem trước đơn giá không được gửi ngược làm đầu vào.

## 10. Bảng lương, duyệt, phiếu và thanh toán

**Chưa triển khai.** Chưa có batch/results/manual input persistence, màn hình tính từ Chốt công, nhập thưởng/khấu trừ theo kỳ, snapshot lương chính thức, workflow lương, thu hồi/trả lại/mở lại, source invalidation, phiếu/PDF/giải trình/phát hành, thanh toán/chứng từ/đối soát, overview/reports. Chưa có hướng dẫn thao tác người dùng cho các luồng chưa tồn tại. Không coi lõi tính thuần hoặc POST giả lập UI là bằng chứng các chức năng này hoạt động.

Dự kiến tiếp tục bằng batch unique BranchId/Month, các version con và result/component/manual rows có cấu trúc để báo cáo; source version FK; mở rộng ApprovalInstance hiện có cho payroll. Không tạo workflow hoặc bộ tính công mới. Phiếu phát hành và payment ledger riêng; không xóa giao dịch hoặc sửa version đã chốt.

Resolver đã phân được khoảng cấu hình trong tháng, nhưng RequireFullMonth chặn khi thiếu cấu hình hoặc có thay đổi giữa tháng. Chưa tự phân bổ lương/công yêu cầu hoặc nhân viên nhiều chi nhánh.

## 11. Kiểm thử và hiệu năng

Lệnh không chạy startup/SQL:

```powershell
dotnet build tests/NhatTanHRM.Tests -c Debug --artifacts-path artifacts/payroll-build
dotnet artifacts/payroll-build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite payroll
dotnet build tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/payroll-build
dotnet artifacts/payroll-build/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite payroll
```

Output riêng tránh tệp đang khóa bởi localhost hiện có. Không dừng localhost/Production để build.

- Build Debug/Release thành công, 0 lỗi/0 cảnh báo; kiểm tra cú pháp JavaScript đạt; git diff --check không có lỗi whitespace (chỉ có cảnh báo LF/CRLF trên một số file đã thay đổi từ trước).
- 68 kiểm tra lõi: A lương công 9.615.385, income 11.115.385, net 10.485.385; B lương cơ bản 10.000.000, vượt 769.231, income 12.269.231, net 11.639.231; C đơn giá 500.000, net 11.000.000. Cùng kiểm công thức, dependency, dữ liệu thiếu, bảo vệ tổng, giữ manual khi tính lại, nguồn Chốt công stale/pending/skipped/null và khoảng hiệu lực.
- 31 kiểm tra bổ sung đạt ở Debug và Release về model/snapshot, DDL sinh offline, unique/concurrency/precision, toàn bộ endpoint registry payroll, tách quyền nhân viên/lương, phạm vi phòng ban/chi nhánh, guard lịch sử, SQL translation bộ lọc, JSON exact decimal và Excel roundtrip/blank/zero/duplicate/formula/corrupt file.
- AuthorizationV2Tests: 134 kiểm tra hồi quy đạt, không mở kết nối database.
- Edge headless qua tools/payroll-preview: Razor và JavaScript thật được link vào preview, chỉ RAM, không đăng ký DbContext/startup/controller Production. Desktop 1366×900/mobile 390×844: modal, tham số động, đơn giá xem trước, số phiên bản, bulk selection, không tràn ngang, thêm/tránh trùng thành phần, engine công thức backend, chia 0, mã cũ readonly, phản hồi lỗi lưu, Excel preview và nút confirm tách biệt. 48 kiểm tra đạt; ảnh và JSON tại artifacts/payroll-ui. POST lưu trong fixture là stub; không kiểm chứng SQL/authorization HTTP/CSRF thực tế.
- Microbenchmark gần nhất Release: 1.000 lượt tính mẫu nhỏ trong RAM ~24,63 ms, gồm compile/validate lại. Không đo SQL, HTTP quản trị, lưu file, thanh toán hoặc Production; không suy rộng cho hiệu năng toàn phân hệ.
- Không chạy fixture ghi HRM_DB, không tạo database thử, không dùng dữ liệu công giả cho bảng lương chính thức. Chưa đo hiệu năng SQL và chưa nghiệm thu workflow/concurrency/persistence thực tế.

## 12. Các giới hạn và công việc tiếp theo

1. Chưa áp migration nên chưa sử dụng được màn hình mới trên database hiện hành. HRM_DB dùng chung Production; không áp khi chưa có chỉ đạo rõ cho bước cập nhật database dùng chung.
2. Chưa kiểm lưu/đọc SQL, idempotency/concurrency thật và rollback khi lỗi. Kiểm thử offline và preview không thay thế bước này.
3. Thiết kế mẫu hiện dùng thứ tự lên/xuống, chưa kéo thả; chưa có modal riêng từng thành phần mẫu, màn hình lịch sử template/nhân viên đang dùng hoặc chạy thử toàn mẫu với dataset. Có chạy thử từng công thức. Chưa có ràng buộc min/max tùy chỉnh, kiểu text/date hoặc các preset theo tỷ lệ/giờ/số lượng; có thể diễn tả bằng công thức decimal.
4. Thiết lập lương chưa sửa ô trực tiếp; bulk lần đầu chưa có. Các trường chưa có chính sách phân bổ giữa tháng hoặc nhiều chi nhánh phải chặn khi tính/chốt, không tự lựa chọn.
5. Chưa có bảng lương tháng trở đi như mục 10; chưa đáp ứng điều kiện nghiệm thu toàn phân hệ.
6. Cần xác nhận nghiệp vụ còn thiếu: phân bổ công yêu cầu khi thay đổi giữa tháng; phân bổ lương khi điều chuyển/hỗ trợ chi nhánh; bổ sung dữ liệu nguồn đáng tin cho các biến chưa được cấp. Không cần xác nhận lại các quyết định đã thống nhất (tháng dương lịch, cấu hình cá nhân, manual thuế/bảo hiểm/thưởng/khấu trừ, hai cấp, phát hành và thanh toán riêng).
