# Dashboard điều hành — 07/12/2026

Trang `/ExecutiveDashboard` dùng layout hiện có, mục menu ngay dưới Tổng quan cá nhân. Mặc định tháng hiện tại theo giờ Việt Nam, toàn phạm vi được cấp. Bộ lọc ngày/chi nhánh/phòng ban cập nhật AJAX; bảy khối tải độc lập, tối đa ba request đồng thời, có skeleton, thử lại và hủy phản hồi cũ. Bảng cơ sở sắp xếp được từng cột, nhấn tên để lọc cơ sở. Không chấm điểm/xếp hạng.

## Quyền và lưu bố cục

`ExecutiveDashboard.View` là quyền vào trang; bảy quyền phụ thuộc: `Personnel`, `Attendance`, `Work`, `Payroll`, `Requests`, `Reports`, `Alerts`. Backend kiểm cả quyền nhóm, quyền module nguồn và giao phạm vi Authorization V2. Chỉ cấp quyền Dashboard không mở dữ liệu module nguồn. Lương dùng `Payroll.Report`; công việc giữ nguyên membership/privacy của Workspace, SuperAdmin không gắn nhân viên chỉ quan sát công việc công khai. Đơn từ chỉ tổng hợp loại được phép xem. Thiết bị/kỳ toàn chi nhánh không được trả qua phạm vi hoặc bộ lọc phòng ban.

Migration `20261207101742_AddExecutiveDashboardPermissions` chỉ thêm tám bản ghi quyền và bảy phụ thuộc. Đã áp lên HRM_DB, không tự cấp grants, không thêm bảng. Quản trị viên cấp quyền qua Authorization V2 hiện có; quyền mới không thuộc quyền mặc định nhân viên.

Ẩn/hiện các nhóm và bảng so sánh lưu riêng theo tài khoản trong thuộc tính `executive` của `WorkUserPreferences.ManagementDashboardJson`. Giữ các bố cục Quản lý công việc/Báo cáo cũ; POST kiểm CSRF, giới hạn kích thước và RowVersion. Không có database/bảng cấu hình riêng.

## Nguồn số liệu

- Nhân viên: trạng thái hiện tại; gia nhập theo StartDate. Không dựng số nghỉ việc hoặc headcount kỳ trước khi chưa có lịch sử đáng tin cậy.
- Có mặt hôm nay: nhân viên đang hoạt động có lượt Punch hợp lệ, Mapped/Recorded, trong ngày Việt Nam tới mốc request. Chỉ số này luôn theo hôm nay, các bộ lọc tổ chức vẫn áp dụng.
- Chuyên cần: ngày-người có lượt thực tế / ngày-người có khung ca bắt buộc đã kết thúc; loại khung miễn hoàn toàn/ngày lễ/không yêu cầu chấm. Dùng `PersonalAttendanceReport.BuildManyAsync`, giữ ca qua đêm, đơn và xác nhận lễ, không tính lại công lương. Nguồn có ngày đệm liền tháng; mỗi lô chỉ nhận ngày trong tháng của nó để tránh cộng trùng. Đi muộn/về sớm có thể giao nhau nên dùng biểu đồ cột, không ép tổng bằng 100%. So sánh cùng số ngày liền trước. Không có mẫu số thì tỷ lệ để trống.
- Công việc: `WorkTaskAnalyticsQuery` và `WorkTaskTimeStatistics`, giữ tập việc hoạt động gồm việc tồn kỳ trước. Đúng hạn lấy CompletedAt UTC quy đổi Việt Nam so với CompletedDueAt snapshot, chỉ tính việc hoàn tất trong kỳ có hạn hợp lệ. Không lấy deadline mới thay snapshot. Biểu đồ tạo/hoàn tất theo sự kiện thực đã lưu.
- Lương dự kiến: kết quả hợp lệ đã tính của phiên bản mới nhất. Lịch sử sáu tháng: phiên bản chính thức đã chốt qua query của `PayrollReportingService`. Phòng ban theo snapshot kết quả. Không tính lại lương, thuế hay tăng ca; tháng thiếu kết quả để trống. Tổng khấu trừ và các khoản hiện có lấy kết quả đã tính. Chưa có phân loại chuẩn riêng thưởng/tăng ca nên hiển thị chưa đủ dữ liệu, không suy đoán từ mã/tên.
- Đơn từ: trạng thái hiện tại của đơn gửi trong kỳ, tách quyền Nghỉ/Tăng ca/Giải trình/Thay đổi hồ sơ. Không dựng trạng thái duyệt kỳ trước.
- Báo cáo: công việc đã sinh có biểu mẫu, theo hạn trong kỳ hoặc ngày tạo nếu không có hạn; mỗi công việc một báo cáo. Chọn lần nộp mới nhất khớp phiên bản biểu mẫu hiện tại. Mẫu/lịch lấy động từ Workspace, mẫu công việc và WorkTaskSpawns; không hardcode loại báo cáo. Nội dung chỉ tải khi mở chi tiết và kiểm lại nguồn/phạm vi. Lịch chưa sinh việc không được giả định là báo cáo thiếu.
- Cảnh báo: quy tắc hợp đồng hiện có; công việc quá hạn/sắp hạn bảy ngày; thiếu chấm công; báo cáo quá hạn; đơn và đề nghị hồ sơ chờ lâu; kỳ công/lương đã tạo chưa hoàn tất; máy ISUP không cập nhật quá 90 giây. Ngưỡng đơn lâu mặc định bảy ngày, cấu hình `ExecutiveDashboard:ApprovalWarningDays` (1–365). Không có nguồn được cấp thì từ chối trả số liệu thay vì giả định 0 cảnh báo.

Các trạng thái hiện tại không phải ảnh chụp lịch sử tại thời điểm lọc. Mốc AsOf thống nhất giữa các khối chỉ giới hạn sự kiện/ngày đánh giá; không bảo đảm transaction snapshot xuyên nhiều request. Giá trị tài chính JSON giữ decimal dạng chuỗi; chỉ số vẽ biểu đồ chuyển số phía trình duyệt.

## Kiểm thử

Mở rộng console suite Authorization V2, không mở kết nối SQL trong suite. Có kiểm quyền/phụ thuộc, scope giao chi nhánh/phòng ban, SQL dịch membership/privacy và phiên bản báo cáo/lương, phép đếm ca, chống trùng ngày đệm tháng, bố cục dùng chung, sở hữu cấu hình và revision cũ. EF InMemory chỉ cho kiểm lưu tùy chọn, không ghi dữ liệu thử vào HRM_DB.

`tools/work-ui/live_executive_dashboard.py` kiểm HTTP/UI chỉ đọc trên localhost: bảy khối, chín KPI và chi tiết cảnh báo, lọc AJAX, sắp xếp, modal, CSRF bị từ chối, desktop/390px/768px và lỗi JavaScript. `tools/work-ui/verify_executive_totals.ps1` chỉ SELECT tổng hợp độc lập ba KPI nhân viên/có mặt/đơn chờ, không xuất credentials. Artifacts/log/ảnh nằm ngoài Git ở `artifacts/work-ui/executive-dashboard/`.

Chưa kiểm tải đồng thời lớn, tranh chấp ghi SQL hai phiên hoặc gửi báo cáo mới trên dữ liệu thật. Không tạo hồ sơ/đơn/việc/lương/grants thử, không publish, commit hoặc push. Worker và website Production tiếp tục chạy, bản Dashboard được kiểm ở Development localhost.

Kết quả cuối: **427 kiểm tra offline**, **50 kiểm tra HTTP/UI** đạt. Ba KPI đối chiếu SQL độc lập khớp; kiểm tháng/năm và tập thiếu chấm giữa khối/alert khớp. Bảy block đo khoảng **0,11–1,27 giây** trên dữ liệu hiện tại, không phải kiểm tải lớn. Build solution **Debug và Release đều 0 lỗi/0 cảnh báo**. Release cô lập tại `artifacts/executive-release`, tránh DLL bị Worker đang chạy khóa trong thư mục Release mặc định. Kiểm lại danh sách migration sau cùng không còn pending.

Bản Development mới: **http://localhost:5062/ExecutiveDashboard**, DLL `artifacts/executive-release/bin/NhatTanHRM/release/NhatTanHRM.dll`, PID **32388** khi kiểm cuối (luôn xác minh lại PID trước khi thao tác). Phiên Development trước ở5059 và Production/Worker không được khởi động lại.
