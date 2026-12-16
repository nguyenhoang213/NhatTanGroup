# Phát triển NhatTanHRM

## Bố trí mã nguồn — 14/12/2026

Web ở `src/NhatTanHRM.Web/NhatTanHRM.csproj`, Worker ở `src/NhatTanHRM.ISUP.Worker/NhatTanHRM.ISUP.Worker.csproj`. Namespace, DLL, định danh ứng dụng và cơ sở dữ liệu giữ nguyên. `Directory.Build.props` gom bin/obj mặc định vào `artifacts/build/`; script có `--artifacts-path` tiếp tục dùng đầu ra riêng. Bộ triển khai Ubuntu ở `deployment/ubuntu/`, script Worker ở `scripts/run-isup-worker.ps1`, log cục bộ ở `logs/`. Xem [cấu trúc và lệnh chạy](../README.md). Các PID và vị trí output trong ghi chép lịch sử bên dưới không phải cấu hình chạy hiện tại.

## Project kiểm thử chung — 14/12/2026

Solution giữ `NhatTanHRM`, `NhatTanHRM.ISUP.Worker` và một project `NhatTanHRM.Tests`. Kiểm thử được chia thư mục theo module, fixture dùng chung tại `tests/NhatTanHRM.Tests/Shared`. Chạy `dotnet run --project tests/NhatTanHRM.Tests -c Release -- --all`; dùng `--suite NAME` trước các cờ chuyên biệt của bộ cũ. Xem [hướng dẫn kiểm thử](../tests/NhatTanHRM.Tests/README.md). Không tự chạy fixture SQL hoặc Worker Production. NhatTanWebsite độc lập chỉ có `NhatTanWebsite.Tests`, không thêm project kiểm thử theo module.

## Nhân viên thử việc và rà mobile — 09/12/2026

Đã triển khai chuyển ứng viên đã tuyển → nhân viên thử việc → xác nhận chính thức, menu Nhân viên thử việc và khối Lịch thử việc trực tiếp dưới lịch trên trang sắp xếp lịch hiện tại. Không tự tạo tài khoản/hợp đồng/lương. Migration `20261208164236_AddCandidateProbationConversion` đã áp lên HRM_DB; nhân viên cũ giữ nguyên trong danh sách Nhân viên. Xem [bàn giao thử việc](BAN_GIAO_THU_VIEC_2026-12-09.md) và [báo cáo mobile](BAO_CAO_MOBILE_2026-12-09.md) để biết phạm vi, kết quả và giới hạn kiểm thử. Bản Release mới chạy Development localhost:7191/5058, chưa publish Production. Rà mobile sửa thêm lỗi chú thích lịch và form tăng ca không đồng bộ với dữ liệu một khoảng nghỉ đang lưu; không tạo migration khác cho các sửa giao diện này.

## Lịch chi nhánh, khóa sửa công và bản tin — 08/12/2026

Bàn giao đầy đủ và thứ tự tiếp tục: [BAN_GIAO_CHUC_NANG_2026-12-08.md](BAN_GIAO_CHUC_NANG_2026-12-08.md).

Đợt mới trên nhánh `codex/cham-cong-tiep-theo-20261208`. Luồng đã thống nhất: **trưởng chi nhánh xếp nháp → gửi HCNS theo người duyệt cấu hình tại Chi nhánh → xác nhận → công khai**. Xác nhận và công khai là hai thao tác riêng; công khai tự gửi thông báo cho nhân viên liên quan, không có nút thông báo riêng.

- Bản nháp lưu trong `ScheduleReviews`/`ScheduleReviewItems`; giữ nguyên `WorkSchedules` đang có hiệu lực đến khi công khai. Bảng quản lý hiển thị bản nháp, còn lịch cá nhân/chấm công vẫn dùng lịch đã công khai. Mỗi chi nhánh có một bản đang xử lý; tối đa 10.000 thay đổi trong 366 ngày. Gửi toàn bộ nháp chi nhánh, không chỉ nhân viên hiện trong bộ lọc. Có đối chiếu thay đổi, phân trang, thu hồi, trả lại và tạo lại nháp. Lịch đã xác nhận phải được xác nhận lại nếu tạo nháp để chỉnh sửa. Công khai kiểm tra lại lịch gốc, nhân viên, trùng giờ và phiên bản trong transaction; ghi audit lịch và thông báo cùng transaction.
- Quyền xếp lịch hỗ trợ toàn công ty, chi nhánh mình và các chi nhánh được chọn. Cấp `Schedules.View/Plan/Save/Submit` theo phạm vi cho trưởng chi nhánh; cấp `Schedules.Approve/Publish` theo phạm vi cho HCNS và cấu hình loại **Xác nhận lịch làm việc** trong tab người duyệt của Chi nhánh. Nếu trưởng chi nhánh được cấu hình làm người duyệt cấp 1 thì cấp thêm `Schedules.Approve` tại nhánh đó. HCNS có quyền xác nhận toàn công ty có thể tự xếp/chỉnh nháp và xác nhận trực tiếp mà không cần trưởng nhánh gửi, sau đó công khai. Lịch đã gửi vẫn xử lý theo snapshot người duyệt, không dùng đường xác nhận trực tiếp. Không tự cấp/grant quyền hoặc sao chép cấu hình người duyệt từ loại đơn khác.
- Người duyệt cấp 2 được **Khóa sửa công / Mở khóa sửa công** theo chi nhánh/tháng, có lý do, RowVersion và audit. Khóa chặn cấp 1 chỉnh/xác nhận công, tính lại, gửi và thu hồi để sửa; kiểm cả điều chỉnh qua duyệt giải trình. Đang duyệt dùng snapshot cấp 2; ngoài trạng thái đang duyệt dùng cấu hình chi nhánh hiện hành. Không sửa snapshot chốt công hoặc ngăn tiếp nhận chấm công gốc.
- Tab người duyệt có sơ đồ hai cấp, hai vùng chọn rõ ràng, tên đã chọn có thể bỏ chọn, và phần chỉ đọc cho tài khoản không có quyền chỉnh. Lịch cá nhân dùng thẻ công việc chung của MyWork, gồm trạng thái, tiến độ, hạn, mã, ưu tiên và không gian; giữ giới hạn ba thẻ/ngày, quyền riêng tư và modal chi tiết. Trên điện thoại lịch cuộn ngang trong vùng riêng.
- Menu **Bản tin nội bộ** cho nhân viên có quyền xem thông báo. `InternalNews.Edit/Publish` ở phạm vi toàn công ty dành cho người soạn/công khai. Soạn nháp văn bản, đoạn giới thiệu, ảnh/tài liệu; chọn toàn bộ nhân viên hoặc danh sách người nhận. Công khai tạo thông báo một lần trong transaction. Văn bản được Razor mã hóa, tệp ở `PrivateUploads/News` và tải qua kiểm tra người nhận. Mỗi bản tin tối đa 10 tệp, mỗi tệp 10 MB, tổng 50 MB; PDF/DOCX/XLSX/TXT/PNG/JPG. Ảnh đầu tiên làm ảnh đại diện. Bản tin đã công khai không sửa trực tiếp trong đợt này.

Migration **`20261208125058_AddScheduleReviewNewsAndAttendanceEditLock` đã áp vào HRM_DB**. Chỉ thêm các bảng/cột/quyền trong phạm vi chức năng và mở rộng FK/check của approval instance; không thay dữ liệu lịch cũ, dữ liệu nhân sự, grants, audit hoặc ISUP Worker. Không tạo database, backup hoặc dữ liệu nghiệp vụ thử trong HRM_DB.

Build/kiểm tra dùng `artifacts/schedule-approval-news`. Kết quả và ảnh UI nằm trong các log và thư mục `ui` tại đó; bộ kiểm tra nghiệp vụ mới dùng EF InMemory và SQL sinh offline. `tests/NhatTanHRM.Tests/AuthorizationV2/FeatureUiPreview.cs` là fixture Razor RAM tùy chọn `--serve-feature-ui` tại `127.0.0.1:6063`, không chạy Program ứng dụng, không kết nối SQL hoặc Worker; script `browser-feature-ui.py` chặn mọi HTTP nghiệp vụ bằng phản hồi mẫu. Các kiểm tra này không thay nghiệm thu ghi/đồng thời SQL bằng tài khoản thực.

Kết quả đợt này: **484** kiểm tra Authorization V2/nghiệp vụ mới (RAM, không mở SQL), **83** kiểm tra xếp lịch, **150** kiểm tra chấm công và **46** kiểm tra Razor/trình duyệt tại 1366px/390px. Đã đối chiếu HRM_DB sau nâng cấp: **0 pending migration**. Tệp đính kèm thử chỉ nằm dưới thư mục artifact và đã xóa; không tạo tin/lịch/nhân viên thử trong HRM_DB.

**Chưa commit/push đợt này, chưa publish Production và chưa nạp vào web thật.** Sau khi nạp lại ứng dụng bằng F5 cần cấu hình các quyền/người duyệt nêu trên và nghiệm thu một lịch nháp, một lần xác nhận/công khai, khóa cấp 1 và bản tin theo người nhận thật.

## Sinh trắc học theo thiết bị và camera — 07–08/12/2026

Đã áp migration `20261207163941_AddDeviceEmployeeIdentity` lên HRM_DB (87 migration history), thêm reservation ID theo từng máy với UNIQUE/RowVersion, khóa cấp ID và xác minh chủ sở hữu trước khi ghi. Giữ nguyên 106 ánh xạ chung cũ và dữ liệu nhân sự/sinh trắc học/sự kiện. Bổ sung đồng bộ thông tin nhân viên độc lập, camera/tải ảnh JPEG/PNG, trạng thái/lỗi/thử lại theo máy và xử lý tên không dấu. Xem mục mới đầu [EMPLOYEE_BIOMETRICS.md](EMPLOYEE_BIOMETRICS.md) để biết chi tiết kiểm chứng và quy trình nghiệm thu phần cứng. Bản build tại `artifacts/biometric-device-identity`; chưa đổi Web/Worker đang chạy, chưa publish hoặc push. Người dùng yêu cầu bỏ qua kiểm thử chấm công; các bộ hồi quy khác chạy offline/RAM, không ghi dữ liệu thử vào HRM_DB.

## Nhập nhân sự và người thân — 07/12/2026

- Đã áp migration `20261207155900_AddEmployeeRelativeBirthDate` lên HRM_DB: số điện thoại người thân được phép để trống, thêm ngày sinh dạng `dd/MM/yyyy` hoặc chỉ `yyyy`. Không chỉnh các migration đã áp. HRM_DB hiện có 86 migration history.
- Đổi nhãn “Liên hệ khẩn cấp” thành “Người thân”; giữ nguyên bảng, collection và FieldKey cũ. Thêm/sửa nhân viên, hồ sơ của tôi và duyệt thay đổi cùng hỗ trợ ngày sinh mới; JSON yêu cầu cũ không có ngày sinh vẫn được đọc, không xóa ngày sinh đã có khi duyệt.
- Theo chỉ đạo người dùng, chỉ nhập tab “Danh sách nhân sự”: 126 nhân viên, 39 chức vụ, 164 người thân, 27 học vấn, 9 ngân hàng, 14 BHXH; giữ Nguyễn Như Hoàng sẵn có. Vĩnh Ngọc 2 → Vĩnh Thanh, Đông Trù 3 → Love Hotel; thêm CN0016 Biệt Thự. Không tạo tài khoản khi nhập. Giá trị không hợp lệ hoặc thiếu trường bắt buộc bị bỏ qua, không tự đoán ngày/CCCD/email.
- Xóa hai nhóm vai trò Admin và Hành chính nhân sự theo chỉ đạo; hai nhóm không có thành viên. Giữ IT, SuperAdmin, Trưởng bộ phận và 44 phân quyền mặc định. Ghi audit V2 và tăng phiên bản policy.
- Đối chiếu `cct11.xlsx`: 118 ID, đã gán 106 nhân viên (105 ánh xạ mới và giữ nguyên ID6 của Nguyễn Như Hoàng). Người dùng xác nhận ID49 → Hoàng Thị Minh Trang, ID145 → Vàng Thị Ghến (Hương), ID197 → Mai Xuân Kiên. 12 ID còn lại chưa có hồ sơ khớp, không tự tạo hoặc gán đoán. Ánh xạ mới hiệu lực từ 01/11/2026 giờ Việt Nam; gắn lại 6.807 lượt chấm công chưa có nhân viên trong khoảng hiệu lực, có audit và resolution, không thêm/xóa hay đổi nội dung chấm công gốc. Không tạo ánh xạ đang hoạt động thứ hai cho cùng nhân viên để giữ tương thích sinh trắc học.
- Gộp nút xem/sửa/xóa chi nhánh vào cột Thao tác; nút Sinh trắc học nằm cạnh Xem chấm công và mở đúng tab theo quyền.
- Kiểm chứng: build Release không lỗi/cảnh báo; 18 kiểm tra ngày sinh offline; kiểm tra trình duyệt bằng dữ liệu RAM cho thêm/xóa/đánh lại chỉ số người thân, điện thoại tùy chọn, ngày/năm sinh, POST từ chối ngày không hợp lệ và hàng nút chi nhánh. Không ghi dữ liệu thử vào SQL hoặc gọi thiết bị. Chạy lại F5 để nạp DLL mới trên phiên Visual Studio hiện có; không thay Web/Worker Production.

## Sinh trắc học nhân viên — nhánh thử 07/12/2026

Đang triển khai vân tay/khuôn mặt và tự đồng bộ mọi máy sau khi lưu trên `test/isup-biometric`. Migration `20261207123215_AddEmployeeBiometrics` **đã áp HRM_DB ngày 07/12/2026 theo xác nhận người dùng**, kiểm lại không còn pending. Theo chỉ đạo mới dùng cổng7660/7191: Web thử thật **https://localhost:7191**, Worker mới dùng **CMS7660/Alarm7661**, đầy đủ nhận chấm công/lịch sử; đã xác nhận các máy kết nối lại. Worker cách ly17660 và Web5086 đã dừng. Không merge main hoặc thay Web Production7190. Preview localhost5084 chỉ dùng RAM mô phỏng. Luồng thu/ghi/đọc lại trên thiết bị thật chưa nghiệm thu, đang chẩn đoán probe MCCTEST. Tab Sinh trắc học cần quyền mới; không tự cấp quyền cho vai trò/tài khoản cũ. Đọc [EMPLOYEE_BIOMETRICS.md](EMPLOYEE_BIOMETRICS.md) để biết phạm vi quyền, mã hóa, endpoint và kết quả kiểm tra; không dùng hướng dẫn main lịch sử dưới đây để merge nhánh thử này.

## Dashboard điều hành — 07/12/2026

Đã triển khai backend/frontend `/ExecutiveDashboard`, bảy nhóm dữ liệu AJAX, chín KPI, biểu đồ, so sánh cơ sở, tổng hợp báo cáo Workspace, cảnh báo và bố cục riêng tài khoản. Phạm vi/quyền nguồn được kiểm tại backend bằng Authorization V2; không tự cấp grants. Migration `20261207101742_AddExecutiveDashboardPermissions` chỉ thêm tám quyền và bảy phụ thuộc, đã áp HRM_DB. Không có dữ liệu nghiệp vụ thử, publish, commit hoặc push trong đợt này.

Chi tiết nguồn số liệu, giới hạn, phép kiểm và địa chỉ bản Development tại [EXECUTIVE_DASHBOARD.md](EXECUTIVE_DASHBOARD.md). Bản mới chạy localhost5062, tách khỏi phiên Development trước ở5059 và website/Worker Production.

## Ứng tuyển công khai và quên mật khẩu qua email — 07/12/2026

- Người ngoài ứng tuyển tại `/tuyen-dung`, không cần tài khoản. Trang dùng bố cục riêng và cùng bốn tab, học vấn động, địa chỉ, kiểm tệp và pipeline lưu của tuyển dụng hiện có. Máy chủ cố định trạng thái Mới, ngày tiếp nhận theo giờ Việt Nam, nguồn Ứng tuyển trực tuyến; whitelist binding loại ID/trạng thái/nguồn/ngày và đường dẫn tệp. Thành công chuyển tới `/tuyen-dung/da-gui`, không trả ID hoặc hồ sơ riêng tư. Trang quản lý có liên kết mở biểu mẫu để chia sẻ.
- Chỉ năm declaration mới của CandidateApplicants được công khai rõ ràng trong registry + AllowAnonymous: Apply GET/POST, ApplicationSubmitted GET, ApplicationUnits GET và ApplicationConvert GET. Hai endpoint địa chỉ chỉ trả danh mục địa lý có sẵn. Danh sách, sửa/xóa, chi tiết, Excel, CV và ảnh ứng viên vẫn giữ quyền nội bộ. Không cấp thêm grants hoặc áp migration.
- Quên mật khẩu nằm ở trang đăng nhập: `/Account/ForgotPassword` → `/Account/VerifyPasswordOtp` → `/Account/RecoverPassword`. Chỉ tài khoản đang hoạt động, không bị khóa và có email hợp lệ mới nhận OTP. Tài khoản không có email phải bổ sung email qua quản trị viên hoặc dùng cấp lại mật khẩu theo quyền hiện có. Phản hồi công khai không xác nhận tài khoản/email nào tồn tại.
- OTP ngẫu nhiên 6 chữ số, hết hạn 10 phút, tối đa 5 lần sai, gửi lại cách 1 phút và tối đa 3 lần/giờ/tài khoản; có rate limit theo IP. Trạng thái mã hóa bằng Data Protection trong `AspNetUserTokens` hiện có; cookie HttpOnly/SameSiteStrict chỉ chứa ticket được bảo vệ, không đặt OTP/token/username trên URL. OTP đúng cấp quyền đặt lại 5 phút, chỉ sử dụng một lần. Đổi email/security stamp hoặc vô hiệu hóa/khóa tài khoản làm mã không dùng được. Đặt mật khẩu qua Identity + audit trong transaction; SecurityStamp vô hiệu hóa các phiên cũ, không tự đăng nhập sau khôi phục.
- Người dùng chọn địa chỉ gửi **hnnhattan@gmail.com**, tên hiển thị **HN Nhật Tân**. Thông số SMTP và App Password nằm trong User Secrets của Development, không nằm trong Git. Đã xác thực SMTP Gmail qua STARTTLS/cổng587 thành công, không gửi email trong phép kiểm. App Password đã từng được người dùng gửi trong chat; đã khuyến nghị thu hồi/tạo lại và nhập bằng script trên máy.
- Cấu hình/đổi App Password an toàn: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/Configure-RecoveryGmail.ps1`. Script đọc SecureString không echo, giữ các cấu hình khác, chỉ ghi User Secrets; ExecutionPolicy chỉ áp dụng process chạy script. Khởi động lại Development sau cấu hình. Khóa cấu hình: `Email:Smtp:Host`, `Port`, `UserName`, `Password`, `FromAddress`, `FromName`. Production cần cấu hình tương ứng trong nguồn bí mật của Production sau khi được phép triển khai; không tự chép User Secrets hay publish trong đợt này.
- Kiểm tra: **391** kiểm tra Authorization V2 offline đạt (gồm 24 kiểm tra tuyển dụng và 33 kiểm tra OTP/Identity/SMTP options bằng RAM). Build Release đạt 0 lỗi/0 cảnh báo. **28** kiểm tra Edge tuyển dụng công khai và **20** kiểm tra HTTP/UI khôi phục đạt trên desktop/mobile; kiểm CSRF, endpoint nội bộ vẫn bị chặn, địa chỉ công khai, validation, file sai, ticket giả và không lộ mật khẩu trong response. Thành công gửi ứng tuyển của browser là response stub; tạo hồ sơ/đổi mật khẩu thành công chỉ kiểm bằng EF InMemory, không ghi dữ liệu thử vào HRM_DB.
- Development Release hiện chạy **https://localhost:7192 / http://localhost:5059**, PID **37304** khi kiểm cuối, dùng `artifacts/calendar-build/bin/NhatTanHRM/release/NhatTanHRM.dll`. Đã khởi động lại sau cấu hình Gmail và xác nhận nút gửi OTP được bật. Không thay website/Worker Production; PID phải được kiểm lại trước khi thao tác.
- Giới hạn: chưa gửi email OTP thật tới tài khoản, chưa đổi mật khẩu/hồ sơ thật hoặc kiểm tranh chấp ghi SQL hai phiên. SMTP authentication thành công không thay thế kiểm nhận thư thực tế. Không ghi mã OTP/App Password/Identity token/mật khẩu vào audit hoặc log. Log/ảnh cục bộ tại `artifacts/work-ui/public-recruitment/`, `password-recovery/` và `public-recovery-offline.log`, không đưa lên Git.

## Tiếp tục đợt modal/email/lịch — 07/12/2026

Đã tiếp tục từ bàn giao bên dưới, giữ toàn bộ thay đổi đang có và quyền commit/push `main`. Không thêm/áp migration, không tạo dữ liệu nghiệp vụ thử, không publish Production hoặc sửa Worker.

- Hoàn thiện giải trình chấm công sau gửi mở chi tiết qua modal chung; khi đóng trong lúc gửi, phản hồi đến muộn không mở lại modal hoặc cài handler mở lại ở lần đóng sau. Giữ FormData, upload và CSRF; chặn gửi lặp trong lúc chờ và sau xác nhận đã lưu. Lỗi tải lại lịch sau khi gửi không bật lại nút gửi.
- Đề nghị thay đổi hồ sơ sau gửi mở `MyProfile/RequestDetails` trong modal; giữ kiểm sở hữu ở action chi tiết và luồng MVC danh sách khi mở trang đầy đủ.
- Theo yêu cầu bổ sung, thống nhất chữ modal: nội dung/nhãn/ô nhập/nút/bảng **13px**, tiêu đề **15px**, Arial. CSS chung áp dụng modal Bootstrap và hộp thoại chi tiết công việc hiện có; giữ cỡ chữ đồng nhất giữa các phân hệ và desktop/mobile.
- Modal bản ghi dùng một tiêu đề ở thanh trên và một nút X; loại tiêu đề trang/nút quay lại trùng khỏi fragment, bỏ footer Đóng và làm phẳng card bao biểu mẫu. Giữ các nút nghiệp vụ, tab và nhóm dữ liệu bên trong. Trang MVC đầy đủ vẫn giữ bố cục riêng.
- Bản kiểm Release hiện chạy tại **https://localhost:7192 / http://localhost:5059**, PID **34716**, DLL `artifacts/calendar-build/bin/NhatTanHRM/release/NhatTanHRM.dll`. Cổng7191/5058 được phiên Visual Studio `src/NhatTanHRM.Web/bin/Debug/net10.0/NhatTanHRM.exe` PID20132 chiếm trong lúc làm; không dừng phiên đó. Phép đo font trên Release riêng xác nhận13px/15px cho modal bản ghi và lương ở1366px/390px. PID phải được kiểm lại trước khi thao tác.
- Ánh xạ sự kiện chấm công sau lưu mở `Attendance/EventDetails`; chi tiết kiểm `AttendanceEvents.View` và phạm vi sự kiện ở máy chủ, có thông tin thiết bị, nhân viên, thời điểm và trạng thái. Registry/manifest dùng quyền xem đã có. Lọc ID trước projection SQL. Không đổi nghiệp vụ ánh xạ.
- Thiết lập lương sau lưu chuyển sang chi tiết chỉ đọc trong modal hiện có, có nút sửa theo quyền; tải lại chi tiết không tự mở modal mà người dùng đã đóng. Giữ decimal dạng chuỗi, phiên bản và công thức. Bổ sung vùng AJAX cho mẫu lịch, học vấn, loại nghỉ và mẫu lương; bổ sung liên kết chi tiết ở các danh sách liên quan.
- Kiểm trình duyệt: `browser_record_modals.py` đạt **20** kiểm tra HTTP giả lập (desktop/mobile, validation giữ tệp, CSRF, save→Details→Edit, 403, đóng khi đang lưu và giải trình); `browser_schedule_tasks.py` đạt **36** kiểm tra Razor/JS RAM (tiêu đề trong ô lịch, tối đa 3 tiêu đề, mở modal chi tiết hiện có, chọn ngày AJAX, responsive/quyền); `browser_salary_format.py` đạt **15** kiểm tra RAM (decimal chính xác và save→readonly→edit).
- Đọc localhost thật: `live_account_ajax_checks.py` đạt **74** kiểm tra; `live_record_modal_checks.py` đạt **47** trên Release cổng5059, gồm 14 form GET modal, 6 chi tiết từ bản ghi sẵn có, chi tiết sự kiện chấm công thực thi SQL theo scope, 4 tab ứng viên/học vấn động/upload desktop/mobile. Script modal chặn POST nghiệp vụ sau đăng nhập. Không có bản ghi chỉnh sửa phù hợp để kiểm chi tiết loại hợp đồng, mẫu lịch và mẫu lương trong lần này; không tạo dữ liệu để lấp khoảng trống.
- Đã rà cú pháp JavaScript thay đổi bằng Node và `git diff --check`. Các log/JSON ở `artifacts/work-ui/`, `artifacts/schedule-tasks-ui/` và `artifacts/payroll-ui/` là đầu ra cục bộ, không đưa dữ liệu nhân sự lên Git.
- Kiểm offline trên mã tiếp tục: **334** Authorization V2 đạt; Payroll đạt **68** kiểm tra lõi và **53** kiểm tra schema/workflow/authorization/history/Excel, cùng kiểm PDF tiếng Việt nhiều trang bằng RAM. Không mở kết nối SQL trong các bộ này. Build ứng dụng Release đạt **0 lỗi/0 cảnh báo**; lần restore fixture lương riêng có cảnh báo NU1900 do không truy cập được nguồn vulnerability NuGet.

Giới hạn: các POST thành công trong fixture là phản hồi RAM, không chứng minh ghi/concurrency SQL, thay email/mật khẩu thật, duyệt hồ sơ hoặc nghiệp vụ lương thật. Chưa nghiệm thu từng tổ hợp tạo/sửa/chi tiết cho mọi phân hệ; giữ nguyên các giới hạn tiền lương trong `PAYROLL_HANDOFF.md`. Không coi kết quả giao diện là nghiệm thu toàn bộ phân hệ.

## Bàn giao mới nhất theo yêu cầu dừng — 07/12/2026

**Đọc mục này trước các mốc lịch sử phía dưới.** Người dùng yêu cầu bàn giao vì còn 4% hạn mức. Dừng triển khai tại đây; đợt modal/email/lịch hiện tại còn dang dở, chưa nghiệm thu, chưa commit/push. Ước lượng tiến độ gần nhất đã báo là khoảng **70%**, không phải tỷ lệ nghiệm thu hoặc kết quả đo tự động.

### Git, build và bản đang chạy

- Nhánh `main`; commit cuối `adcc759` — `Apply attendance closing filters automatically through AJAX`, đã đẩy trước đợt này. Nhiều tệp sửa/thêm chưa commit trong working tree đều thuộc đợt đang làm; không reset/xóa hoặc ghi đè chúng. Xem `git status --short` và `git diff` trước khi tiếp tục.
- Người dùng đã cho phép **sau khi làm xong đẩy toàn bộ thay đổi trong phạm vi lên git/main**; quyền này thay thế chỉ đạo cũ không commit/push. Chưa hoàn tất nên chưa đẩy đợt hiện tại. Không publish Production.
- **Build mã mới nhất vừa đạt Release: 0 lỗi, 0 cảnh báo** bằng `dotnet build src/NhatTanHRM.Web/NhatTanHRM.csproj -c Release --artifacts-path artifacts/calendar-build --no-restore -p:UseSharedCompilation=false -v minimal`. Build thành công không đồng nghĩa các luồng nghiệp vụ đã được kiểm đủ.
- Localhost do agent khởi động vẫn là **bản Debug cũ một phần**, PID **9684**, DLL `artifacts/calendar-build/bin/NhatTanHRM/debug/NhatTanHRM.dll`, content root `NhatTanHRM`, cổng `https://localhost:7191;http://localhost:5058`. **Chưa restart sang Release vừa build**, nên chưa có đủ email/tab ứng viên/lịch mới trên localhost này. Các PID localhost ghi ở các mục cũ là lịch sử.
- Khi kiểm cuối còn process `NhatTanHRM.exe` PID **32136** từ `src/NhatTanHRM.Web/bin/Debug/net10.0` (có thể do Visual Studio); chưa xác minh cổng, không tự dừng. Production PID **32328** chạy từ `%LOCALAPPDATA%/NhatTanHRM/Production`, cổng7190; ISUP Worker PID **1420**. Không dừng/sửa hai process Production. Luôn kiểm lại command line/cổng vì PID có thể đổi.
- Dùng đầu ra `artifacts/calendar-build` tránh DLL mặc định bị Visual Studio khóa; không build đè cấu hình đang được host sử dụng. Chỉ restart đúng process Development đã xác minh. Không tạo database, backup, seed, dữ liệu nghiệp vụ thử hoặc chạy công cụ activation/backfill cũ.
- Đợt này không thêm migration. Migration quyền mật khẩu `20261207070227_AddAccountPasswordPermissions` đã áp theo xác nhận riêng của người dùng ở đợt trước; không áp lại hoặc tự thêm migration.

### Yêu cầu đang tiếp tục

1. Tất cả luồng tạo/sửa/chi tiết bản ghi chuyển modal AJAX; tạo hoặc sửa xong mở chi tiết, từ chi tiết sửa được theo quyền; đóng bằng click ngoài; giữ trang, tab, bộ lọc. Tái sử dụng modal công việc/chuyên biệt hiện có, không viết lại phân hệ.
2. Hồ sơ của tôi có nút tự đổi mật khẩu theo `Accounts.ChangeOwnPassword`; SuperAdmin mặc định theo engine, tài khoản khác cần cấp quyền, không tự grant cho Employee. Cấp lại mật khẩu tài khoản nằm trong Sửa tài khoản.
3. Email nhân viên/hồ sơ và tài khoản liên kết ánh xạ hai chiều, gồm lúc duyệt thay đổi hồ sơ; giữ Identity normalization, kiểm trùng, transaction, security stamp và audit.
4. Thêm/sửa hồ sơ ứng tuyển chia bốn tab, giữ toàn bộ trường/upload/học vấn động.
5. Lịch của tôi hiển thị tiêu đề công việc trong từng ngày; nhấn tiêu đề mở modal chi tiết công việc hiện có; ngày vẫn chọn qua AJAX, giữ quyền và quy tắc ngày.

### Mã đã viết nhưng chưa nghiệm thu toàn bộ

- Hạ tầng modal: `wwwroot/js/record-modal.js`, `ui-lifecycle.js`, `record-modal.css`, `_ViewStart.cshtml`, `_RecordModalLayout.cshtml`, `_Layout.cshtml`; GET header `X-Record-Modal: 1`, POST FormData/CSRF, giữ file đã chọn khi server trả validation, nạp script theo vòng đời fragment, mở Details sau JSON/redirect thành công. `ajax-lists.js` nhận `record-saved` để cập nhật vùng danh sách tại chỗ. Không coi danh sách route hỗ trợ là bằng chứng mọi màn hình đã chuyển hoàn chỉnh.
- `Services/RecordModalNavigation.cs` trả JSON điều hướng Details cho request modal, giữ fallback MVC; ViewModel/Shared `RecordDetails` và các controller partial mới `RecordDetailsControllers.cs`, `ScheduleRecordDetailsControllers.cs`, `AdditionalRecordDetailsControllers.cs` bổ sung chi tiết chỉ đọc cho nhân viên, tổ chức, loại hợp đồng, tài khoản, ngày lễ, ca/mẫu lịch, thiết bị/ánh xạ và loại nghỉ. Employee.Details tái sử dụng `_EmployeeRecord.cshtml` tách từ Hồ sơ của tôi.
- Create/Edit các module chính đã nối `RecordSaved`; bổ sung route mapping/manifest Authorization V2 cho endpoint mới. `AuthorizationV2.RoleDetails` đi qua cơ chế SuperAdmin riêng, không thêm vào registry legacy. Nút Thông tin nhóm cạnh Xem ma trận mở chi tiết nhóm, có Sửa theo quyền.
- Script biểu mẫu nhân viên/địa chỉ/học vấn/tài liệu/ứng viên/tăng ca/lịch/lương được đổi sang `AppForms.register` để khởi tạo lại khi mở fragment, tránh chỉ chạy DOMContentLoaded. Xóa tài liệu nhân viên trong modal gửi AJAX và giữ phần form chưa lưu.
- Email: `EmployeeAccountEmailService.cs`, đăng ký Program, tích hợp AccountManagement Create/Edit, Employee.Edit và EmployeeChangeRequestFinalApprovalService. Có `_AccountEmailMap.cshtml` + `account-email.js` điền email theo nhân viên được chọn. Đã SELECT chỉ đọc HRM_DB thấy **4 tài khoản liên kết, 0 email khác nhau** tại thời điểm kiểm; không chạy backfill. Chưa nghiệm thu ghi/concurrency SQL thật.
- Ứng viên: `CandidateApplicants/_Form.cshtml` có các tab Thông tin ứng tuyển, Hồ sơ cá nhân, Học vấn, Tài liệu và ghi chú; lifecycle mở tab có lỗi validation. Chưa kiểm đủ trình duyệt upload/validation sau thay đổi mới nhất.
- Lịch: `PersonalScheduleTasks.CalendarQuery/LoadCalendar` dùng cùng nguồn quyền hiện có, tổng hợp giới hạn bằng UNION ALL theo ngày, lấy tối đa4 tiêu đề/ngày để hiện3 và Xem thêm; không N+1 hoặc tải toàn bộ công việc. `MyScheduleController`, VM, Index/_Tasks, work-schedule.css và work-management.js gắn `.wm-open-detail` vào host chi tiết sẵn có ngoài vùng AJAX. Tài khoản admin thử hiện không gắn nhân viên nên MySchedule vẫn bị chặn đúng nghiệp vụ; không nới quyền để test.
- PayrollTemplates có Details readonly; PayrollComponents bổ sung MVC Edit/Details, SaveComponent trả id để chuyển chi tiết, Index bỏ modal cũ. `payroll-setup.js`/`payroll-settlement.js` và `workspaces.js` đang tích hợp vòng đời/refresh modal; chưa nghiệm thu các luồng ghi. Xem thêm đầu PAYROLL_HANDOFF.md.

### Kết quả kiểm tra thực tế và giới hạn

- Bộ console offline `NhatTanHRM.AuthorizationV2Tests` lần gần nhất đạt **334 kiểm tra**, log `artifacts/work-ui/record-modal-email-tests.log`; gồm18 kiểm tra email bằng EF InMemory/UserManager và3 kiểm tra calendar SQL translation. Không mở kết nối SQL trong bộ này. Package EF InMemory10.0.0 chỉ thêm ở test project, không tạo SQL database.
- **334 là kết quả trước một số chỉnh sửa cuối** (bao gồm một phần PayrollComponents và thứ tự ngoài CalendarQuery); chưa chạy lại toàn bộ test sau build mới nhất. Build Release mới nhất đã thành công như trên.
- Trước đó đã kiểm GET modal trên localhost cho7 form Create chính (nhân viên, hợp đồng, ứng viên, loại hợp đồng, phòng ban, chức vụ, tài khoản), không thấy lỗi JS ở lần kiểm đó; chưa chứng minh thành công POST/Details cho mã mới nhất.
- Chốt công đã hoàn tất ở commit `adcc759`:25 kiểm tra đọc localhost thật +48 kiểm tra trình duyệt RAM. Các kết quả74/15/13 hoặc báo cáo/lương ở mốc cũ chỉ áp dụng phiên bản và phạm vi ghi rõ tại mốc đó, không tự cộng thành nghiệm thu đợt mới.
- Không gửi POST tạo nhân viên/hợp đồng/ứng viên, đổi email/mật khẩu hoặc ghi lương vào HRM_DB để test; không có dữ liệu giả. Chưa kiểm đủ responsive, upload, đóng khi request đang chạy, lỗi403/validation và chuyển Create/Edit→Details cho tất cả module.

### Thứ tự tiếp tục cụ thể

1. Đọc diff, rà scope/registry endpoint mới và vòng đời script modal. Chạy lại334 kiểm tra trên mã mới nhất; kiểm script bằng Node. Build đã đạt nhưng chưa đủ nghiệm thu.
2. Rà những đường còn thiếu: `personal-attendance.js` hiện gửi giải trình xong **đóng modal**, chưa chuyển Details; `Attendance.Resolve` vẫn redirect Events, chưa có EventDetails readonly; một số modal lương đặc thù vẫn đóng/refresh thay vì saved→readonly Details. Không sửa công thức lương hoặc cơ chế duyệt khi nối giao diện.
3. Kiểm vùng `data-ajax-region` và nút Details của các danh sách bổ sung (ca/mẫu lịch/ngày lễ/loại nghỉ/mẫu lương/học vấn...). Hiện `record-saved` chỉ refresh vùng được khai báo; bảo đảm thêm/sửa xong danh sách nền cập nhật. Rà còn `location.reload`, các liên kết ngoài allowlist và các trang cấu hình chuyên biệt để phân biệt bản ghi CRUD với màn hình cấu hình.
4. Restart đúng localhost Development sang Release vừa build sau khi xác minh process/cổng; không chạm Production/Worker/process VS không rõ. Chạy kiểm đọc thật các GET Create/Edit/Details và quyền; dùng fixture RAM/intercept POST để kiểm tương tác tạo/sửa thành công mà không ghi dữ liệu giả vào HRM_DB. Ghi rõ kiểm client stub khác nghiệm thu ghi SQL.
5. Mở rộng `tools/work-ui/browser_schedule_tasks.py`/preview cho tiêu đề lịch, click mở modal, chọn ngày không reload, desktop/mobile. Preview `tools/work-ui/preview/Program.cs` đã chỉnh fixture, cần build/chạy lại; không phải dữ liệu HRM_DB. Lần trước preview port5076 đã dừng.
6. Kiểm ứng viên4tab, file giữ khi lỗi, học vấn động, modal ngoài click, sửa từ chi tiết, lỗi quyền/mạng/race. Cập nhật test `live_account_ajax_checks.py` vì nút Thông tin nhóm nay trỏ RoleDetails thay EditRole. Kiểm email2chiều/duyệt hồ sơ bằng test RAM, cân nhắc race/transaction SQL trong review; không tuyên bố đã nghiệm thu ghi thật.
7. Cập nhật kết quả thực tế và giới hạn vào tài liệu; `git diff --check`, fetch/review nhánh rồi commit/push `main` theo quyền đã có **khi hoàn tất**. Không publish Production. Các giới hạn tiền lương riêng trong PAYROLL_HANDOFF.md vẫn phải được ghi rõ, không coi UI xong là toàn phân hệ xong.

Lệnh kiểm tra offline: `dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/calendar-build -p:UseSharedCompilation=false -- --suite authorization`. Không chạy build đè DLL Release nếu đang host cấu hình đó; đổi cấu hình/đầu ra hoặc dừng đúng host Development trước. Trình duyệt kiểm bằng Python Playwright cài trong `artifacts/tools/python-playwright`, Edge headless; tài khoản thử lấy từ UserSecrets, không in thông tin đăng nhập vào log/tài liệu. Dùng apply_patch cho tiếng Việt; Python gửi qua stdin PowerShell từng làm hỏng dấu thành `?`, tránh thao tác thay chuỗi Unicode bằng cách đó.

## Chốt công: tự động lọc AJAX — 07/12/2026

- Sửa thiếu sót của đợt AJAX trước: Chốt công mới chỉ gọi AJAX sau khi bấm Áp dụng, còn nhân viên/phòng ban/bất thường chỉ lọc tại chỗ. Tất cả trường nay cùng một form GET; chọn tháng/năm/chi nhánh/trạng thái/phòng ban/bất thường tự gửi AJAX, tìm nhân viên gửi sau 350 ms. Giữ nút Áp dụng làm thao tác chủ động và hỗ trợ Enter.
- URL giữ toàn bộ điều kiện, Back nạp lại bằng AJAX; giữ từ khóa, focus/caret, chi nhánh thu gọn và modal hiện có. Hủy yêu cầu cũ khi gõ tiếp; response cũ không ghi đè kết quả mới. Lỗi quyền/kết nối giữ bảng hiện tại. Bộ lọc phát sinh trong lúc lưu nghiệp vụ được chờ tới khi lưu xong, không trộn tháng/phiên bản giữa request GET và POST.
- Không thay phạm vi quyền, dữ liệu, công thức hoặc ý nghĩa gửi duyệt/xuất Excel toàn chi nhánh. Endpoint Index vẫn nạp nguồn được cấp quyền như trước; các điều kiện nhân viên/phòng ban/bất thường chỉ thay tập dòng hiển thị sau response, không thay dữ liệu kiểm duyệt toàn chi nhánh.
- Build Release: 0 lỗi/0 cảnh báo. `tools/work-ui/live_closing_ajax_checks.py`: **25** kiểm tra localhost thật đạt, xác nhận cả 7 trường phát GET AJAX không cần Áp dụng, Back, mobile, lỗi 403 và response cũ. `tools/work-ui/browser_closing_filters.py`: **48** kiểm tra Razor/JS RAM desktop/mobile đạt, giữ lọc dấu tiếng Việt, metadata snapshot, chọn dòng và chi tiết/ngữ nghĩa bất thường. Không gửi POST nghiệp vụ lên HRM_DB; không thêm migration.
- Localhost mới nhất chạy Release `artifacts/calendar-build/bin/NhatTanHRM/release/NhatTanHRM.dll`, PID **14928**, Development, cổng 7191/5058. Mốc này thay thế PID 34792 bên dưới; không thay website/Worker Production.

## Quyền mật khẩu, AJAX và các lỗi biểu mẫu — 07/12/2026

- Nhóm vai trò: nút **Thông tin nhóm** nằm ngay cạnh **Xem ma trận** trong danh sách; bỏ nút trùng trong trang ma trận. Giữ nguyên endpoint và quyền SuperAdmin.
- Mật khẩu: **Cấp lại mật khẩu** nằm trong trang **Sửa tài khoản**, dùng quyền mới `Accounts.ResetPassword` và phụ thuộc `Accounts.View`. Tự đổi mật khẩu qua biểu tượng chìa khóa trên topbar dùng quyền riêng `Accounts.ChangeOwnPassword`. SuperAdmin được xác minh có quyền mặc định; tài khoản khác phải được cấp theo vai trò hoặc tài khoản. Hai quyền không tham gia quyền mặc định chung (`DefaultEligible=false`); không tự tạo grant.
- Cấp lại mật khẩu dùng token Identity chỉ tồn tại phía máy chủ, kiểm phạm vi tài khoản, bảo vệ SuperAdmin/nhân viên được bảo vệ, ConcurrencyStamp, POST/CSRF và lý do. Không dùng luồng cấp lại để đổi mật khẩu của chính mình. Thay mật khẩu và audit nằm trong cùng transaction; audit không ghi mật khẩu, hash hoặc token. Tự đổi yêu cầu mật khẩu hiện tại, giữ phiên đang sử dụng qua RefreshSignIn; SecurityStamp mới vô hiệu hóa các phiên cũ.
- Đã áp `20261207070227_AddAccountPasswordPermissions` vào HRM_DB **sau xác nhận riêng của người dùng**: thêm hai dòng danh mục quyền và một quan hệ phụ thuộc, không đổi cấu trúc bảng hoặc cấp quyền. Chỉ migration này pending trước khi áp; không publish Production hoặc khởi động lại Worker/website Production.
- Notifications: hiển thị trực tiếp từng `_NotificationItem` theo thứ tự danh sách hiện hành, không còn tiêu đề nhóm/dropdown gộp nhiều thông báo. Giữ khối thống kê bên phải, bộ lọc, số đếm, phân trang, đọc/ghim/xóa và CSRF.
- Chốt công: bỏ **Hiện cột tổng hợp** và các cột phụ `ac-extra`; giữ cột **Tổng công**, các ngày, dữ liệu, công thức và Excel hiện hành.
- Lỗi form thêm ứng viên/hợp đồng: TagHelper trước đây kiểm POST khi chỉ đang vẽ form chưa có chi nhánh/nhân viên nên ẩn cả form. Chỉ phần hiển thị hai form Create sử dụng policy GET với đúng quyền Create; request POST thật vẫn kiểm toàn bộ đối tượng và scope. Bổ sung jQuery trước thư viện validation trong partial dùng chung, bỏ hai chỗ nạp trùng; sửa lỗi JavaScript validation trên form hợp đồng/tài khoản/mật khẩu.
- Tìm kiếm/lọc dữ liệu dùng lại `ajax-lists.js`: bổ sung vùng AJAX cho danh mục, nhân viên, hợp đồng, tài khoản/nhóm vai trò, dữ liệu/ánh xạ chấm công, địa chỉ, số dư phép, phiếu lương, thiết lập/thanh toán/tổng quan/báo cáo lương và báo cáo tăng ca. Bốn danh mục Chi nhánh/Phòng ban/Chức vụ/Loại hợp đồng lọc keyword tại SQL thay vì ẩn dòng trong trình duyệt. Trang công việc/báo cáo công việc/lịch/chốt công giữ các pipeline AJAX chuyên biệt hiện có.
- Cơ chế chung giữ URL và Back, phân trang, focus, bộ lọc, modal Bootstrap và file nhập đã chọn; hủy request cũ, báo lỗi quyền/kết nối tại chỗ, không thay kết quả khi request thất bại. Lọc GET không gửi thao tác lưu; nút xuất/tạo/sửa và POST nghiệp vụ giữ luồng riêng. Bộ lọc chọn người, menu và nội dung đã tải vẫn lọc tại chỗ khi không cần truy vấn dữ liệu mới. Không đổi công thức hoặc scope nghiệp vụ.
- Kiểm tra: `NhatTanHRM.AuthorizationV2Tests` đạt **313** kiểm tra offline; gồm 13 kiểm tra UserManager/Identity trong RAM, quyền mới, migration chỉ ghi catalog, default eligibility, và policy hiển thị form. `tools/work-ui/browser_ajax_lists.py` đạt **15** kiểm tra trình duyệt với response RAM, gồm giữ file nhập, lỗi 403, Back và không điều hướng trang. Không đổi mật khẩu tài khoản thật hoặc tạo dữ liệu nghiệp vụ để test.
- `tools/work-ui/live_account_ajax_checks.py` đạt **74** kiểm tra chỉ đọc trên localhost thật: form thêm ứng viên/hợp đồng hiện đầy đủ và giữ POST/CSRF/upload; AJAX các danh sách/báo cáo; quyền xem phiếu lương của admin không gắn nhân viên vẫn bị chặn; vị trí nút cấp lại mật khẩu; token cạnh tranh và trường mật khẩu; Notifications đơn lẻ; Chốt công; responsive và không có lỗi JavaScript. Chưa nghiệm thu bằng POST đổi mật khẩu tài khoản thật hoặc tài khoản nhân viên xem phiếu lương; kiểm tra này không thay thế nghiệm thu ghi SQL của tiền lương. Ảnh/log tại `artifacts/work-ui/account-ajax-live/`, `account-ajax-live.log` và `account-security-offline.log`.
- Mã đã build Debug/Release thành công. Localhost mới nhất chạy **Debug**, PID kiểm cuối **34792**, `artifacts/calendar-build/bin/NhatTanHRM/debug/NhatTanHRM.dll`, Development, cổng 7191/5058. Mốc này thay thế các PID bên dưới. Production PID 32328 và Worker PID 1420 giữ nguyên phiên chạy; chỉ áp migration quyền đã được chấp thuận riêng. Tiếp tục commit/push main theo chỉ đạo người dùng.

## Nhập tiền lương và bố cục Notifications — 07/12/2026

- Thiết lập lương: tiền lương tháng hiển thị dấu phẩy phân cách hàng nghìn ngay khi nhập, ví dụ `10,000,000`. Định dạng bằng chuỗi để giữ nguyên phần thập phân và số lớn; payload gửi decimal dạng chuỗi bỏ dấu phẩy, không chuyển qua JavaScript Number. Đơn giá xem trước đọc số chưa phân cách; lương âm/văn bản sai vẫn bị chặn. Giữ thao tác chèn/xóa giữa chuỗi, kể cả sát dấu phẩy.
- Notifications: chuyển khối Nhóm thông báo/tổng chưa đọc sang bên phải bộ lọc và danh sách trên desktop. Giữ nguyên nguồn dữ liệu, số đếm, lọc, phân trang và thao tác đọc/ghim/xóa; mobile xếp theo chiều dọc, không tràn trang.
- Build Release 0 lỗi/0 cảnh báo. `tools/payroll-preview/browser_salary_format.py` đạt 13 kiểm tra UI/payload, bao gồm decimal vượt JavaScript safe integer, số 0, số âm, caret và mobile; chỉ dùng fixture RAM, không ghi lương/HRM_DB. Bố cục Notifications được kiểm đọc trên MVC localhost thật, không gửi POST nghiệp vụ.
- Localhost hiện chạy Release `artifacts/calendar-build/bin/NhatTanHRM/release/NhatTanHRM.dll`, PID kiểm cuối **27668**, Development, cổng 7191/5058. Mốc này thay thế PID 11864 bên dưới. Không apply migration/cập nhật Production hoặc ISUP Worker; tiếp tục commit/push `main` theo chỉ đạo đã có.

## Báo cáo công việc và xuất bảng cá nhân — 07/12/2026

Yêu cầu mới: nâng cấp Báo cáo công việc đồng thời với Quản lý công việc; bổ sung Xuất Excel vào bảng Công việc của tôi. Sau khi hoàn tất kiểm tra, người dùng **đã yêu cầu commit toàn bộ thay đổi trong phạm vi công việc và đẩy lên `origin/main`**. Chỉ đạo này thay thế các dòng “không commit/push” của các mốc bàn giao trước; không cho phép publish/cập nhật Production.

### Chức năng và kiến trúc

- `/WorkReports` đổi tên thành **Báo cáo công việc**, riêng biệt với `/WorkManagement`; bốn tab Tổng quan (mặc định cho cấu hình mới), Tiến độ, Kết quả và nghiệm thu, Báo cáo chi tiết. Giữ tương thích liên kết cũ `panel=overview/report` và chế độ `personal/workspace/management`.
- Thanh công cụ gọn: kỳ báo cáo, chi nhánh, panel nâng cao, so sánh kỳ, tùy chỉnh, chọn sheet Excel, làm mới. Bộ lọc có chip; công thức, mẫu số, giới hạn chuyển vào thông tin cạnh chỉ số và Hướng dẫn đọc báo cáo.
- Chỉ tải dữ liệu của tab/nhóm chỉ số/biểu đồ đang bật. Tổng hợp tại SQL; bảng tổng hợp và danh sách công việc phân trang riêng. Biểu đồ đối tượng hiển thị tối đa 20 đối tượng, bảng chi tiết vẫn có đầy đủ đối tượng. Các widget cùng chiều tổng hợp dùng lại kết quả trong request.
- Tái sử dụng modal và luồng thao tác của MyWork qua `ManagedReportDetails`; kiểm lại nguồn báo cáo trước khi mở, giữ nguồn personal/workspace/management khi đi qua công việc con/dependency. Khả năng chỉnh sửa vẫn theo quyền nghiệp vụ hiện có.
- Dùng chung `WorkTaskTimeStatistics` cho công thức quá hạn/sắp hạn/đúng-trễ hạn, `WorkAnalyticsCalendar` cho bucket ngày/tuần/tháng/quý/năm, `WorkCharts` cho Chart.js, `WorkAnalyticsLinks.Query` cho liên kết và `WorkDashboardPreferences` cho lưu cấu hình. Giữ công thức lá/nghiệm thu đặc thù ở `WorkspaceReportQuery`.
- Cấu hình báo cáo nằm trong thuộc tính JSON `report` của cột `WorkUserPreferences.ManagementDashboardJson` đã có; không thêm bảng/cột/migration. Khi lưu Quản lý công việc giữ nguyên phần `report`, và ngược lại. Hai trang có layout độc lập, cùng dùng RowVersion hiện có; xung đột giữa hai phiên/trang trả 409, không ghi đè âm thầm. Tổng JSON bị chặn ở 16.000 ký tự.
- `/MyWork/Export` dùng **chính pipeline lọc của Index trước phân trang**, gồm vai trò, nguồn, nhóm, từ khóa, người phụ trách/người giao, khoảng ngày, trạng thái, ưu tiên, nhãn, trạng thái/trường tùy chỉnh, không deadline và phạm vi lịch. Liên kết nút xuất mang bộ lọc đã giải quyết, không tự lấy lại giá trị saved filter đã được người dùng xóa. File xuất toàn bộ tập phù hợp, tối đa 10.000 dòng, giữ thứ tự danh sách và tên trạng thái/ưu tiên tùy chỉnh.
- Xuất bảng cá nhân yêu cầu `PersonalWorkTasks.View` và quyền `PersonalWorkTasks.Export` đã có, cùng capability Report/Export của từng nguồn. Không ngầm cấp grant. Kiểm nguồn ngay cả khi rỗng; nếu quyền/dữ liệu thay đổi trong lúc xuất thì từ chối thay vì tạo file thiếu dòng. Không auto-start/chuyển trạng thái task khi xuất; có audit sự kiện xuất. Nút nằm trong vùng được thay bằng AJAX nên cập nhật theo bộ lọc.

### 19 công thức cũ được giữ nguyên

Nguồn trước hết phải thỏa scope tổ chức, membership, quyền xem, quyền báo cáo và privacy. `Leaf` được xác định trên **nguồn được phép xem trước mọi bộ lọc báo cáo**; không biến cha thành lá vì con không khớp bộ lọc, không tiết lộ con ngoài quyền.

| Chỉ số | Công thức / mẫu số giữ nguyên |
| --- | --- |
| Tổng bản ghi | Mỗi WorkTask phù hợp bộ lọc tính một lần, gồm cha và con. |
| Việc lá | Không có con thuộc nguồn được phép xem trước bộ lọc. |
| Khối lượng lá đang mở | Lá có trạng thái khác Completed và Cancelled. |
| Tiến độ TB việc lá | AVG Progress chỉ trên việc lá; không cộng tiến độ cha. |
| Hoàn thành | Status = Completed; 100% không thay trạng thái nghiệp vụ. |
| Đến hạn trong 7 ngày | DueAt từ mốc VN đến mốc VN + 7 ngày, gồm hai đầu; loại Completed/Cancelled. |
| Quá hạn | DueAt < mốc VN; loại Completed/Cancelled, null không quá hạn. |
| Hoàn thành đúng hạn | Completed, đủ CompletedAt/CompletedDueAt, CompletedAt UTC + 7 <= deadline snapshot. |
| Hoàn thành trễ | Cùng điều kiện dữ liệu, CompletedAt UTC + 7 > deadline snapshot. |
| Thiếu dữ liệu hạn hoàn tất | Completed nhưng không phân loại được đúng hạn/trễ; không lấy DueAt hiện tại thay snapshot thiếu. |
| Thời gian lịch TB | AVG DATEDIFF(minute, CreatedAtUtc, CompletedAt) trên lá Completed có mốc hợp lệ, CompletedAt >= CreatedAtUtc; UI chia 60 ra giờ. |
| Số mẫu thời gian | Số việc lá thỏa điều kiện thời gian ở trên; không đưa thiếu mốc/âm vào mẫu số. |
| Hoàn thành có kết quả | Completed và Result khác null, khác chuỗi rỗng; giữ quy tắc whitespace cũ, không ép kết quả bắt buộc. |
| Lượt gửi nghiệm thu | Mọi WorkTaskReview của các task trong tập lọc, không đổi thành lọc riêng ngày gửi/quyết định. |
| Lượt chấp nhận | Accepted = true và ReviewedAtUtc khác null. |
| Lượt trả lại | Accepted = false và ReviewedAtUtc khác null. |
| Lượt đang chờ | ReviewedAtUtc = null. |
| Điểm TB / 5 | AVG Rating chỉ trên lượt chấp nhận đã quyết định, Rating 1–5. |
| Lượt có điểm hợp lệ | Số lượt thuộc mẫu số điểm ở trên; thiếu/chưa chấm không thành 0. |

### Chỉ số bổ sung và giới hạn lịch sử

- Có kết quả/chưa có kết quả và tỷ lệ trong số task Completed; số task DISTINCT đã gửi/được chấp nhận/từng bị trả lại; lượt TB = tổng lượt / DISTINCT task đã gửi. Drilldown trả task duy nhất, không yêu cầu số dòng bằng số lượt.
- Tỷ lệ lượt chấp nhận = Accepted / (Accepted + Reworked); không đưa Pending vào mẫu số, không có mẫu hiển thị —. Phân bố điểm 1–5 và điểm TB theo thời gian/nhân viên/chi nhánh/không gian chỉ lấy lượt chấp nhận có điểm hợp lệ; biểu đồ thời gian đi kèm số mẫu.
- **Tỷ lệ chấp nhận ngay lần đầu chưa đủ chứng cứ**: schema cũ không có số vòng hoặc xác nhận lịch sử đầy đủ. Không coi lượt sớm nhất còn lưu là lần đầu thực tế; chỉ số để — và giải thích rõ. Không backfill/suy đoán lịch sử.
- Biểu đồ thời gian dùng ngày tạo, lần hoàn tất hiện hành hoặc ngày quyết định có điểm theo VN. Không dựng lịch sử backlog/tiến độ từ trạng thái hiện tại; mở lại có thể làm task ra khỏi tập hoàn thành hiện hành. Thời gian từ lúc giao và giờ làm thực tế chưa đủ nguồn nên không tính. Không gắn với KPI/lương/thưởng.
- So sánh tháng/quý/năm trước hoặc hai khoảng tùy chỉnh dùng cùng công thức, nguồn và cơ sở ngày. Chỉ so sánh các cohort theo mốc ngày đang lưu; chỉ số trạng thái mở/tiến độ tại quá khứ không có snapshot nên không so sánh. So sánh số tuyệt đối có chênh lệch và % thay đổi; tỷ lệ dùng điểm phần trăm. Kỳ trước = 0 hoặc thiếu mẫu không chia cho 0/hiển thị vô hạn.
- Excel chỉ tạo các sheet đã chọn và có quyền, không cắt thầm quá 10.000 dòng. Ghi kỳ, cơ sở ngày, bộ lọc, thời điểm, công thức và giới hạn. Chuỗi nghiệp vụ luôn là text, không thành formula/hyperlink. Nút xuất MyWork có sheet bộ lọc riêng và audit; kiểm thử đọc không tự tạo audit xuất thật trong HRM_DB.

### File và cách kiểm tra

- Bản hoàn tất đợt này chạy **Debug** tại `artifacts/calendar-build/bin/NhatTanHRM/debug/NhatTanHRM.dll`, Development, `https://localhost:7191` / `http://localhost:5058`, PID kiểm cuối **11864**. Thay thế mốc Release/PID 9572 bên dưới; kiểm lại command line/port trước mọi lần khởi động lại.
- Kiểm cuối: build 0 lỗi/0 cảnh báo; **1.875** kiểm tra Workspace và **283** kiểm tra Authorization offline đạt. **24** mẫu đọc báo cáo thật (16 lượt tab và 8 lượt so sánh), đối chiếu 19 chỉ số/Excel và chỉ số chung hai trang đạt; không ghi HRM_DB. **25** kiểm tra UI Báo cáo, **23** UI Dashboard, kiểm nút/filter/download/từ chối xuất MyWork và mobile đạt. Sau thay localhost, smoke đăng nhập/CSRF và **32** kiểm tra trình duyệt Dashboard/phân quyền thật đạt.
- Dataset kiểm đọc hiện có 0–8 công việc theo nguồn; thời gian tab gồm cả truy vấn làm nóng nằm khoảng 0,04–1,65 giây, không suy rộng thành cam kết tải lớn. Chưa nghiệm thu concurrency hai phiên trên SQL/HTTP thật hoặc audit xuất thật bằng cách tạo giao dịch thử trong HRM_DB. Không tạo dữ liệu giả/cấp grant để lấp các khoảng nghiệm thu này.
- Controller: `WorkReportsController.cs`, `.Analytics.cs`, `MyWorkController.ManagedDetails.cs`, `.Export.cs`; endpoint template/resolver/manifest hiện có thêm đúng các action, không tạo framework kiểm chứng mới.
- Query/service/DTO: `WorkspaceReportQuery`, `WorkReportAnalysisService`, `WorkTaskTimeStatistics`, `WorkAnalyticsCalendar`, `WorkReportLayout`, `WorkDashboardPreferences`, `WorkspaceReportExcel`, `WorkTaskListExcel`, `WorkspaceReportModels`, `WorkReportAnalyticsModels`.
- Giao diện: `Views/WorkReports/*`, `Views/MyWork/_ExportListButton.cshtml`, `wwwroot/js/work-reports.js`, `work-charts.js`, `work-analytics.js`, `wwwroot/css/work-reports.css`.
- Offline: `WorkspaceReportChecks` cũ cùng `WorkReportAnalyticsChecks` mới; kiểm công thức, leaf trước filter, review nhiều lượt/điểm thiếu/sai, scope, SQL translation, JSON hai trang độc lập, zero-base comparison, Excel text và quyền xuất MyWork.
- Đọc thật: `dotnet artifacts/calendar-build/bin/NhatTanHRM.Tests/debug/NhatTanHRM.Tests.dll --suite workspace --read-only-work-reports`. Chỉ SELECT HRM_DB với các tài khoản đang có quyền, đối chiếu đủ 19 chỉ số, bốn tab, so sánh kỳ, Excel trong RAM và các chỉ số chung với Quản lý công việc khi nguồn/clock giống nhau. Không cấp quyền/tạo dữ liệu để làm test đạt.
- UI: `tools/work-ui/browser_work_reports.py`, `browser_mywork_export.py`, `browser_work_analytics.py`; fixture RAM dùng các task kiểm thử đã có, không phải dữ liệu/nghiệp vụ giả trong ứng dụng thật. Kết quả fixture không chứng minh ghi SQL, concurrency HTTP thật hoặc audit xuất thật.
- Log/ảnh đợt này ở `artifacts/work-ui/reports-*`, `reports-ui/`, `mywork-export-ui/`. Không đưa artifact nhân sự, thông tin bí mật hoặc dữ liệu HRM_DB lên Git. Không apply migration, tạo DB, sao lưu, sửa ISUP Worker hoặc cập nhật Production.

## Tiếp tục theo yêu cầu người dùng — 07/12/2026

Người dùng đã yêu cầu chạy tiếp sau bàn giao. Mục này thay thế trạng thái dừng ở phần lịch sử bên dưới; không coi toàn bộ Dashboard và tiền lương đã nghiệm thu chỉ từ các kết quả kiểm tra từng phần.

- Đã nối modal Quản lý công việc cho SuperAdmin không liên kết nhân viên bằng projection công khai riêng, không tạo danh tính nhân viên giả. Query lọc công việc con và dependency theo cùng scope công khai; không dựng cây qua cha bị ẩn. Không cho sửa, tải tệp, xuất báo cáo hay thao tác nghiệp vụ. Lịch sử JSON và báo cáo tổng hợp từ công việc khác không thuộc projection này; giao diện có giải thích rõ. Giá trị báo cáo nhập trực tiếp trên công việc công khai vẫn được đọc.
- Đã hiển thị banner phạm vi giám sát; ẩn lựa chọn công việc lưu trữ đối với observer. Các tài khoản có nhân viên tiếp tục dùng ACL/scope hiện có.
- Đã bỏ “V2” khỏi tiêu đề, nhãn và aria-label giao diện phân quyền/sidebar, sửa thông báo xác nhận xóa nhóm bị mất dấu. Giữ tên kỹ thuật, route và cơ chế phân quyền hiện hành.
- Kiểm trình duyệt phát hiện hộp tùy chỉnh không lưu được do độ rộng mặc định 155 px không hợp lệ với `step=10`; đã đổi bước nhập thành 1 px đúng với ràng buộc backend. Biểu đồ tròn rỗng không vẽ số 0 đè lên thông báo không có dữ liệu.
- Tiền lương: đã sửa `PaymentPage` bỏ sót bộ lọc chi nhánh sau kiểm quyền; danh sách và xuất đối soát dùng chung query đã lọc, giữ chi nhánh khi đổi tháng/năm. Gom sổ giao dịch theo nhân viên/kỳ thay vì quét lại toàn bộ từng dòng. Đã giải thích rõ tổng bảng lương không thay đổi theo tìm kiếm/lọc lỗi cục bộ. Chi tiết và tồn đọng tại [PAYROLL_HANDOFF.md](PAYROLL_HANDOFF.md).

### Bản localhost và kiểm chứng đợt tiếp tục

- Localhost đã thay bản Debug cũ bằng **Release mới** tại `artifacts/calendar-build/bin/NhatTanHRM/release/NhatTanHRM.dll`, Development, content root `NhatTanHRM`, `https://localhost:7191` / `http://localhost:5058`; PID lúc cập nhật **9572**. Luôn kiểm command line/port trước khi dừng hoặc khởi động lại; không dùng PID lịch sử để dừng mù.
- Build website và các project kiểm tra Release đạt 0 lỗi/0 cảnh báo sau khi hoàn tất. Đã gặp khóa DLL khi rebuild bản đang chạy, xử lý bằng dừng đúng host Development rồi build và chạy lại; không tác động Production/Worker.
- 283 kiểm tra Authorization và 1.836 Workspace offline đạt. Tiền lương đạt 68 kiểm tra lõi, 53 kiểm tra schema/workflow/quyền/lịch sử/Excel (gồm 5 kiểm tra mới cho lọc thanh toán) và kiểm sinh PDF bằng RAM. Log tại `artifacts/work-ui/analytics-tests.log`, `workspace-resume-tests.log`, `payroll-resume-tests.log`, `payroll-resume-build.log`.
- 16 lượt đọc Dashboard trên HRM_DB đạt, bao gồm tài khoản không liên kết nhân viên; đối chiếu bốn tab, số liệu và quyền thao tác. Không ghi dữ liệu nghiệp vụ. Observer hiện có 0 công việc công khai phù hợp; không coi đây là kiểm chứng HTTP modal với bản ghi công khai thật. Danh sách có dữ liệu vẫn khoảng 1,2–1,6 giây trong đợt đo, chưa kết luận đạt mục tiêu hiệu năng.
- Đã đạt smoke đăng nhập/CSRF/ranh giới nhân viên, 32 kiểm tra trình duyệt Dashboard/phân quyền thật và 50 kiểm tra đọc tiền lương thật. Script: `tools/Check-Website.py`, `tools/work-ui/live_work_analytics_checks.py`, `tools/payroll-preview/live_checks.py`. Không tạo bảng lương/giao dịch/task giả trong HRM_DB.
- Đã đạt **23 kiểm tra tương tác Dashboard RAM** bằng `tools/work-ui/browser_work_analytics.py`: widget, tab, phân trang, cây, độ rộng cột, lưu/reset cấu hình, xung đột phiên bản fixture và modal observer không có form nghiệp vụ. Artifact tại `artifacts/work-ui/analytics-ui`; fixture không chứng minh concurrency SQL hoặc luồng ghi HTTP thật. Preview 5076 đã dừng sau kiểm tra; localhost nghiệp vụ tiếp tục chạy.
- Không áp lại migration Dashboard hoặc thay schema; không seed/grant, sao lưu, commit/push hay publish Production. Production PID 32328 và ISUP Worker PID 1420 không bị dừng/thay đổi trong đợt này.

### Thứ tự còn tiếp tục

1. Đo/tối ưu danh sách Dashboard, kiểm kéo thả/widget trên dữ liệu nhiều nhóm và các trường hợp cập nhật thống kê sau thao tác của người có quyền. Modal công khai thật còn cần bản ghi công khai nghiệp vụ có sẵn; không tự tạo dữ liệu giả để nghiệm thu.
2. SaveDashboard/Export và xung đột hai phiên trên HTTP/SQL thật vẫn chưa nghiệm thu. Phân biệt kết quả fixture và kết quả ghi nghiệp vụ thật.
3. Tiếp tục các chức năng tiền lương còn thiếu trong `PAYROLL_HANDOFF.md`; chưa nghiệm thu toàn luồng tạo/tính/import/gửi duyệt hai cấp/chốt/phát hành/giải trình/thanh toán/đối soát. Không tự quyết chính sách phân bổ giữa tháng/nhiều chi nhánh hoặc thay dữ liệu Chốt công còn thiếu bằng 0.

## Bàn giao khi dừng theo yêu cầu người dùng — 07/12/2026

**Đã dừng triển khai. Không coi phân hệ Quản lý công việc mới, quyền xem của admin hoặc toàn bộ tiền lương là đã hoàn thành. Không tiếp tục tự sửa/build/deploy sau bàn giao nếu chưa có yêu cầu tiếp tục.** Phần này là trạng thái mới nhất; các kết quả triển khai theo ngày ở dưới là các mốc trước đó.

### 1. Trạng thái workspace và bản đang chạy

- Repo: `C:\Users\hoang\source\repos\NhatTanHRM`; branch `fix/workspace-ui`; HEAD lúc kiểm kê: `8b160296484ac679130458153166323eed74fabe`.
- Agent không tự commit/push. Một số file đã nằm trong HEAD hiện tại; không suy luận phạm vi công việc chỉ từ các file untracked và không hoàn nguyên thay đổi của người dùng.
- Localhost vẫn là **bản Debug cũ** tại `artifacts/calendar-build/bin/NhatTanHRM/debug/NhatTanHRM.dll`, PID **36232**, content root `NhatTanHRM`, Development, `https://localhost:7191` / `http://localhost:5058`. Bản này có MyWork mặc định Tuần này nhưng **chưa chạy giao diện Quản lý công việc mới và chưa chạy các sửa đổi admin mới nhất**. Đây là lý do ảnh người dùng vẫn còn “Nhóm vai trò V2” và chưa thấy kết quả mới.
- Log localhost: `artifacts/calendar-localhost.stdout.log`, `artifacts/calendar-localhost.stderr.log`.
- Preview công việc RAM cổng 5076 đã dừng. Preview tiền lương RAM cổng 5077, PID **28444**, còn chạy từ đợt trước; không phải website nghiệp vụ/Production.
- **Không đụng** Production PID **32328**, cổng 7190, tại `%LOCALAPPDATA%\NhatTanHRM\Production`; **không đụng ISUP Worker PID 1420**. Khi cần khởi động lại localhost sau này phải kiểm PID/command line mới, không dùng PID ghi trong tài liệu để dừng mù.
- Các thay đổi cuối về `SystemWorkObserver` **chưa build/kiểm thử**. Binary Release và các log PASS hiện có là mốc trước những sửa đổi cuối này.

### 2. Các yêu cầu đang dở, theo thứ tự cần xử lý khi tiếp tục

1. Hoàn thiện trang **Quản lý công việc** thành bốn tab: Tổng quan (mặc định), Tất cả công việc, Nhóm công việc, Nhân viên; Dashboard tương tác, bộ lọc chung, tùy chỉnh theo tài khoản và modal dùng chung.
2. Tài khoản được người dùng xác định chính xác là **`admin`**. Người dùng phản hồi tài khoản này vẫn chưa xem được công việc. Đã kiểm bằng SELECT: tài khoản SuperAdmin hiện không liên kết nhân viên; vai trò Admin chưa có tài khoản. Mục Quản lý công việc vốn đã có trong `SidebarServiceV2`; không cần thêm mục trùng hoặc tự cấp grant.
3. Đang chuyển từ phương án chỉ hiện hướng dẫn liên kết nhân viên sang **SuperAdmin không liên kết nhân viên được giám sát công việc chung công khai**, không tự mở công việc cá nhân/riêng tư/giới hạn và không cho thao tác nghiệp vụ. Phần này **mới sửa dở**; phải hoàn thiện, rà quyền và kiểm trực tiếp tài khoản admin trước khi báo đã sửa.
4. Yêu cầu mới nhất trước khi dừng: **bỏ chữ “V2” khỏi tên/tiêu đề/nhãn giao diện phân quyền và sidebar**. **Chưa thực hiện đổi nhãn.** Đã tìm thấy “Nhóm vai trò V2”, “Tạo nhóm vai trò V2”, aria-label sidebar và một số thông báo. Giữ tên kỹ thuật/namespace/bảng/quyền và route đang sử dụng nếu chỉ đổi nhãn; không đổi kiến trúc phân quyền vì yêu cầu giao diện. Controller thật ở `Controllers/AuthorizationV2/`, không phải một file controller tại thư mục gốc. Một lệnh rà nhãn Python bị lỗi encoding stdout cp1252; đặt `PYTHONIOENCODING=utf-8` nếu chạy lại.
5. **Tiền lương vẫn chưa nghiệm thu toàn bộ.** Phần bàn giao riêng đầy đủ ở `docs/PAYROLL_HANDOFF.md`; xem mục 7 dưới đây để biết các tồn đọng chính.

### 3. Quản lý công việc: phần đã viết

- `WorkTaskAnalyticsQuery`: scope trước lọc/tổng hợp, multi-filter, cấu trúc cha/con, role, trạng thái/ưu tiên/nhãn, thời gian tạo/deadline/hoàn thành, tiến độ, quá hạn và các bucket tuổi nợ. Dùng trạng thái nghiệp vụ, không coi 100% là hoàn thành. Thời gian tạo/hoàn thành UTC chuyển giờ Việt Nam; DueAt/CompletedDueAt là giờ Việt Nam.
- `WorkTaskAnalyticsService` cùng `.Data`/`.Export`: tổng hợp EF, dữ liệu từng tab, phân trang 25 dòng phù hợp; dòng cha ngữ cảnh không tính vào tổng; Excel theo quyền, scope và capability export của không gian; audit xuất dữ liệu.
- `WorkAnalyticsLayout`: 10 widget, bật/tắt, kích thước, thứ tự, thu gọn, cấu hình cột; JSON tối đa 16.000 ký tự; lưu riêng theo tài khoản vào trường mới của `WorkUserPreference`, dùng RowVersion hiện có, không ghi đè tùy chọn MyWork.
- `WorkManagementController`: Index, Details dùng trình dựng chi tiết MyWork qua `ManagedDetails` [NonAction], SaveDashboard POST+CSRF+RowVersion, Export; DeleteTask giữ nghiệp vụ lưu trữ cũ và thêm phản hồi AJAX.
- View mới `_Content`, `_Body`, `_Filters`, `_Dashboard`, `_TaskList`, `_AnalyticsTaskRow`, `_Groups`, `_Customize`; `Index` nạp CSS/JS riêng. `work-analytics.js/css` xử lý chart drilldown, lọc AJAX, lưu bố cục/tab, cây, menu, độ rộng/thứ tự cột. Đã tách `_WorkTaskDetailHost.cshtml` dùng chung và sử dụng lại partial chi tiết MyWork, không tạo modal chi tiết nghiệp vụ mới.
- Chart.js **4.5.1** đã tải về `wwwroot/lib/chartjs/chart.umd.min.js`, kèm `LICENSE.md` (MIT), chỉ nạp trong trang quản lý. Nguồn: npm/jsDelivr và LICENSE tag v4.5.1 của Chart.js. Có Doughnut, Line, Bar ngang xếp chồng; destroy chart khi refresh.
- Đã bổ sung đúng hai endpoint SaveDashboard/Export vào template và embedded `endpoint-manifest.json`; phải giữ manifest khớp MVC discovery.
- Mặc định đếm mỗi công việc thực tế một lần, gồm cha và con. Không tính mẫu/lần lặp chưa sinh. Chi nhánh công việc theo snapshot người phụ trách ở lần giao; không suy từ không gian chung. Nhân viên ở tab Nhân viên có thông tin tổ chức hiện tại.
- Không có mốc ngày giao độc lập tin cậy nên lựa chọn này đang vô hiệu hóa và giải thích rõ. Model bắt buộc một người phụ trách nên không dựng số liệu “chưa giao” giả.
- Đã phát hiện và sửa lỗi bộ lọc nâng cao ngày hoàn thành từng vô tình lọc mọi truy vấn thành chỉ các việc hoàn thành; đã có test chống hồi quy trong `WorkAnalyticsChecks`.
- Đã thêm xử lý dữ liệu hoàn thành thiếu chứng cứ: không tự coi thiếu snapshot deadline là hoàn thành không deadline nếu DueAt vẫn có giá trị. Sửa đổi cuối này chưa chạy lại toàn bộ test.

### 4. Điểm dang dở/không được bỏ sót trong mã hiện tại

**Admin / bảo mật:**

- `PermissionScopeSnapshot.SystemWorkObserver`, `PermissionService.V2`, `WorkTaskAnalyticsQuery.PublicWork/Allowed`, `WorkTaskAnalyticsService` và resolver đã được sửa dở cho chế độ SuperAdmin không có nhân viên chỉ xem công việc công khai trong không gian chung. Không có hồ sơ nhân viên giả hoặc grant mới được ghi DB.
- Resolver chỉ nới Index/Details/SaveDashboard cho SuperAdmin được xác minh. Export/Delete và các thao tác MyWork vẫn cần nhân viên hoạt động. Mutation filter đã thêm ngoại lệ cho đọc công khai/lưu tùy chọn cá nhân và bỏ gọi rollup khi không có task bị chạm. **Các thay đổi này chưa build/kiểm lại.**
- **`MyWorkController.RenderDetails` vẫn lấy CurrentEmployeeId và trả Forbid khi null. `GetWorkspace` vẫn lấy theo membership nhân viên.** Vì vậy luồng modal cho admin không có nhân viên chưa được nối hoàn chỉnh dù query observer đã được thêm. Không dùng ID nhân viên giả hoặc liên kết admin với người bất kỳ để vượt bước này.
- `MyWorkController.ManagedDetails`/các helper metadata/report cần rà tiếp theo actor đọc công khai, không truy vấn hoặc lộ thành viên/tên dependency/công việc riêng tư ngoài quyền. Các chức năng chỉnh sửa chỉ hiện khi người dùng có quyền thực sự; read-only observer không được có nút nghiệp vụ.
- `WorkAnalyticsPage.SystemObserver` đã có nhưng **chưa hiển thị banner giải thích phạm vi công khai**. Phải trình bày rõ dữ liệu nào admin đang xem, không báo số liệu 0 thay cho lỗi cấu hình/quyền.
- `EmployeeLinkRequired.cshtml` còn là fallback; cần xác định đúng lúc dùng sau khi hoàn thiện observer.

**Test/đồng bộ:**

- `WorkAnalyticsChecks` đang còn assertion theo phương án cũ `WorkManagementSetupLanding` và SaveDashboard bị chặn cho admin không có nhân viên. Phải cập nhật theo thiết kế cuối, đồng thời thêm kiểm tra public được đọc, private/restricted/personal không được đọc, mutation vẫn bị chặn.
- `tools/Check-Website.py` cũng còn chờ marker `data-work-management-setup` ở admin; phải sửa theo hành vi cuối, không sửa test chỉ để che lỗi quyền.
- Chưa kiểm đầy đủ tương tác mới trên trình duyệt: lưu/reset/sắp widget, kéo cột/đổi rộng, drilldown từng loại chart, phân trang/cây, modal giữ tab/bộ lọc và cập nhật thống kê sau sửa task. Preview đã render được nhưng ảnh đầu còn phản ánh lỗi lọc trước khi sửa, **không dùng ảnh đầu làm nghiệm thu bản cuối**.
- Chưa nghiệm thu SaveDashboard/Export trên HTTP/SQL thật hoặc xung đột hai phiên. Không tạo đơn/task/giao dịch giả trong HRM_DB để thử.
- Truy vấn danh sách trước tối ưu mất khoảng 1,9–3,1 giây dù chỉ 0–8 task. Đã sửa traversal tổ tiên thành đọc ID/FK rồi áp ACL một lần, bỏ truy vấn khi rỗng; **chưa đo lại sau tối ưu**. Cần bảo đảm không gắn ngữ cảnh qua cha bị ẩn và không đếm trùng khi phân trang.
- `IncludeEmptyEmployees` còn materialize các nhóm thống kê trước khi gộp nhân viên 0 task; cần đánh giá với số lượng thực tế và tối ưu nếu lớn.
- Có thể cần rà lại tên ưu tiên tùy chỉnh trùng nhau giữa nhiều không gian, khả năng đọc biểu đồ nhiều nhóm và các bộ lọc đơn lẻ/chip còn thiếu. Không suy diễn những phần mới viết là đã đủ toàn bộ yêu cầu.

### 5. Database và các xác nhận đã có

Đã kiểm SELECT lịch sử HRM_DB tại lúc bàn giao. Các migration sau **đã áp dụng**, có xác nhận của người dùng ở những lượt tương ứng:

- Tiền lương: `20261206160445_AddPayrollSetup`, `20261206164444_AddPayrollBatches`, `20261206171510_AddPayrollSettlement`, `20261206172629_AddPayrollImportAndRounding`.
- Yêu cầu hủy công việc: `20261207033724_AddWorkTaskCancellationRequests` — mở rộng hai check constraint cho Kind=4.
- Dashboard quản lý: **`20261207043313_AddWorkManagementDashboardPreference`** — chỉ thêm nullable `ManagementDashboardJson` vào `WorkUserPreferences`. Không được áp lại hoặc sửa migration lịch sử này như thể chưa áp.

Không tự rollback, xóa dữ liệu, seed/cấp grant, tạo DB hay sao lưu. Đợt Quản lý công việc này **chưa publish Production**. Các thay đổi auth/observer hiện tại mới ở mã nguồn, không phải xác nhận cập nhật bản chạy.

### 6. Bằng chứng kiểm tra và lệnh dành cho người tiếp tục

- Mốc Release trước sửa observer cuối: build 0 lỗi/0 cảnh báo; **278** kiểm tra Authorization đạt. Log: `artifacts/work-ui/analytics-build.log`, `analytics-tests.log`. **Không chứng minh mã hiện tại đã đạt.**
- Đã chạy SELECT thực tế 12 lượt (4 tab trên 3 tài khoản có quyền), đối chiếu tổng/trạng thái/chi nhánh/timeline drilldown với danh sách; không ghi dữ liệu nghiệp vụ. Log: `artifacts/work-ui/analytics-real-read.log`. Thống kê/group/nhân viên khoảng 40–166 ms ở lượt ấm; danh sách còn chậm như đã nêu.
- Mốc trước nâng cấp mới: 242 kiểm tra Authorization và 1.836 Workspace đạt; giao diện MyWork/tổng quan ngày trước đã kiểm desktop/mobile. Đây là mốc hồi quy cần giữ, không phải số test xác nhận Dashboard mới.
- Preview RAM ở `tools/work-ui/preview`; model fixture `WorkAnalyticsFixture.cs`. Dùng Razor thật, không đăng ký DbContext/nghiệp vụ thật. Test UI không chứng minh ghi SQL/quyền thực tế.
- Khi **được yêu cầu tiếp tục**, build Release vì localhost đang khóa DLL Debug; dùng `-p:UseSharedCompilation=false` để tránh compiler server treo. Chỉ copy/rebuild test refs sau khi website DLL tương ứng đã cập nhật.

```powershell
dotnet build tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/calendar-build --no-restore -p:UseSharedCompilation=false -v minimal
dotnet artifacts/calendar-build/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite authorization
dotnet build tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/calendar-build --no-restore -p:BuildProjectReferences=false -p:UseSharedCompilation=false -v minimal
dotnet artifacts/calendar-build/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite workspace
dotnet artifacts/calendar-build/bin/NhatTanHRM.Tests/release/NhatTanHRM.Tests.dll --suite workspace --read-only-work-analytics
dotnet build tools/work-ui/preview -c Release --artifacts-path artifacts/calendar-build --no-restore -p:BuildProjectReferences=false -p:UseSharedCompilation=false -v minimal
```

Lệnh có `--read-only-work-analytics` chỉ SELECT trên HRM_DB hiện có. Không dùng nhầm các test/controller MyWork có thể tự chuyển trạng thái khi đọc. Sau khi build/check đúng, chỉ thay bản chạy localhost, rồi kiểm `admin`, nhãn phân quyền và các quyền ngoài phạm vi. Không tự publish, commit/push hoặc dừng Production/Worker.

### 7. Toàn bộ tồn đọng từ các phần trước

- **Tiền lương:** chưa nghiệm thu luồng tạo/tính/nhập thưởng-khấu trừ/gửi duyệt hai cấp/thu hồi/mở lại/phát hành/thanh toán trên SQL/HTTP thật; chưa chứng minh concurrency và toàn bộ phân quyền qua giao diện. Chưa đủ tính năng bảng tính nâng cao, thiết lập lương inline/bulk lần đầu, sao chép chủ động dữ liệu kỳ trước, báo cáo biến động/lịch sử tăng lương chuyên biệt. Phạm vi bảng lương quản trị hiện theo cả chi nhánh, chưa hoàn thiện phòng ban/bản thân. Cần rà tổng chi nhánh khi đang lọc, projection thanh toán/phiếu lương/báo cáo và hiệu năng thực tế. Chi tiết tại `PAYROLL_HANDOFF.md`.
- **Nghiệp vụ tiền lương chưa thống nhất:** phân bổ công yêu cầu khi thay đổi giữa tháng và phân bổ lương đa chi nhánh; vẫn phải chặn khi chưa có quy tắc. Một số biến giờ làm/OT/nghỉ không lương chưa có nguồn Chốt công tin cậy; không tự điền 0. Thuế, bảo hiểm, thưởng/khấu trừ vẫn nhập tay theo phạm vi đã thống nhất.
- **Công việc hiện có:** deadline theo vai trò, yêu cầu hủy/gia hạn/chuyển giao và thông báo đã được triển khai ở mốc trước; chưa nghiệm thu gửi/duyệt/push thực tế bằng dữ liệu thật và hai phiên đồng thời. Cần giữ nguyên các kiểm tra CSRF, RowVersion, snapshot nguồn và workflow.
- **MyWork/lịch:** mặc định Tuần này và 20 preset đã triển khai; công việc không ngày chỉ thuộc khoảng chứa hôm nay; hoàn thành cắt theo ngày thực tế; quick create mặc định bắt đầu hôm nay. Các sửa hover “+ Công việc con”, menu bên phải, mô tả/tiến độ rộng, WorkspaceVersion nullable có điều kiện và đóng menu ngoài/Escape cần giữ khi sửa modal chung.
- **Script cũ:** `browser_redesign.py` có bước chờ điều hướng URL không còn phù hợp AJAX và từng timeout; không tuyên bố toàn bộ script cũ PASS. Các script `browser_task_forms.py`, `browser_schedule_tasks.py` là mốc riêng đã chạy trước.
- Không có thay đổi nào được phép làm lại máy tính công, sửa dữ liệu chấm công gốc, ISUP Worker/HTTP Push, hoặc tự mở quyền xem tiền lương/công việc riêng tư chỉ vì vai trò quản trị.

### 8. Điểm vào mã nguồn cần đọc khi tiếp tục

- `Controllers/WorkManagementController.cs`; `Controllers/MyWorkController.ManagedDetails.cs`; `MyWorkController.cs` (RenderDetails/GetWorkspace); các partial Reports/Metadata.
- `Services/WorkTaskAnalyticsQuery.cs`; `WorkTaskAnalyticsService.cs`, `.Data.cs`, `.Export.cs`; `WorkAnalyticsLayout.cs`, `WorkAnalyticsLinks.cs`; `Models/ViewModels/WorkAnalyticsModels.cs`.
- `Services/PermissionService.cs`, `.V2.cs`; `WorkWorkspaceMutationFilter.cs`; `Services/AuthorizationV2/Endpoints/EndpointResourceResolverV2.cs`, `.Business.cs`, registry và `endpoint-manifest.json`.
- `Views/WorkManagement/*`, `Views/Shared/_WorkTaskDetailHost.cshtml`, `wwwroot/js/work-analytics.js`, `wwwroot/css/work-analytics.css`; common `work-management.js` và MyWork detail views.
- Nhãn cần bỏ V2: `Views/AuthorizationV2/*`, `Controllers/AuthorizationV2/*`, `Services/AuthorizationV2/AuthorizationAdministrationV2.cs`, `.Roles.cs`, `AuthorizationAdministrationDisplayV2.cs` và `_SidebarV2.cshtml` (aria-label). Không thay hàng loạt identifier/namespace chỉ để bỏ chữ trên giao diện.
- `tests/NhatTanHRM.Tests/AuthorizationV2/WorkAnalyticsChecks.cs`; `tests/NhatTanHRM.Tests/Workspace/WorkAnalyticsReadOnlyChecks.cs`; `tools/Check-Website.py`; `tools/work-ui/preview`.

---

Quy trình hiện hành: **Viết code → Build → Update-Database nếu cần → F5.**

Ngày 07/12/2026 — deadline, yêu cầu công việc và tổng quan cá nhân:

- Người tạo được đổi deadline trực tiếp kể cả khi đang thực hiện. Người được giao không được đổi qua Edit (kể cả trước khi bắt đầu), mà gửi yêu cầu gia hạn; chỉ người tạo đủ quyền được duyệt. Công việc đã kết thúc/chờ nghiệm thu vẫn cần mở lại/trả lại trước khi chỉnh; yêu cầu đang chờ vẫn phải xử lý trước khi đổi dữ liệu gốc. Kiểm tra tại service và bộ phân giải endpoint, không chỉ khóa ô giao diện.
- Bổ sung `WorkOperationalKind.Cancel=4` vào luồng vận hành hiện có: người được giao đề nghị hủy, người tạo duyệt; người tạo vẫn hủy trực tiếp. Dùng quyền Progress và ACL hiện có, CSRF, task/request RowVersion, transaction và lịch sử. Không tạo workflow mới. Migration `20261207033724_AddWorkTaskCancellationRequests` chỉ mở rộng hai check constraint, đã áp HRM_DB theo xác nhận riêng của người dùng; kiểm không còn pending. Chưa publish Production trong đợt này.
- Gia hạn/chuyển giao/hủy/mở lại gửi thông báo có tên loại yêu cầu đến người có quyền duyệt và quyền hộp thư. Thông báo yêu cầu duyệt luôn giữ trong hộp thư kể cả khi tắt thông báo workflow tùy chọn; push vẫn tuân theo thiết lập cá nhân. Event key chống trùng, lưu cùng transaction nghiệp vụ.
- “Yêu cầu của tôi” chỉ lấy yêu cầu do chính nhân viên gửi đang chờ: hồ sơ, nghỉ, tăng ca, giải trình, vận hành công việc, nghiệm thu; thêm đề nghị chốt công/bảng lương khi còn quyền xem đúng chi nhánh. Không trộn hàng chờ người khác gửi cho mình duyệt. Hiển thị đầy đủ trong vùng cuộn, có số lượng và liên kết theo loại; không còn giới hạn bốn yêu cầu hồ sơ gần nhất.
- MyWork mặc định chọn Tuần này khi chưa có khoảng ngày được chọn/lưu; bỏ dropdown trạng thái và sắp xếp “Hạn gần nhất”; giữ các thẻ thống kê trạng thái. Khoảng Từ ngày–Đến ngày tính giao với thời gian thực hiện, bao gồm ngày cuối, cắt theo ngày hoàn thành thực tế. Việc không có ngày chỉ thuộc các khoảng chứa hôm nay. Lựa chọn nhanh dùng ngày Việt Nam, tuần thứ Hai–Chủ nhật; 3/7 ngày trước không gồm hôm nay, 30 ngày gần nhất gồm hôm nay, 3/7 ngày tới bắt đầu ngày mai. Có tuần/tháng/quý/năm trước hoặc hiện tại, tháng sau, tuần sau; Tất cả thời gian xóa khoảng lọc. Chỉnh ngày thủ công chuyển Tùy chọn. Backend dùng chung `WorkTaskDateRange`, lọc SQL trước phân trang; lưu bộ lọc và giữ khoảng ngày khi đổi chế độ hoặc điều hướng lịch, không reload toàn trang.
- Kiểm tra: 242 kiểm tra backend Authorization V2 (bao gồm quyền sở hữu yêu cầu, deadline và biên khoảng ngày), 1.836 kiểm tra Workspace; không ghi SQL nghiệp vụ trong các suite này. Giao diện Razor thật với dữ liệu RAM được kiểm desktop 1366/mobile 390: nút yêu cầu/duyệt theo vai trò, liên kết tổng quan, preset cập nhật hai ngày qua AJAX, sửa khoảng sai và chuyển chế độ giữ lọc. Đã đọc tổng quan thực tế của 4 tài khoản nhân viên hiện có, 22 truy vấn/lượt, khoảng 60–858 ms (gồm lần lạnh), không sửa dữ liệu. Localhost smoke xác thực/CSRF/trang sẵn có đạt. Chưa thử gửi/duyệt yêu cầu và nhận push trên dữ liệu thật.

Ngày 07/12/2026, theo yêu cầu áp dụng migration tiền lương: HRM_DB đã áp `AddPayrollSetup`, `AddPayrollBatches`, `AddPayrollSettlement` và `AddPayrollImportAndRounding` (migration cuối `20261206172629_AddPayrollImportAndRounding`). Đã kiểm không còn pending; không seed/cấp grant hoặc thêm dữ liệu lương mẫu. Development localhost đã chạy binary mới có menu tiền lương; chưa publish Production trong đợt này. Xem `PAYROLL_HANDOFF.md` về kiểm tra thực tế và giới hạn nghiệm thu.

Ngày 07/12/2026: Lịch của tôi (`MySchedule/Index`) có danh sách công việc được giao theo ngày đang chọn, mặc định “Công việc hôm nay”. Dùng khoảng bắt đầu–hạn hoàn thành cùng quy tắc lịch công việc hiện có; công việc chưa có cả hai mốc hiển thị trong Hôm nay và không tự gán vào ngày khác. Chỉ tải tối đa 51 dòng để hiển thị 50 và báo còn thêm; mở chi tiết qua MyWork/Details và xem thêm qua lịch công việc cá nhân. PersonalScheduleTasks dùng PersonalWorkTasks.View/SharedView và WorkWorkspaceAccess; quyền xem lịch không tự cấp quyền xem công việc. Không đổi database hoặc thêm migration. Build Debug đạt; 141 kiểm tra Authorization V2 (gồm 7 kiểm tra lịch công việc) và 26 kiểm tra Razor desktop/mobile bằng fixture RAM đạt. Ảnh tại artifacts/schedule-tasks-ui; fixture không thay thế nghiệm thu dữ liệu theo từng tài khoản thực tế.

Đã chạy binary mới trên Development localhost:7191/5058 và kiểm smoke trên host thật: các trang hiện có/đăng nhập/đăng xuất/CSRF đạt, MySchedule vẫn từ chối tài khoản không liên kết nhân viên. Không tạo tài khoản hoặc công việc giả trong HRM_DB, không publish Production.

Development và Production dùng duy nhất HRM_DB. Startup chỉ kiểm tra kết nối và pending migrations; không tự migrate, seed hoặc cấp quyền.

Ngày 07/12/2026, cập nhật công việc:

- WorkTaskAutoStartService tự chuyển Todo sang InProgress khi đến StartAt theo giờ Việt Nam; không thay tiến độ. Chỉ xét nhân viên/tài khoản và nguồn đang hoạt động, đã tiếp nhận nếu bắt buộc, không có yêu cầu vận hành đang chờ hoặc tiền nhiệm chưa hoàn thành. Không tự khởi động lại việc tạm dừng, vướng mắc, đang duyệt, hoàn thành hay đã hủy. Giữ khóa transaction Workspaces.Mutations, RowVersion, lịch sử AutoStarted và audit với dấu hệ thống; không tạo tài khoản hệ thống giả.
- Production đăng ký WorkTaskAutoStartWorker mỗi phút khi schema đã cập nhật. Development vẫn không chạy Worker; đồng bộ công việc của chính nhân viên khi mở danh sách/chi tiết công việc hoặc Lịch của tôi. Không ghi dữ liệu trong startup. Công việc không có StartAt vẫn đổi trạng thái thủ công. Đợt này chỉ chạy binary Development localhost, không publish Production.
- Hôm nay ở Lịch của tôi và lịch trong Công việc của tôi bao gồm việc chưa có cả StartAt/DueAt; việc không có ngày không bị gán vào ngày khác hoặc lặp ở hai danh sách. Lịch dùng thẻ công việc có trạng thái/người phụ trách/tiến độ, thay liên kết thô. Mã công việc đã bỏ khỏi hiển thị danh sách/lịch/quản lý/báo cáo/chọn tiền nhiệm và danh sách liên quan; mã nhân viên, khóa nội bộ và dữ liệu lịch sử vẫn giữ.
- Hai nút Đổi trạng thái và menu … có cùng chiều cao/đường tâm. Menu vẫn nằm trong modal và không bị tab che. Không đổi schema hoặc thêm migration.
- Build Debug 0 lỗi/0 cảnh báo. 161 kiểm tra offline Authorization V2/lịch/tự bắt đầu đạt; 30 kiểm tra Razor Lịch của tôi đạt. Đã kiểm thêm lịch công việc hôm nay/ngày khác, không lặp việc chưa có ngày, không hiện mã, căn hai nút và thao tác menu ở desktop/mobile bằng fixture RAM. Không tạo dữ liệu giả trong HRM_DB; chưa dùng kiểm thử ghi SQL để chứng minh race của worker với thao tác người dùng. Ảnh: artifacts/work-ui/calendar-today-*.png, calendar-backlog-*.png, aligned-toolbar-*.png.

Cập nhật tiếp nối cùng ngày:

- Tạo nhanh gửi QuickCreate; backend mặc định StartAt vào đầu ngày hiện tại theo giờ Việt Nam khi chưa cung cấp giá trị. Tạo đầy đủ giữ giá trị người dùng chọn. Không backfill ngày bắt đầu cho công việc cũ.
- WorkTaskMetadataQuery.DisplayCalendar/OnDisplayDate dùng CompletedAt thực tế (UTC chuyển sang giờ Việt Nam) để chặn công việc hoàn thành xuất hiện ở những ngày sau đó; không dùng hạn dự kiến tương lai thay cho ngày hoàn thành. Việc đang làm không có hạn tiếp tục xuất hiện trong Hôm nay. Model danh sách chỉ bổ sung projection CompletedAt, không đổi entity/schema.
- Hai nút Đổi trạng thái và … cùng kiểu, căn phải. Form xóa đã chuyển nguyên vẹn vào menu, giữ quyền, POST, CSRF, RowVersion và xác nhận; hủy xác nhận không gửi request. Không tạo thao tác xóa vật lý mới.
- Form tạo và sửa thống nhất bốn tab theo form tạo hiện hành. Thông tin chung dùng _TaskGeneralFields, phần thiết lập dùng _TaskExecutionSettings. Ở form sửa, Hạng mục/Báo cáo dẫn đến đúng phần quản lý hiện có; không giả lập việc lưu lại toàn bộ cây hoặc ghi đè báo cáo qua endpoint Edit. Chuyển sang phần quản lý có cảnh báo khi đang sửa chưa lưu.
- Sửa lỗi MVC tự yêu cầu WorkspaceVersion cho công việc cá nhân: DTO dùng nullable và kiểm tra có điều kiện khi WorkspaceId có giá trị. RowVersion công việc vẫn bắt buộc; service đối chiếu WorkspaceVersion với nguồn thực tế trong database cho mọi chỉnh sửa không gian chung, kể cả client sửa hidden field. Bộ kiểm tra MVC metadata/ObjectModelValidator xác nhận cá nhân không cần token không gian, chung thiếu token bị chặn bằng thông báo tiếng Việt và thiếu token công việc vẫn bị chặn.
- Menu … tự đóng khi bấm ra ngoài hoặc chuyển focus ra ngoài; thao tác bên trong giữ menu mở. Escape đóng menu trước, trả focus về nút … và không đóng nhầm cửa sổ chi tiết. Đã kiểm desktop/mobile bằng Razor/JavaScript thực.
- Lượt sửa WorkspaceVersion: build Release 0 lỗi/0 cảnh báo, 180 kiểm tra offline đạt, gồm kiểm tra MVC thật về nullable metadata và validation cá nhân/chung. Binary mới đang chạy môi trường Development tại localhost:7191/5058 (không chạy Worker Production); smoke đọc/đăng nhập/CSRF đạt sau khởi động lại. Không đổi schema, không áp migration hoặc publish Production trong lượt này.
- Form tạo mở trực tiếp cũng chạy composer và gửi AJAX, đóng gói cây/checklist/biểu mẫu/tệp cùng RequestId và CSRF, giữ bản nháp khi backend báo lỗi. Đóng modal đã xác nhận hủy thì dọn form ẩn để tránh trùng ID với form sửa. Tab sửa hỗ trợ bàn phím và mở tab chứa trường không hợp lệ.
- Build Debug đạt 0 lỗi/0 cảnh báo; bộ AuthorizationV2Tests mới đạt 174 kiểm tra offline. Browser task forms đạt 38 kiểm tra desktop/mobile với Razor/JS thật, fixture RAM và response lỗi bị chặn: đổi tab giữ dữ liệu, điều hướng có xác nhận, footer trong modal, xóa bị hủy không POST, tạo nhanh có cờ mặc định, tạo đầy đủ đóng gói cả việc con và tệp, lỗi lưu giữ nội dung/RequestId. Script tools/work-ui/browser_task_forms.py; kết quả artifacts/work-ui/forms-checks.json và ảnh edit-standard/create-standard/right-actions/completed-calendar. Đã kiểm ngày hoàn thành không xuất hiện trong Hôm nay hoặc hạn tương lai sau khi hoàn thành. Smoke đọc trên host Development thật vẫn đạt; không thay thế nghiệm thu ghi SQL theo tài khoản nhân viên.

```powershell
dotnet build src/NhatTanHRM.Web/NhatTanHRM.csproj
# Chỉ khi model thay đổi và trong phạm vi được giao:
dotnet ef migrations add TenThayDoi --project NhatTanHRM
# Chỉ khi có migration cần áp dụng:
dotnet ef database update --project NhatTanHRM
```

Visual Studio: chọn NhatTanHRM, Debug, profile https rồi F5. HTTPS localhost:7191, HTTP localhost:5058. Cổng 7190 dành cho Production; không dùng chung cổng giữa hai môi trường. Development chỉ bind localhost, dùng cookie riêng và không đăng ký các Worker nền Production. Dừng phiên F5 trước khi mở một phiên khác dùng cùng cổng.

Không tạo database mới, không tạo bản sao database để test. Không chạy fixture ghi dữ liệu giả lên HRM_DB. Không tự sao lưu database/mã nguồn/Production theo chỉ đạo triển khai ngày 05/12/2026. Không dùng lại công cụ release/activation/backfill đã nghỉ dùng.

Authorization V2, scope, ownership/privacy, RowVersion, CSRF và audit tiếp tục hoạt động. Thêm quyền qua catalog và EF migration, giữ ID cũ; không tự cấp quyền hoặc ghi đè grants. ApprovalWorkflow.Enabled vẫn là cấu hình nghiệp vụ. Không có cờ kích hoạt từng Phase, chữ ký, hash hoặc release gate.

Ngày 05/12/2026 đã áp đủ 9 migration Workspace đến 20261205072202_AddWorkspaceReports vào HRM_DB. History có 67 dòng; một migration lịch sử không có file trong checkout được giữ nguyên. Catalog có 174 quyền, bao gồm 26 quyền Workspace mới; grants cũ được giữ nguyên.

Triển khai theo [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md).

Ngày 06/12/2026: đã áp migration `20261206084010_AddBranchSortOrder` lên HRM_DB theo yêu cầu thêm số thứ tự chi nhánh. `Branch.SortOrder` được sửa trong mục Chi nhánh; các nơi khác chỉ dùng để sắp xếp và vẫn hiển thị tên. Tạo chi nhánh mới mặc định lấy số lớn nhất + 1, cho phép sửa. Migration giữ thứ tự dữ liệu cũ theo mã chi nhánh và không thay quyền/audit hoặc dữ liệu nhân sự.

Ngày 06/12/2026, theo xác nhận cập nhật database cũ: đã áp `20261206121915_MoveAdministrativeAddressesToJson`, publish đồng bộ Production và khởi động lại localhost. Danh mục hành chính đọc JSON trong RAM; HRM_DB chỉ lưu địa chỉ nghiệp vụ/bản chụp, không còn Provinces/Wards. Đã đối chiếu bảo toàn 6 hồ sơ; không tự chuẩn hóa địa chỉ lịch sử. Xem [ADMINISTRATIVE_ADDRESS_HANDOFF.md](ADMINISTRATIVE_ADDRESS_HANDOFF.md) để biết nguồn, ngoại lệ và kết quả kiểm thử. Không chạy binary website cũ còn truy vấn hai bảng đã bỏ.
