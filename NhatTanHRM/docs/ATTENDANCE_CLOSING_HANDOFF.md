# Chốt công — kiểm kê và bàn giao triển khai

Cập nhật 06/12/2026. **Đang triển khai; chưa nghiệm thu Production.** Không publish, commit, push hoặc cập nhật HRM_DB/Production. Không thay đổi ISUP Worker, HTTP Push hoặc dữ liệu chấm gốc. Không tạo database, sao lưu hoặc chạy công cụ activation/backfill lịch sử.

## Trạng thái tiếp nhận mới nhất — đọc trước các ghi chú lịch sử

**Cập nhật tiếp theo ngày 06/12/2026 theo người dùng:**

- Chính sách duyệt mới cho các loại đơn và Chốt công: cấp 1 được bỏ qua khi không cấu hình hoặc khi người gửi thuộc cấp 1; cấp 2 bắt buộc có người khác duyệt. Snapshot vẫn lưu hai bước; bước 1 Skipped có lý do/log, bước 2 Pending, không tự ghi Approved. Người gửi không được tự xử lý ở cấp 2. Thông báo/queue và trạng thái Chốt công theo đúng CurrentStep; người gửi có thể thu hồi trước quyết định cấp 2 khi bước 1 đã tự bỏ qua. Không sửa snapshot đơn đã gửi; đơn cũ một cấp cần hủy và gửi lại trước khi duyệt. Không cần migration. Đã có 30 kiểm tra snapshot offline cho 5 loại yêu cầu; website Debug/Release và hai project kiểm thử workflow build đạt. Không chạy fixture ghi dữ liệu giả vào HRM_DB.

- Đã bỏ dấu `!` ở ô ngày, cột tổng và chú giải. Ô chưa xác định công giữ `?`; bất thường vẫn tô màu và giữ lý do trong tooltip/danh sách kiểm tra, không thay điều kiện chặn gửi duyệt. Bản Debug trên localhost 7191 đã được build/cập nhật theo yêu cầu này.

- Ngày có tổng công đạt định mức, đã điều chỉnh hợp lệ hoặc có giải trình đã duyệt được tô xanh dương nhạt và có biểu tượng bút. Nếu còn bất thường bắt buộc xử lý thì giữ màu cảnh báo. SummaryJson lưu `HasCorrection`; chỉnh bằng đúng giá trị cũ (delta 0) vẫn được nhận biết. Snapshot cũ không bị sửa; chỉ nhận biết điều chỉnh cũ từ delta đã lưu nếu chưa có cờ mới.
- Tooltip từng ngày có xuống dòng thật: `Số công: ...`, `Giờ vào: HH:mm`, `Giờ ra: HH:mm`. Giờ dùng mốc hiệu lực của bộ tính, theo múi giờ Việt Nam. Mốc được thay bởi giải trình đã duyệt ghi lý do thực tế trong ngoặc, không ghi chung “(giải trình)”. Ngày nhiều ca dùng mốc vào sớm nhất/ra muộn nhất; chi tiết đầy đủ vẫn ở modal dùng chung. Giờ/lý do lưu vào SummaryJson để bản snapshot không lấy nguồn hiện tại. Snapshot cũ thiếu metadata giờ hiển thị dấu “—”, không tự suy giờ.
- Đã thêm `Branch.SortOrder`, chỉ hiện số thứ tự tại danh sách/thêm/sửa Chi nhánh. Tạo mới gợi ý max + 1; khi lưu số mặc định, server tính lại trong transaction có khóa để xử lý hai form tạo đồng thời. Người dùng có thể nhập số khác lớn hơn 0. Trùng số được sắp ổn định theo BranchId. Các danh sách/bộ chọn/nhóm chi nhánh trên Chốt công, lịch làm việc, chấm công quản lý, ánh xạ, báo cáo, nhân viên, ứng viên và phân quyền dùng thứ tự này, tên chi nhánh không thêm tiền tố số.
- Migration `20261206084010_AddBranchSortOrder` **đã áp dụng lên HRM_DB** trong phạm vi yêu cầu thêm số thứ tự. Chỉ thêm cột và gán số ban đầu theo BranchCode/BranchId (giữ thứ tự trang Chi nhánh cũ). Default 0 giữ tương thích insert từ binary Production cũ; các dòng 0 được xếp sau số đã đặt. Không sửa migration đã áp, không tạo database/sao lưu hoặc sửa grants.
- Website Debug/Release build 0 lỗi/0 cảnh báo. AttendanceTests offline đạt; WorkAcceptanceTests build đạt, không chạy fixture SQL. Edge preview có **48 kiểm tra đạt** gồm màu sửa công và nội dung tooltip/lý do; `branch-sort-order.json` ghi kiểm tra chỉ đọc trên localhost thật về số thứ tự, mặc định tạo mới, sửa được và thứ tự bộ chọn trên 4 trang. Localhost chạy binary Release với môi trường Development, HTTPS 7191; Production/ISUP Worker không thay đổi.

**Thay đổi nghiệp vụ mới nhất theo người dùng: bỏ bước xác minh quan hệ lao động.** Danh sách Chốt công mặc định lấy nhân viên theo `Employee.BranchID` hiện tại; loại nhân viên có ngày vào làm sau kỳ và không tính các ngày trước `StartDate` đã lưu. Không đòi xác nhận Employment, không sinh cảnh báo Employment/EmploymentChanged và không dùng các xác nhận cũ để chặn ngày công. Đã bỏ lựa chọn này khỏi form, từ chối POST Kind=1; xác nhận công lễ/điều chỉnh/bất thường hoạt động độc lập trong chi nhánh hiện tại. Dữ liệu xác nhận cũ, enum lưu trữ và snapshot/audit giữ nguyên, không sửa migration hoặc xóa dữ liệu lịch sử. Những yêu cầu xác minh lao động trong các mục cũ bên dưới đã được thay thế bởi chỉ đạo này.

Đã build Debug/Release 0 lỗi/0 cảnh báo; AttendanceTests offline đạt, gồm 7 kiểm tra mới về mặc định danh sách, ngày vào làm, xác nhận cũ không chặn, công lễ và thiếu lượt chấm. WorkAcceptanceTests đã cập nhật và build, chưa chạy fixture SQL. Trên localhost thật đã tính lại **1 bản tạm tháng 11/2026** có cảnh báo cũ qua POST Refresh có CSRF/RowVersion và audit. Kiểm lại giao diện: không còn cảnh báo/ô chọn quan hệ lao động. Không gửi duyệt, không sửa bản đang duyệt/đã chốt, không tác động Production/Worker. Localhost đang chạy binary Debug với môi trường Development trên 7191/5058.

Cập nhật giao diện theo yêu cầu tiếp theo: bổ sung icon Bootstrap, tiêu đề/kỳ công, 5 thẻ số liệu, khối bộ lọc hai hàng, chú giải thu gọn, khoảng cách và bố cục mobile. Sửa thông báo mạng để không hiển thị nguyên văn “Failed to fetch”, nhận biết redirect hết phiên đăng nhập. Đã build website Debug 0 lỗi/0 cảnh báo; **38 kiểm tra Edge preview desktop/mobile đạt**, gồm mô phỏng mất kết nối và hết phiên. Kiểm thêm trên localhost thật bằng tài khoản quản trị: trang mới có 5 thẻ số liệu, lọc tháng AJAX trả 200; mobile 390px không tràn ngang, không lỗi JavaScript. Ảnh `artifacts/work-acceptance/attendance-closing-live-desktop.png` và `attendance-closing-live-mobile.png`. Development đang chạy HTTPS 7191; preview 5076 đã dừng. Không chạy POST nghiệp vụ hoặc cập nhật database trong đợt giao diện này.

Icon sidebar đổi từ `bi-calendar2-lock` (không có trong Bootstrap Icons đang dùng) sang `bi-calendar2-check-fill`. Website Release cũng build 0 lỗi/0 cảnh báo. Tiến trình localhost cuối chạy binary Release với **môi trường Development**, bind localhost 7191/5058, không đăng ký Worker nền. Production 7190 và ISUP Worker giữ nguyên.

Cập nhật vận hành localhost: theo yêu cầu áp dụng của người dùng, đã chạy EF update đến `20261206053712_ProtectAttendanceClosingSnapshotInserts`; EF xác nhận database đã có đủ migration, không áp thêm migration. Development trước đó trùng HTTPS 7190 với Production. Đã đổi profile F5 sang HTTPS **7191** (HTTP 5058 giữ nguyên) và khởi động Development trên localhost:7191. Kiểm tra bằng tài khoản quản trị có sẵn: sidebar có liên kết Chốt công và GET `/AttendanceClosing` trả 200, có nội dung trang thật. Không publish hoặc dừng Production/ISUP Worker. Các ghi chú chưa áp migration bên dưới là lịch sử của phiên trước.

Mã trong working tree đã tiến xa hơn phần nền tảng ghi ở các mục bên dưới. Các câu “chưa có schema/trang/workflow” bên dưới mô tả mốc bàn giao trước, không phải kiểm kê hiện tại.

- Đã có AttendanceClosingController, các entity/configuration EF, service tính lại/gửi/duyệt/thu hồi/mở lại, hàng đợi bền vững và phát hiện sự kiện từ Worker, projection, giao diện tháng/modal chung, quyền Authorization V2, thông báo, Excel và snapshot lịch sử.
- Đã có hai migration nguồn chưa commit: `20261206050721_AddAttendanceClosing` và `20261206053712_ProtectAttendanceClosingSnapshotInserts`. Phiên tiếp nhận này không áp dụng migration lên bất kỳ database nào.
- Log có sẵn từ phiên trước tại `artifacts/work-acceptance/attendance-closing-integration.txt` và `attendance-closing-sql.json` ghi **79 kiểm tra đạt**, gồm SQL/HTTP, quyền, CSRF, workflow hai cấp, concurrency, snapshot bất biến, mở lại và Edge desktop/mobile. Đây là kết quả lưu của phiên trước trên fixture SQL riêng; không phải kết quả vừa chạy lại, không xác nhận tình trạng HRM_DB hoặc Production. Không chạy lại fixture tự động trong phiên tiếp nhận.
- Phép đo có sẵn `attendance-closing-http-performance.json`: một lượt HTTP 120,2152 ms, 43 SQL reads, 0 reads bảng AttendanceEvents khi mở bảng; kích thước 53.110 byte. Chỉ áp dụng fixture ở lần đo đó, không phải benchmark Production.
- Bổ sung trong phiên tiếp nhận: bộ lọc mã/họ tên (hỗ trợ tìm không dấu), phòng ban và bất thường ngay trên dữ liệu tháng đã tải. Lưu ID/tên phòng ban vào SummaryJson để bản lịch sử dùng đúng metadata của snapshot; snapshot cũ thiếu metadata được gắn “Chưa có thông tin phòng ban”. Không đổi schema. Thay đổi phòng ban được đưa vào so sánh nguồn và hàng đợi làm mới, không tự sửa snapshot đã chốt.
- Bộ lọc chỉ thay đổi hiển thị; kiểm tra/gửi duyệt và Excel giữ toàn chi nhánh trong scope. Chọn tất cả chỉ chọn các hàng đang hiển thị; hàng ẩn được bỏ chọn để tránh xác nhận nhầm.

Việc còn phải kiểm: rà đủ ma trận 18 yêu cầu bên dưới, nhất là kiểm tích hợp SQL nguồn dữ liệu đến muộn/retry/restart, thông báo PWA và nghiệp vụ hưởng lương khác/minh chứng điều chỉnh. Chưa có tích hợp bảng lương để chặn mở lại kỳ đã được dùng; service mới có vị trí ghi chú cần gắn guard khi phân hệ đó tồn tại. Không coi 79 kiểm tra cũ là chứng minh đã đủ toàn bộ yêu cầu. Giữ nguyên giới hạn không ghi HRM_DB, không tạo database và không publish.

Kiểm tra vừa chạy trong phiên tiếp nhận sau thay đổi bộ lọc:

- `dotnet build src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --no-restore -v minimal`: đạt, 0 lỗi/0 cảnh báo.
- Cùng lệnh với `-c Debug`: đạt, 0 lỗi/0 cảnh báo.
- `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -p:BuildProjectReferences=false -- --suite attendance`: đạt, exit code 0; kiểm model/migration snapshot và SQL offline. Không build Worker, không ghi database.
- Node `--check src/NhatTanHRM.Web/wwwroot/js/attendance-closing.js`: đạt. `git diff --check`: đạt.
- Đã kiểm trực tiếp Edge desktop 1366×900 và mobile 390×844 bằng `tools/work-ui/browser_closing_filters.py`: **34 kiểm tra đạt** trên Razor/JavaScript thật với dữ liệu RAM của preview hiện có. Bao gồm bộ lọc kết hợp/không dấu, snapshot thiếu metadata phòng ban, bỏ chọn hàng ẩn, toàn bộ bất thường vẫn có trong hộp gửi duyệt, thay trang bằng AJAX, không tràn ngang, không lỗi JavaScript và phản hồi tải ngày cũ không ghi đè ngày mới. Kết quả `artifacts/work-acceptance/attendance-closing-filters.json`, ảnh `attendance-closing-filters-1366.png`, `attendance-closing-filters-390.png`. Đây không phải nghiệm thu workflow SQL hoặc PWA.

## Tiếp tục sau bộ lọc — hàng đợi và tải chi tiết

- `DiscoverAsync` giữ luồng sự kiện tăng dần/quét bù 10 phút, bổ sung con trỏ `period-reconciliation` trong bảng cursor hiện có. Mỗi lượt khám phá xếp thêm tối đa một kỳ có sẵn để đối chiếu toàn bộ nguồn; vị trí được lưu cùng transaction. Cách này phát hiện lại nguồn ghi ngoài website hoặc giao dịch có ReceivedAt cũ hơn cửa sổ quét bù, không sửa Worker và không quét toàn bộ lịch sử sự kiện trong bước khám phá. Không tạo kỳ hoặc schema mới.
- Độ trễ đối chiếu toàn vòng phụ thuộc số kỳ và backlog; chưa đo chi phí SQL của phần bổ sung này. Kỳ tạm tính có nguồn không đổi và không còn ngày dang dở không chạy lại calculator. Kỳ đang duyệt/đã chốt giữ snapshot và dùng cơ chế báo chênh lệch hiện có. Đối chiếu sạch không làm đổi RowVersion kỳ.
- Chỉ các cursor `event:` được xét là dấu vết sự kiện và được dọn khi hết cửa sổ, tránh xóa/nhầm con trỏ đối chiếu. Xếp đối chiếu không đặt lại thời gian chờ/Attempts của job đang pending hoặc lỗi.
- Bổ sung ca trong `AttendanceClosingAcceptance.cs` cho nguồn ghi ngoài SaveChanges, sự kiện có ReceivedAt cũ, con trỏ qua service scope mới, giữ retry backoff và RowVersion khi không có khác biệt. **Mới build bộ kiểm tra; chưa chạy các ca SQL mới** vì không được ghi database trong phiên này.
- `attendance-closing.js` hủy request chi tiết trước khi tải ngày/phiên khác hoặc đóng modal; phản hồi cũ không thể ghi đè nội dung mới. Khi tải bộ lọc tháng hoặc gửi thao tác, chặn thao tác khác để tránh trộn tháng/chi nhánh. Kiểm trình duyệt ở trên đã thử cố ý trả phản hồi ngày đầu sau ngày thứ hai.
- Preview chỉ dùng khóa DataProtection tạm trong RAM, không đọc/ghi kho khóa website; preview đã dừng sau kiểm tra.
- Bảng tháng có chú giải và tooltip/aria-label từng ngày, phân biệt chưa xác minh, chưa đủ căn cứ, chưa kết thúc, công lễ, phép, nghỉ theo lịch và không có ca. Excel bổ sung hưởng lương khác, phút muộn/sớm, ký hiệu ngày, bất thường và phòng ban từ SummaryJson; hai sheet vẫn giữ giá trị số hiển thị và chuỗi decimal chính xác riêng. Chưa chạy lại xuất Excel qua SQL fixture sau thay đổi cột.
- Build bản cuối website Release/Debug, preview và WorkAcceptanceTests: 0 lỗi/0 cảnh báo. AttendanceTests offline đạt; build WorkAcceptanceTests không đồng nghĩa các ca SQL mới đã chạy. Không có thay đổi migration trong đợt tiếp tục này.

## Nghiệp vụ đã xác nhận

- LateMinutes/EarlyMinutes chỉ miễn vi phạm; công tính theo thời gian thực tế. Ngưỡng bằng 0 hợp lệ; không thay thành mặc định khác.
- Mốc vào/ra không bắt buộc và thiếu lượt chấm: dùng giờ lịch, đánh dấu nguồn theo lịch, giữ nguyên lượt gốc.
- Giữ giá trị công chưa làm tròn trong kết quả/tổng hợp; chỉ định dạng khi hiển thị. Không xây dựng công thức tiền lương.
- Chốt công có ngoại lệ riêng: người gửi có thể tự duyệt cấp 1 nếu được phân công; người đã thực hiện cấp 1 không được thực hiện cấp 2. Không thay chính sách các đơn khác.
- Lịch sử điều chuyển/nghỉ việc chưa đủ căn cứ: chặn gửi phần chưa xác định, yêu cầu quản lý xác minh có lý do và audit; không suy từ BranchID/isActive hiện tại.
- Chỉ đơn nghỉ phép đã duyệt hoàn tất, PaidLeave=true phát sinh công phép hưởng lương. Công = WorkCredit × phút phép hợp lệ / phút kế hoạch (loại nghỉ giữa ca không hưởng lương). Giao đúng từng khung, hợp các khoảng trùng, không cộng với phút làm thực tế, không làm tròn từng bước. Hỗ trợ nhiều ca, ca gãy, qua đêm.
- Công lễ: dùng lịch ngày lễ có sẵn, quản lý xác nhận danh sách đủ điều kiện và định mức theo kỳ, hỗ trợ xác nhận hàng loạt. Có lịch dùng WorkCredit ca làm căn cứ; không lịch phải xác nhận định mức riêng, không mặc định 1 hoặc lấy ca gần nhất. Thiếu định mức chặn gửi. Nghỉ tuần/nghỉ bù cần căn cứ chính sách xác nhận có lý do/audit.
- Ca qua đêm: toàn bộ định mức công lễ theo ngày bắt đầu ca (xác nhận bổ sung); giờ thực tế làm ngày lễ tách theo ngày dương lịch.
- Không cộng trùng công lễ, phép và công thực tế. Giữ riêng thời gian thực tế làm ngày lễ, không chuyển hệ số tiền lương thành công. Lưu riêng kế hoạch, thực tế, phép hưởng lương, lễ, hưởng lương khác, điều chỉnh, tổng hưởng lương, tăng ca, giờ làm ngày lễ và ban đêm.

## Kiểm kê thành phần tái sử dụng

| Thành phần | Kết quả kiểm tra / cách tái sử dụng |
|---|---|
| PersonalAttendanceCalculator | Bộ tính dùng chung hiện có; chuẩn hóa tại đây, không tạo bộ tính Chốt công thứ hai. |
| PersonalAttendanceReport | Nạp lịch đã công bố/khóa, lượt gốc, đơn hoàn tất và giải trình; dùng để xây dựng dữ liệu chi tiết ngày. |
| PersonalAttendance/Index và personal-attendance.js | Đã tách nội dung ngày và khung modal thành Views/Shared/_AttendanceDayDetails.cshtml và _AttendanceDayModal.cshtml. PersonalAttendance sử dụng partial; endpoint tải theo ngày cho Chốt công chưa có. Không tạo modal mới. |
| ManagedAttendance | Đã dùng chung calculator, Details dùng view PersonalAttendance; roster hiện chỉ nhân viên active/current branch, chưa đủ căn cứ cho kỳ quá khứ. |
| ShiftRules / WorkScheduleRules / WorkScheduleRangeQuery | Đọc JSON ca, kiểm khung/break, giao khoảng qua đêm và dispatch. WorkSchedule giữ snapshot cấu hình độc lập với WorkShift. |
| WorkRequest / AttendanceExplanationFinalApprovalService | Đơn nghỉ, tăng ca, giải trình và kiểm xung đột lịch/giờ gốc. PaidLeave là cờ có sẵn trên đơn. |
| ApprovalWorkflowService / ApprovalInstance | Workflow hiện có, cấu hình cấp chi nhánh và snapshot người duyệt, RowVersion và log. Hiện loại người gửi khỏi duyệt, cấp 2 tùy chọn; chỉ mở rộng riêng loại Chốt công. |
| CompanyHoliday / OvertimeRules | Có lịch ngày lễ và tách đêm 22–06; chưa có dữ liệu xác nhận người hưởng lễ/định mức. |
| Employee / EmployeeContract / AuditLog | Có StartDate, thời hạn/chấm dứt hợp đồng; chưa có lịch sử hiệu lực chuyển chi nhánh đầy đủ. Audit thời điểm sửa không đồng nghĩa ngày hiệu lực nghiệp vụ. |
| AttendanceEvents | Giữ nguyên nguồn gốc. Worker có context/luồng ghi riêng; không dựa duy nhất hook SaveChanges website để phát hiện thay đổi. |
| ClosedXML / Notification / Authorization V2 | Tái sử dụng xuất Excel, thông báo/PWA, quyền scope và audit; chưa tích hợp Chốt công. |

## Thuật toán ghép lượt trước và sau chuẩn hóa

Trước: bốn cửa sổ cấu hình đã áp theo từng khung, inclusive; không tìm thấy ghép cố định 4 giờ trong calculator. Tuy nhiên còn chặn theo nửa khung dù cửa sổ cho phép rộng hơn; CheckIn/CheckOut và dung sai chưa được áp đầy đủ. Các mốc được chọn theo khoảng cách tới giờ yêu cầu sau khi trừ đơn nghỉ; hòa khoảng cách thì đánh dấu cần xem xét. Một lượt không dùng lại nhiều mốc. Công từng ca làm tròn 2 chữ số, thời gian tính công mất phần giây do ép int phút. Không tự phát sinh OT từ vào sớm/ra muộn.

Đã sửa trong mã: bỏ giới hạn nửa khung, giữ cửa sổ cấu hình; dùng mốc lịch cho mốc không bắt buộc bị thiếu; áp dung sai chỉ lên vi phạm; bổ sung độ chính xác thời gian theo ticks/phút và công chưa làm tròn. Giữ OriginalCheckIn/Out cùng dấu hiệu nguồn lịch. Hợp các khoảng nghỉ PaidLeave trên khung kế hoạch, loại break không lương và thời gian làm đã tính. View nhận biết toàn bộ mốc khung thay vì chỉ đầu/cuối ca.

Đã bổ sung ID sự kiện gốc, giữ các lượt cùng timestamp trong giao diện và tải các lượt nằm trong cửa sổ ca qua đêm khi hiển thị ngày bắt đầu. Chỉ một lượt cùng thời điểm được gắn nhãn ghép; các lượt trùng vẫn hiển thị. Cần kiểm tiếp việc đóng snapshot và lịch thay đổi khi đã khóa. Giữ chính sách không ghép mốc nằm trong break của mã cũ, chưa tự thay chính sách break hưởng lương.

## Kế hoạch triển khai và đối chiếu toàn bộ yêu cầu

1. Kiểm kê mã/schema/index thực tế; ghi thành phần tái sử dụng, không trùng bảng/service/controller. Không chạy migration Production.
2. Hoàn thiện bộ tính dùng chung: các cửa sổ kể cả 0 và ±1 giây/phút, dung sai, ca gãy/nghỉ/qua đêm/nhiều ca, đơn trùng/giải trình và chống tái sử dụng lượt. Hai trang cùng kết quả; giữ nguyên nguồn.
3. Lưu kết quả theo nhân viên/ngày/ca, unique, căn cứ cấu hình có hiệu lực; hàng đợi bền vững/incremental/retry/restart và phát hiện ghi từ Worker mà không sửa Worker. Không tự áp ca mới cho lịch cũ.
4. Kỳ công tháng dương lịch giờ VN, unique chi nhánh/tháng, RowVersion, phiên bản snapshot đầy đủ chi tiết/tổng hợp/roster/lịch/đơn/điều chỉnh/người duyệt. Khóa snapshot bất biến. Không tạo kỳ thủ công.
5. Roster bao gồm người vào/nghỉ giữa tháng, khóa tài khoản, ngừng hoạt động, hỗ trợ và điều chuyển; không tính trùng liên chi nhánh; xác minh lịch sử thiếu căn cứ và định mức lễ theo kỳ/hàng loạt có audit.
6. Sidebar trong Quản lý chấm công theo quyền; trang tháng nhóm mọi chi nhánh trong scope, lọc tháng/năm/chi nhánh/phòng ban/từ khóa/trạng thái/bất thường, thống kê gọn, thu gọn nhóm; cột tên/tổng và header sticky, cuộn ngang/dọc, mobile/PWA. Ký hiệu + tooltip phân biệt mọi trường hợp, không dùng 0 đánh đồng.
7. Dùng lại modal PersonalAttendance qua partial; lazy load ngày, backend kiểm employee/branch/date/version. Snapshot khi đang duyệt/đã khóa; dữ liệu phát sinh tách riêng. Thêm tính lại/điều chỉnh/lịch sử/xác minh theo quyền/trạng thái.
8. Workflow chi nhánh đúng 2 cấp, nhiều người/cấp một người duyệt đủ; không dùng cấu hình riêng nhân viên/phòng ban. Snapshot người duyệt. Ngoại lệ requester cấp 1 và người duyệt 2 khác người đã duyệt 1. Gửi/duyệt/từ chối/thu hồi có log và thông báo.
9. Kiểm tra toàn chi nhánh trước gửi, không theo bộ lọc: thiếu punch/lịch, pending đơn, xung đột, dữ liệu cũ, tháng chưa xong/ca đêm chưa xong, thiếu 2 cấp, định mức lễ/roster chưa xác minh đều chặn. Modal tổng hợp lỗi có nhân viên/ngày/nút mở modal dùng chung; cảnh báo đã xác minh giữ dấu vết, không biến thiếu thành đủ.
10. Thu hồi người gửi trước cấp 1; thu hồi duyệt cấp 1 bởi chính actor trước cấp 2 có lý do; hủy hiệu lực phiên cũ, gửi lại phiên mới từ cấp 1. Khóa/RowVersion/transaction chống đua với duyệt cuối, chống double submit/approve/vượt cấp.
11. Duyệt cuối kiểm lại nguồn có ý nghĩa và khóa công cùng transaction workflow. Dữ liệu trùng không chặn; nguồn thay đổi không sửa snapshot, cảnh báo diff nhân viên/ngày/giá trị/căn cứ, yêu cầu gửi lại. Tiếp tục nhận dữ liệu bình thường sau chốt.
12. Điều chỉnh tách giá trị hệ thống và override, loại/lý do/minh chứng/actor/thời điểm; không âm/vượt chính sách; tính lại không mất override, nguồn đổi đánh dấu cần xem lại. Đưa tất cả vào snapshot và duyệt 2 cấp.
13. Mở lại quyền riêng/lý do/audit, giữ official cũ, bản nháp không thành official mới; gửi lại 2 cấp. Chuẩn bị guard kỳ lương đã dùng nhưng không xây phân hệ lương.
14. Quyền backend: View, Submit, Recalculate, Adjust, ResolveAnomalies, Reopen, Export, History. Quyền xử lý phải kèm phân công workflow, scope chi nhánh/employee/version. POST+CSRF; không chỉ ẩn nút.
15. Thông báo/PWA gửi, cấp 2, từ chối, thu hồi, chốt, mở lại, source-change; deep link đúng tháng/chi nhánh/phiên bản, chống trùng. Không tự đặt hạn khi chưa cấu hình.
16. Excel ClosedXML: một/toàn scope, tạm tính/official/history theo quyền; đủ ngày và thành phần/tình trạng/phiên bản/duyệt, official lấy snapshot.
17. Hiệu năng: không tính lại khi GET, không N+1/Include collection nhân bản, projection AsNoTracking, batch và index sau kiểm hiện có, lazy ngày. Đo thời gian và số SQL thực tế, không đưa số giả định.
18. Kiểm thử nghiệp vụ/workflow/concurrency/security/UI/regression, Debug+Release; bàn giao chỉ báo hoàn thành sau nghiệm thu thật.

## Kiểm thử và trạng thái hiện tại

- Release website sau bộ tính nghỉ phép: đạt 0 lỗi/0 cảnh báo; log `artifacts/work-acceptance/attendance-closing-build.txt`.
- AttendanceTests offline đã chạy sau sửa bộ tính và thêm AttendanceMatchingAuditChecks; log `artifacts/work-acceptance/attendance-closing-tests.txt`. Không ghi HRM_DB, không chạy fixture database.
- Kiểm mới: biên cửa sổ/ngoài 1 giây, cửa sổ 0, dung sai 0/5 phút và vượt 1 giây, fallback mốc không bắt buộc, phép cả ca/qua đêm, phép trùng và break, không lương. Cần mở rộng toàn ma trận ±1 phút, nhiều ca/collision, đủ 28–31 ngày, holiday và snapshot sau khi tích hợp.
- Chưa đo SQL/performance thực tế; chưa kiểm trình duyệt Chốt công, chưa có trang Chốt công hoặc workflow mới. Không báo hoàn thành.

## File đã sửa / mới trong đợt này

- Services/PersonalAttendanceCalculator.cs: cửa sổ, mốc tùy chọn, dung sai, độ chính xác và công phép.
- Services/PersonalAttendanceReport.cs: PaidLeave vào bộ tính.
- Services/AttendanceExplanationAction.cs, Services/AttendanceMetrics.cs: nhận biết vi phạm chính xác.
- Controllers/ManagedAttendanceController.cs: truyền phép hưởng lương theo lô.
- Views/PersonalAttendance/Index.cshtml: mốc theo lịch, mốc từng khung, công kế hoạch/phép và diễn giải.
- tests/NhatTanHRM.Tests/Attendance/AttendanceMatchingAuditChecks.cs, Program.cs: kiểm nghiệp vụ mới.
- Tài liệu này.

Chưa bổ sung schema/migration/quyền Chốt công. Chưa áp dụng database. Hướng dẫn Visual Studio lúc này: build project website Debug/Release; chạy AttendanceTests offline sau khi build website, dùng `-p:BuildProjectReferences=false` để không ghi output Worker đang chạy. Không F5/Update-Database lên HRM_DB để thử dữ liệu giả. Hướng dẫn migration/cấu hình/sử dụng/thu hồi/mở lại sẽ bổ sung khi có chức năng tương ứng và kết quả kiểm thật.

## Cập nhật kiểm kê và công thức lễ

Kiểm kê metadata SQL thực tế chỉ đọc ngày 06/12/2026: 72 dòng migration history. Không có bảng closing/payroll/calculation result; các bảng liên quan hiện là AttendanceDevices, AttendanceEmployeeMappings, AttendanceEventResolutions, AttendanceEvents, AttendanceExplanationAttachments, AttendanceExplanations và CompanyHolidays. Index sẵn có gồm AttendanceEvents(EmployeeId,Kind,OccurredAt), (ReceivedAt,Id), (BranchId,ReceivedAt,Id), WorkSchedules(EmployeeId,WorkDate)/(BranchId,WorkDate), WorkRequests(EmployeeId,StartsAt,EndsAt). Không tạo index trùng. Xem `artifacts/work-acceptance/attendance-schema-inventory.txt`. Đây là kiểm kê, **không phải phép đo hiệu năng**. Không chạy SQL mutation.

Bộ tính dùng chung đã nhận lịch lễ và tập ngày nhân viên được xác nhận hưởng lễ. Không tự suy đủ điều kiện từ danh mục lễ. Định mức ca theo ngày bắt đầu và WorkCredit; giờ làm trong ngày lễ tách theo giao thời gian thực tế/ngày lịch. Lễ hưởng lương và phép không cộng trùng; công làm thực tế vẫn giữ riêng, tổng hưởng lương loại phần công thực tế đã được định mức lễ bao phủ. Không chấm công trong ca nghỉ lễ xác nhận không tạo giờ làm giả; có một mốc yêu cầu bị thiếu vẫn cần xử lý. Mốc tùy chọn dùng giờ lịch khi có phát sinh làm việc, gắn rõ nguồn lịch.

**Chưa có chức năng lưu/xác nhận danh sách hưởng lễ hoặc định mức không có lịch vào database.** PersonalAttendance mới nạp lịch lễ, hiển thị giờ làm lễ và cảnh báo cần xác nhận; không tự cấp công lễ khi chưa có dữ liệu xác nhận. Tham số xác nhận của bộ tính đang được kiểm bằng test offline, chưa được nối vào UI quản lý. Cần hoàn thiện service xác nhận hàng loạt, quyền, reason/audit và snapshot trước khi cho gửi duyệt.

Đã kiểm giao diện trực tiếp bằng Edge/Playwright trên Razor preview offline có sẵn tại 1366×768 và 390×844: modal dùng chung, công phép 180 phút, đủ ba ID sự kiện (hai cùng timestamp vẫn giữ), dung sai, mở/đóng bằng chuột/bàn phím và không lỗi JS. Dữ liệu này **mô phỏng trong RAM**, không dùng HRM_DB; không phải nghiệm thu quy trình Chốt công. Script `tools/work-ui/browser_attendance.py`; ảnh `artifacts/work-acceptance/attendance-shared-1366.png`, `attendance-shared-390.png`; log `attendance-closing-browser.txt`.

Các file bổ sung: Models/ViewModels/PersonalAttendanceViewModel.cs (căn cứ lượt chấm/lịch lễ và model ngày), Views/Shared/_AttendanceDayDetails.cshtml, Views/Shared/_AttendanceDayModal.cshtml; mở rộng fixture Razor hiện có trong tools/work-ui/preview, không tạo hệ thống kiểm chứng runtime mới.

Các hạng mục còn thiếu vẫn giữ nguyên: lưu kết quả/durable jobs, schema/migration Chốt công, kỳ và phiên bản, nguồn xác minh lao động/chi nhánh/định mức lễ, bảng tháng quản lý, AJAX endpoints phân quyền, workflow hai cấp/thu hồi/khóa/mở lại, snapshot nguồn/diff, điều chỉnh/xác minh, notification, Excel, đo SQL và kiểm thử tích hợp/concurrency/security/PWA thật. Chưa có nút nghiệp vụ mới được công bố là hoạt động. Không tự cập nhật HRM_DB hoặc publish để thử.

## Kết quả kiểm tra cuối của phần nền tảng

- Website Debug và Release: đều 0 lỗi, 0 cảnh báo trên mã hiện tại.
- AttendanceTests: **95 kiểm tra đạt**, gồm kiểm cũ và mới; log `artifacts/work-acceptance/attendance-closing-tests.txt`. Lệnh: `dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -p:BuildProjectReferences=false -- --suite attendance` sau khi build website Release. Các phép kiểm migration trong bộ này chỉ tạo/kiểm SQL offline, không áp lên database.
- Razor preview: build 0 lỗi/cảnh báo. Trình duyệt Edge: hai luồng desktop/mobile đạt, kiểm mở bằng chuột/bàn phím, đóng, cuộn tới từng dòng sự kiện gốc, đủ ID kể cả trùng timestamp, công phép, dung sai, responsive và không có lỗi JS. Không đánh đồng kết quả fixture này với nghiệm thu Chốt công/database.
- Giờ đêm và giờ lễ sử dụng lại `OvertimeRules.Split` hiện có, không gọi tính tiền lương. Không làm tròn phút/công trung gian.
- Xung đột khung làm việc của nhiều ca được đánh dấu cần xử lý, không cộng công hưởng lương của các ca chồng thời gian; không tự chọn ca thắng.
- `git diff --check` đạt. Đã dừng tiến trình preview localhost:5076 của đợt kiểm; giữ nguyên website Production và ISUP Worker.
- Không tạo/applied migration; không ghi dữ liệu nghiệp vụ HRM_DB, không commit/push/publish.

**Kết luận nghiệm thu:** mới hoàn tất kiểm kê, các sửa lỗi đã xác định trong bộ tính và tách modal dùng chung; toàn bộ Chốt công chưa hoàn thành. Danh sách còn thiếu ở trên là việc bắt buộc phải triển khai tiếp, không phải các mục tùy chọn.
