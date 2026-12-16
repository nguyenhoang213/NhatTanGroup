# ISUP CMS Worker (Windows x64)

**13/12/2026:** Đã bổ sung và kiểm thử hỗ trợ Linux Production theo kiến trúc một VPS Ubuntu 24.04, giữ cổng 7660/7661 và IPC hiện có. Chưa triển khai Production. Xem [Production Ubuntu 24.04](PRODUCTION_UBUNTU_2404.md) và [bàn giao 13/12](BAN_GIAO_20261213.md); phần dưới giữ hướng dẫn Windows/lịch sử.

## Tiến độ đồng bộ History khi khởi động lại

`HistorySyncedUntil` chỉ được lưu sau khi Worker quét xong toàn bộ một khoảng thời gian. Cấu hình mặc định `HistoryWindowDays` hiện là 1 ngày để checkpoint thường xuyên hơn; nếu dừng giữa ngày, lần sau chỉ quét lại ngày đang dở (kèm 15 phút overlap). Các bản ghi đã lưu được nhận diện là trùng và không tạo thêm sự kiện. Nếu máy trả về rất nhiều bản ghi trong một ngày, lần khởi động lại vẫn phải đọc lại các trang của ngày đó. Không đặt lại checkpoint hoặc xóa sự kiện để xử lý việc quét lại.

## Nhận sự kiện chấm công thời gian thực

### Đồng bộ lịch sử từ MCC

Worker truy vấn `POST /ISAPI/AccessControl/AcsEvent?format=json` qua phiên ISUP CMS khi thiết bị Online. Mỗi lần lấy tối đa 30 bản ghi, phân trang theo `searchResultPosition` và quét theo khoảng 1 ngày. Mặc định quét từ `Isup:HistoryStartAt` = `2020-01-01T00:00:00Z`; `Isup:HistoryPollMinutes` mặc định 10 phút. Có thể đặt ngày bắt đầu trong cấu hình Worker trước lần đồng bộ đầu tiên. Migration `20261201094443_AddAttendanceHistoryCursor` thêm `AttendanceDevices.HistorySyncedUntil` để lưu mốc đã quét trọn vẹn. Nếu Worker dừng giữa một khoảng, lần sau sẽ quét lại khoảng đó; khóa chống trùng của `AttendanceEvents` bảo vệ dữ liệu.

Lịch sử dùng cùng ánh xạ `AttendanceEmployeeMappings` và bảng `AttendanceEvents` với Alarm. Log `Lịch sử <Device ID> đến <thời điểm>: <số bản ghi>` cho biết tiến độ. Log `Đã lưu sự kiện ISUP #...` xác nhận từng bản ghi được ghi. Sự kiện chưa có ánh xạ ID MCC hiển thị `Unmapped` và có thể xử lý lại sau khi tạo ánh xạ. Nếu ISAPI trả lỗi hoặc sai cấu trúc, Worker giữ nguyên mốc đồng bộ của khoảng đang quét và thử lại ở chu kỳ sau. Chỉ `InfoList` không kèm ảnh được nhập; các sự kiện không có mã nhân viên hoặc thời gian hợp lệ được bỏ qua.

Worker lắng nghe Alarm MQTT trên TCP 7661 theo mặc định (`Isup:AlarmServerType` = `2`, `Isup:AlarmTcpPort`). Thiết bị MCC001 gửi MQTT CONNECT tới cổng này. Có thể chọn `AlarmServerType` = `1` để dùng TCP và UDP hoặc `0` để chỉ dùng UDP (`Isup:AlarmUdpPort`) cho thiết bị khác. CMS gửi `Isup:AdvertisedAddress` và cổng Alarm cho thiết bị. Mở cổng tương ứng trong Windows Firewall và khởi động lại Worker sau khi build.

Worker nhận ACS Alarm (loại 11, XML) và ISAPI Alarm (loại 13, XML/JSON). Bản tin cần có mã nhân viên và thời gian hợp lệ. Thiết bị phải được đăng ký ISUP, đang hoạt động và có chi nhánh. Mã nhân viên MCC được đối chiếu với `AttendanceEmployeeMappings` dùng chung cho mọi máy; nếu chưa ánh xạ, sự kiện lưu ở trạng thái `Unmapped`. Các bản tin trùng theo máy được chặn bằng khóa duy nhất. Ảnh đính kèm không được lưu.

Kiểm tra log `ISUP Alarm lắng nghe TCP 7661, UDP 7661`, sau đó chấm công thật trên MCC. Log `Đã lưu sự kiện ISUP #...` xác nhận đã ghi database; mở trang sự kiện chấm công trên website để xem. Nếu không thấy log, kiểm tra kết nối 7661 và firewall. Nếu log báo không xác định Device ID, cần xem serial CMS và Device ID trong payload. Nếu log báo thiếu mã nhân viên hoặc thời gian, cần đối chiếu định dạng Alarm thực tế của firmware. Payload có thông tin nhân sự không được ghi ra console.

Phần này chỉ nhận sự kiện thời gian thực, chưa truy vấn History để bù sự kiện trong lúc Worker dừng. Hàng đợi nằm trong bộ nhớ và có giới hạn; theo dõi log lỗi nếu database mất kết nối hoặc tải cao.

Worker chạy độc lập với website. Chỉ dùng SDK Win64 của gói `src/NhatTanHRM.Web/Hikvision.ISUP.SDK/lib64`. Website không cần Worker để chạy. Luồng HTTP Push của máy chấm công đã được gỡ khỏi ứng dụng.

## Cấu hình

Website có thể lưu Encryption Password trong trang thêm/sửa máy chấm công. Giá trị được mã hóa bằng ASP.NET Core Data Protection, với key ring dùng chung tại `%LOCALAPPDATA%\NhatTanHRM\IsupKeys` và được Windows DPAPI bảo vệ theo tài khoản người dùng. Website và Worker phải chạy dưới cùng tài khoản Windows và trên cùng máy, hoặc dùng cơ chế chia sẻ key ring khác trước khi tách máy chủ. Worker đọc key mới từ database ở lần xác thực tiếp theo; sau khi đổi key cần cho thiết bị kết nối lại. Key cũ trong biến môi trường chỉ còn là phương án chuyển tiếp cho bản ghi chưa có key mã hóa. Không cần khai báo `Isup__Devices__<DeviceID>` cho máy được thêm mới qua giao diện. Áp dụng migration `20261201006000_AddAttendanceIsupEncryptedKey` trước khi dùng ô Encryption Password. Migration dọn kho HTTP Push `20261201005000_RemoveAttendanceHttpPushStorage` đã được áp dụng trên HRM_DB của môi trường kiểm thử trước khi thêm key.

Thiết lập biến môi trường trên máy chạy Worker (giữ khóa và chuỗi kết nối trong secret store, không ghi vào file cấu hình công khai):

```powershell
$env:Isup__SdkPath = 'C:\path\to\src\NhatTanHRM.Web\Hikvision.ISUP.SDK\lib64'
$env:Isup__ListenAddress = '0.0.0.0'
$env:Isup__AdvertisedAddress = '192.168.1.64'
$env:Isup__CmsPort = '7660'
$env:Isup__Devices__MCC001 = '<ISUP key riêng của máy>'
$env:ConnectionStrings__DefaultConnection = '<chuỗi kết nối SQL Server>'
dotnet run --project NhatTanHRM.ISUP.Worker
```

Trong trang sửa máy chấm công, đặt **ISUP Device ID** là `MCC001` để nối phiên CMS với thiết bị hiện có. Áp dụng migration `20261201004000_AddAttendanceIsupState` trước khi chạy Worker với database. Không đặt ISUP key vào trường giao diện.

Trên DS-K1T342DX, vào Platform Access → ISUP, bật ISUP v5.0; Server Address `192.168.1.64`, Port `7660`, Device ID `MCC001`, Encryption Password trùng key đã cấu hình. Mở TCP 7660 từ máy đến Worker. `ListenAddress` là địa chỉ bind nội bộ; `AdvertisedAddress` là địa chỉ thiết bị có thể truy cập.

## Đối chiếu kết quả

Log dự kiến theo thứ tự: `ISUP CMS initialized`, `ISUP CMS lắng nghe ...`, `ISUP CMS đã gửi Server Information`, `ISUP CMS nhận yêu cầu xác thực`, `ISUP CMS đã gửi DAS` (nếu thiết bị yêu cầu), `ISUP CMS đã cấu hình session key và thiết bị ... online`, rồi `ISAPI PassThrough đã nhận deviceInfo`. Thứ tự callback cụ thể phụ thuộc firmware. Trạng thái ISUP CMS hiện riêng trong danh sách máy. Chưa xác nhận trên thiết bị thật; chỉ xem cổng LISTENING không đủ để kết luận đăng ký thành công.

Worker Linux x64 đã có chế độ thử nghiệm Development riêng sau khi đối chiếu header/callback. Xem [bản Linux](DEPLOYMENT_LINUX.md) và [thử nghiệm LAN](LINUX_ISUP_LAN_TRIAL_20261212.md). Không dùng cấu hình thử nghiệm này cho Worker Production.
