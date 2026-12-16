# Rà soát chuẩn bị VPS — 12/12/2026

## Kết luận và phạm vi

Cần chốt kiến trúc kết nối HRM_DB và chuyển vận hành trước, sau đó hoàn thiện cấu hình Production Linux, lưu trữ và dịch vụ. Không đưa nguyên phiên WSL Development lên VPS rồi chỉ đổi tên môi trường.

Rà soát solution, hai ứng dụng web/ISUP Worker, cấu hình khởi động, Models/DbContext/migrations, controller/service các nhóm nghiệp vụ, Razor/JavaScript, test runner, công cụ Linux và các tài liệu bàn giao. Đây là đánh giá triển khai từ mã nguồn và kiểm tra offline, không phải chứng nhận từng dòng mã hoặc nghiệm thu toàn bộ nghiệp vụ thật.

Không chạy host Production, đọc nguồn bí mật, kết nối HRM_DB, áp migration, gửi email, gửi lệnh thiết bị, dừng dịch vụ hoặc sửa ISUP Worker trong lượt này. Các số liệu dữ liệu thực tế trong bàn giao là bằng chứng lịch sử, chưa được đo lại.

## Thứ tự thực hiện

### 1. Chốt nơi chạy và đường kết nối dữ liệu

- Quyết định vị trí HRM_DB. Mã chỉ cho phép database tên HRM_DB và phụ thuộc SQL Server: RowVersion, transaction, trigger bảo vệ SuperAdmin và `sys.sp_getapplock`. Không đổi sang SQLite/MySQL như một bước cài VPS.
- Nếu giữ SQL Server trên máy hiện tại, cần kết nối riêng ổn định từ VPS, xác thực SQL phù hợp và TLS kiểm chứng được. Không dùng địa chỉ WSL, login thử hoặc mở SQL công khai như cấu hình triển khai mặc định.
- Nếu chuyển vị trí HRM_DB, cần kế hoạch và phạm vi chuyển dữ liệu riêng trước khi thực hiện; lượt rà soát này không cho phép tạo database, sao lưu hoặc phục hồi.
- Với IPC hiện tại, triển khai web và Worker trên cùng máy, cùng UID dịch vụ và dùng chung kho khóa. `BiometricPipeClient`/`BiometricCommandWorker` dùng named pipe với `CurrentUserOnly`. Tách hai máy đòi hỏi thay đổi thiết kế giao tiếp.
- Chốt IP/VPN/domain, nơi chạy SQL và thời điểm chuyển vận hành trước khi viết cấu hình dịch vụ cuối cùng. Không mặc định dùng địa chỉ thử LAN cho VPS.

### 2. Hoàn thiện phần mã bắt buộc cho Linux Production

- **Worker đang bị chặn ở chế độ thử.** `Program.cs`/`IsupOptions.cs` chỉ cho các cờ Linux trial ở Development; device trial còn bắt buộc IP nội bộ và cổng riêng. `NativeSdkLoader.cs` chỉ nạp Linux khi có trial; `BiometricWorkerLease.cs` cũng phụ thuộc trial. Cần thiết kế nhánh vận hành Production đồng bộ các điều kiện này, giữ kiểm soát thiết bị, chống chạy trùng và phục hồi lệnh. Không chỉ bỏ một câu kiểm tra môi trường. AGENTS.md hiện yêu cầu giữ nguyên ISUP Worker; đây là hạng mục cần xử lý trong phạm vi công việc tiếp theo được giao.
- **Bản vá Identity:** web đang tham chiếu `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.0`; build báo NU1902/GHSA-47j5-f64q-w7xc. Cập nhật bản vá nhánh .NET 10 và kiểm tương thích EF/tools/test liên quan trước khi công khai.
- **IP thật sau proxy:** `Program.cs` chỉ bật `XForwardedProto`, còn rate limit OTP/tuyển dụng dùng `RemoteIpAddress`. Cần cấu hình `XForwardedFor` và proxy tin cậy theo mô hình Nginx thực tế; không tin mọi nguồn gửi header.
- Build/publish riêng web và Worker cho Linux x64; đối chiếu ABI/native dependency trên VPS đích. Bản web chạy thử được không chứng minh đầy đủ chức năng native của Worker trên máy đích.

### 3. Chuẩn bị cấu hình Production và dữ liệu bền vững

| Cấu hình/tài nguyên | Yêu cầu trước khi chạy |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | HRM_DB đúng máy chủ; credential Production ngoài repo; kiểm quyền runtime bao gồm các khóa giao dịch hiện có. |
| `ApprovalWorkflow:Enabled` | Khai báo rõ LEAVE, OVERTIME, ATTENDANCE_EXPLANATION, PROFILE_CHANGE theo lựa chọn nghiệp vụ. Bốn giá trị true hiện chỉ có trong appsettings.Development.json, bị loại khỏi Publish; thiếu giá trị thì controller tạo đơn theo nhánh xử lý cũ. |
| Authorization V2 và người duyệt | Giữ grants/scope hiện hữu; đối chiếu tài khoản liên kết nhân viên, cấu hình chi nhánh và người duyệt hai cấp. Không seed/grant tự động. Thay người duyệt có thể cấp/thu hồi quyền V2 và cần SuperAdmin khi có thay đổi quyền. |
| `WorkRecurring:Enabled`, `WorkReminders:Enabled` | Mặc định false; chốt có bật ở Production hay không. Đây là lựa chọn nghiệp vụ, không phải cờ kỹ thuật có thể bật tùy tiện. |
| `Isup:KeyProtection:*` | Đường dẫn tuyệt đối, kho khóa hiện hữu, PFX có private key và mật khẩu ngoài repo; web/Worker đọc cùng kho khóa. |
| Chứng thư bảo vệ khóa | Chứng thư thử có hạn 90 ngày theo bàn giao. Chuẩn bị phương án Production/đổi chứng thư mà vẫn đọc khóa cũ; không tạo kho khóa trắng thay thế. Chứng thư này khác chứng thư HTTPS domain. |
| `PrivateUploads` | Giữ hợp đồng, Candidates, Recruitment, News, WorkTasks, WorkspaceDocuments, payroll-payments và BrowserPush nếu có dữ liệu. Không chỉ chuyển riêng hợp đồng. |
| `wwwroot/uploads` | Giữ avatar, tài liệu nhân viên và tài liệu yêu cầu đang chờ; bảo toàn URL/chữ hoa thường trên Linux. |
| `App_Data` | Giữ minh chứng WorkRequestAttachments, AttendanceExplanations và các đường dẫn lưu trữ đã cấu hình. |
| Worker state | Spool Alarm ở đường dẫn tuyệt đối, có quyền ghi, đủ dung lượng; đối chiếu hàng đợi và trạng thái trước khi chuyển. HOME/XDG của tài khoản dịch vụ cũng phải có nơi ghi cho log SDK/ảnh chuyển tạm khi dùng đường dẫn mặc định. |
| SMTP | Host/port/user/password/from; mã hiện dùng STARTTLS, từ chối cổng 465. Nạp cấu hình riêng ở Production, không trông chờ User Secrets Development. |
| Browser Push | `WebPush:Subject` hoặc `AdminAccount:Email`; giữ VAPID/subscription và khóa giải mã liên quan. Fallback kho khóa Windows cũ trong BrowserPushStore cần được đối chiếu nếu còn dữ liệu định dạng cũ. Đổi origin sang domain mới cần kiểm đăng ký push lại. |
| PDF/ảnh/Excel | Native SkiaSharp Linux, ICU, font TrueType tiếng Việt qua `Payroll:PdfFontPath`/`Payroll:PdfBoldFontPath`; thử xuất thật trên Linux đích. |
| Domain/giờ | `AllowedHosts` theo domain dự kiến, timezone Asia/Ho_Chi_Minh, tzdata và đồng bộ giờ. Một số luồng còn dùng DateTime.Today/Now nên timezone máy chủ ảnh hưởng nghiệp vụ. |

`NhatTanHRM.csproj` loại `PrivateUploads`, `wwwroot/uploads`, `App_Data` và appsettings.Development.json khỏi Publish. Vì vậy publish thành công không có nghĩa dữ liệu nghiệp vụ đã được chuyển. Cần lưu dữ liệu ở vị trí bền vững và gắn vào đúng các đường dẫn mà ứng dụng đang sử dụng, bảo toàn khi cập nhật binary.

### 4. Chuẩn bị dịch vụ và mạng VPS

- Hai unit systemd riêng cho web và Worker; tài khoản dịch vụ không dùng root, cùng UID theo IPC hiện hành; WorkingDirectory/ContentRoot đúng, nguồn cấu hình bí mật riêng và quyền thư mục cụ thể.
- Cài .NET/ASP.NET Core Runtime 10 bản vá phù hợp nếu publish framework-dependent; SDK ISUP Linux x64 và các thư viện phụ thuộc, LD_LIBRARY_PATH phù hợp. Không chọn VPS ARM cho SDK đang chỉ được kiểm trên x64.
- Web Kestrel nghe loopback sau Nginx; Nginx xử lý HTTPS/domain, HTTP chuyển HTTPS, forwarded headers và giới hạn upload. News cho request tối đa 55.000.000 byte, tuyển dụng 16 MiB, giải trình 26 MiB; proxy phải cho phép kích thước tương ứng, có giới hạn hữu hạn.
- **Không dùng Nginx alias/root để phục vụ trực tiếp `/uploads`.** `AuthorizationUploadBoundaryV2` kiểm danh tính/quyền/ownership trước tài nguyên này; phục vụ trực tiếp bằng proxy sẽ bỏ qua middleware. Không công khai PrivateUploads hoặc App_Data; không cache HTML/JSON/tệp nhân sự bằng quy tắc cache tài nguyên công khai.
- CMS/Alarm và truyền ảnh là các kênh riêng với web. Chốt listen/advertised address, giao thức TCP/UDP/MQTT thực tế, FaceImageBaseUrl/FaceImageListenUrl và firewall theo thiết bị. Không lấy localhost của web làm địa chỉ máy chấm công.
- Chuẩn bị restart sau lỗi/reboot, log rotation và theo dõi đầy đĩa/spool, thiết bị offline, lỗi SQL và hàng đợi. Giữ chống chạy trùng, không dùng restart để ép chạy lại lệnh ghi chưa đối chiếu.

### 5. Kiểm nghiệp vụ trước khi chuyển vận hành

| Nhóm | Nghiệm thu cần có |
| --- | --- |
| Đăng nhập/phân quyền | HTTPS/cookie, đăng xuất, CSRF, OTP, scope chi nhánh, quyền sở hữu và tải tệp bằng tài khoản thực. Không suy ra đầy đủ từ tài khoản SuperAdmin không gắn nhân viên. |
| Nhân sự/tuyển dụng/thử việc | Tệp ứng viên, chuyển thử việc, xác nhận chính thức, đề nghị thay đổi, nghỉ việc/vô hiệu hóa tài khoản với các điều kiện bảo vệ. |
| Lịch và duyệt đơn | Nháp → gửi → xác nhận → công khai; lịch cá nhân chỉ đổi khi công khai; người duyệt/scope và khóa sửa công. |
| Chấm công/chốt công | Nhận gốc, đọc lịch sử, chống trùng, xử lý mất mạng/spool, giải trình và chốt hai cấp; đối chiếu giờ thiết bị. |
| Tiền lương | Từ chốt công hợp lệ → cấu hình lương → tính → duyệt → phát hành → thanh toán/chứng từ; nghiệm thu transaction/đồng thời SQL còn thiếu theo bàn giao. |
| Công việc/Workspace | Quyền cá nhân/chung, RowVersion, tệp, báo cáo và các tác vụ tự bắt đầu/định kỳ/nhắc hạn nếu bật. |
| Sinh trắc | Kiểm giải mã dữ liệu hiện hữu sau chuyển; IPC và chống chạy trùng; hồ sơ/vân tay/khuôn mặt/thẻ trên phần cứng được chỉ định. Hai máy đã thử không đại diện mọi máy còn offline. |
| Khởi động lại | Web/Worker tự lên đúng cấu hình, SQL lỗi/mất mạng được xử lý, không gửi lặp lệnh ghi ở trạng thái cần xác minh. |

Tiền lương hiện đã có batch, duyệt, phiếu, thanh toán và báo cáo trong mã; không kết luận thiếu toàn bộ dựa trên phần lịch sử cũ của PAYROLL_HANDOFF.md. Tuy nhiên `PayrollEffectiveConfigurationResolver.RequireFullMonth` vẫn chặn cấu hình thiếu/thay đổi giữa tháng. Chính sách phân bổ giữa tháng/nhiều chi nhánh và dữ liệu một số biến chưa đầy đủ cần chốt nếu nằm trong phạm vi sử dụng chính thức. Các bổ sung giao diện như kéo thả cột hoặc sửa ô trực tiếp có thể làm sau nếu không phải điều kiện nghiệm thu đã thống nhất.

### 6. Chuyển vận hành có kiểm soát

- Trước khi khởi động Production mới, chốt tiến trình nào đang xử lý HRM_DB và thiết bị. Đổi môi trường sẽ đăng ký ContractStatusWorker, NotificationPublisher, BrowserPushWorker, WorkTaskAutoStartWorker, AttendanceClosingWorker và BiometricBulkDispatcher khi database sẵn sàng; recurring/reminders còn phụ thuộc cờ riêng.
- Những tác vụ này có thể xử lý dữ liệu thật ngay hoặc ở chu kỳ tiếp theo. Dừng/chuyển đúng tiến trình theo kế hoạch; không mặc định chạy thêm một web Production bên cạnh hệ thống đang dùng.
- Đối chiếu pending migrations và quyền database tại thời điểm triển khai bằng kiểm tra chỉ đọc. Migration nguồn cuối là 20261208164236_AddCandidateProbationConversion; không dùng mốc 05/12 cũ trong AGENTS.md để quyết định áp migration. Không áp lại migration đã có hoặc tự tạo migration chỉ để triển khai VPS.
- Chốt bản mã nguồn đưa lên: working tree còn nhiều tệp sửa/mới chưa tracked. Khi được giao commit/push, đưa đủ mã và tài liệu liên quan, bỏ qua artifact/bí mật/UI_REVIEW chưa được chỉ định. Không reset/clean để làm sạch working tree.
- Cập nhật DEPLOYMENT_LINUX.md thành hướng dẫn VPS đúng trạng thái mới; SOFTWARE_RELEASE_RUNBOOK.md hiện mô tả Windows. Không chạy lại activation/cleanup/backfill lịch sử.

## Việc nên bắt đầu trước

1. Chốt VPS x64, domain/IP và vị trí/đường kết nối HRM_DB; chốt chuyển cả web và Worker cùng máy.
2. Hoàn thiện cấu hình Production: cờ duyệt, tác vụ nền, đường dẫn dữ liệu/khóa/chứng thư, SMTP, font và proxy.
3. Sửa các điểm mã bắt buộc: hỗ trợ Worker Linux Production trong phạm vi được giao, bản vá Identity và IP thật sau proxy.
4. Viết unit systemd/Nginx và quy trình Publish Linux gắn với cấu hình đích.
5. Nghiệm thu trên cấu hình đích rồi mới chuyển từng thiết bị/chi nhánh và mở sử dụng chính thức.

## Bằng chứng kiểm tra lượt này

- Build Release web hiện tại: đạt, 0 lỗi; 1 cảnh báo NU1902 của Identity 10.0.0.
- Bộ kiểm tra Authorization V2/nghiệp vụ offline: 615 đạt, không mở kết nối database; kết quả lưu tại artifacts/vps-review/authorization-offline.log. Không dùng tùy chọn SQL/email/host của test runner.
- Không xác nhận lại trạng thái HRM_DB, thiết bị, dịch vụ WSL/VPS hoặc số mẫu sinh trắc trong lượt rà soát này.

Tham khảo: [Microsoft — Linux/Nginx](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/linux-nginx?view=aspnetcore-10.0), [Microsoft — cảnh báo Identity](https://github.com/dotnet/aspnetcore/security/advisories/GHSA-47j5-f64q-w7xc), [bàn giao mới nhất](BAN_GIAO_20261212.md).
