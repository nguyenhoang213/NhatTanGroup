# Kiểm thử thu vân tay MCCTEST — 07/12/2026

Mã thử nghiệm chỉ ở nhánh `test/isup-biometric`. Mốc nguồn ổn định trước thử nghiệm: commit `0b92886400dedd311118276262c5595ee0cacd66`, tag `backup-before-isup-biometric`, đã push lên GitHub. Không merge nhánh thử vào main.

## Kết quả trên thiết bị thật

- DeviceID duy nhất nhận lệnh thử: `MCCTEST`, model được trả qua ISUP khớp `DS-K1T804AMF`. IP người vận hành cung cấp: `192.168.1.198`; không gọi HTTP trực tiếp tới IP này.
- `GET /ISAPI/System/deviceInfo`: xác nhận model trước mỗi lượt.
- `GET /ISAPI/AccessControl/capabilities`: `isSupportCaptureFingerPrint=true`.
- `GET /ISAPI/AccessControl/CaptureFingerPrint/capabilities`: số ngón từ 1 đến 10.
- Thu thật ngón số 1 sau khi người vận hành xác nhận sẵn sàng: `Collected`, chất lượng **88/100**, mẫu sau giải mã Base64 **512 byte**, tổng thời gian lệnh khoảng **6,85 giây** gồm truy vấn xác nhận capabilities.
- Không đặt ngón tay, timeout SDK 3 giây: `SdkTimeout`.
- Hủy lượt có timeout SDK 10 giây: `CancelRequestedAwaitingSdk` → `CancelledLocally`, `Busy=false`, không có kết quả mẫu.
- Kiểm SELECT metadata sau thử: 12/12 thiết bị có `IsupLastSeenAt` trong 90 giây gần nhất; có checkpoint đồng bộ lịch sử. Đây là kiểm trạng thái, không phải nghiệm thu đủ mọi sự kiện chấm công trong khoảng chuyển runtime.

Endpoint và body XML đã dùng thành công qua `NET_ECMS_ISAPIPassThrough` hiện có:

```http
POST /ISAPI/AccessControl/CaptureFingerPrint

<CaptureFingerPrintCond version="2.0" xmlns="http://www.isapi.org/ver20/XMLSchema"><fingerNo>1</fingerNo></CaptureFingerPrintCond>
```

Không gọi FingerPrintDownload, FingerPrint/SetUp, UserInfo/Record, API xóa hoặc API đăng ký/liên kết nhân viên.

## Lệnh thủ công

Khi Worker thử nghiệm đã bật `Isup:BiometricTestEnabled=true`, chạy dưới cùng tài khoản Windows với Worker:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Invoke-McctestBiometric.ps1 -Action Probe -Wait
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Invoke-McctestBiometric.ps1 -Action Capture -FingerNo 1 -TimeoutSeconds 30 -Wait
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Invoke-McctestBiometric.ps1 -Action Status
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Invoke-McctestBiometric.ps1 -Action Cancel
```

Chỉ đặt ngón tay trên MCCTEST khi trạng thái là `WaitingForFinger`; nhấc/đặt lại theo lời nhắc trên thiết bị. Không thử trên máy khác. Có thể hủy từ cửa sổ PowerShell thứ hai; Ctrl+C của lệnh có `-Wait` cũng yêu cầu hủy trong `finally` khi PowerShell cho phép hoàn tất cleanup.

Hủy là **hủy cục bộ và loại bỏ mẫu trả về muộn**. SDK PassThrough đồng bộ đang chạy phải trả về hoặc hết timeout trước khi giải phóng buffer; không giải phóng sớm bộ nhớ native. Chưa xác minh endpoint dừng cảm biến từ xa. Không gửi DELETE suy đoán. Nếu máy còn yêu cầu thu, nhấn Hủy/ESC trực tiếp trên MCCTEST. Timeout phía SDK cũng không chứng minh cảm biến đã dừng. Không chạy lượt mới trước khi `Busy=false`.

## Phạm vi và bảo vệ dữ liệu

Named pipe `QuanLyNhanSu.ISUP.MCCTEST.BiometricTest` chỉ cho tài khoản Windows hiện tại (`CurrentUserOnly`), không mở cổng TCP. Tính năng tắt mặc định. Các lệnh `probe`, `capture`, `status`, `cancel` khóa cứng DeviceID; không có lệnh gửi URL/body tùy ý. Mỗi lượt xác nhận model và capability, kiểm generation để không dùng lại phiên cũ.

Phản hồi pipe chỉ có metadata: trạng thái, cờ capabilities, số ngón hỗ trợ, chất lượng và kích thước mẫu. Mẫu được giải mã theo luồng để đếm byte, không tạo chuỗi template. Buffer ứng dụng quản lý và buffer output native được ghi đè khi thành công, lỗi hoặc hủy. Điều này không cam kết xóa được buffer nội bộ SDK/firmware. Không lưu mẫu/ảnh ra tệp, database, audit hoặc log. XML cấm DTD/external entity, giới hạn 256 KiB, phản hồi multipart/binary chưa hỗ trợ được từ chối an toàn.

Chế độ thử tắt log native CMS/Alarm. Payload có dữ liệu mẫu vân tay không được đưa vào hàng đợi/spool chấm công; sự kiện xác thực bằng vân tay thông thường vẫn được giữ. SDK gate riêng từng DeviceID ngăn yêu cầu MCCTEST chặn máy khác do trùng hash của gate cũ. Các luồng nhận Alarm, chống trùng, lưu chấm công, đồng bộ lịch sử và checkpoint tiếp tục dùng mã hiện hữu. Không sửa database, không tạo/áp migration, không sửa giao diện hoặc hồ sơ nhân viên.

## Build và khôi phục cục bộ

Build thử tách khỏi output đang chạy:

```powershell
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/isup-biometric-build -p:UseSharedCompilation=false -- --suite biometric
dotnet run --project tests/NhatTanHRM.Tests -c Release --artifacts-path artifacts/isup-biometric-build -p:UseSharedCompilation=false -- --suite history
```

Bản build Worker gốc đã sao lưu 93 tệp, 46.520.632 byte tại `artifacts/isup-biometric/running-worker-backup`. Giữ nguyên SDK ở đường dẫn cũ, key ring và spool hiện hữu; không sao chép/xóa dữ liệu nghiệp vụ. Môi trường tiến trình gốc được lưu trong `artifacts/isup-biometric/worker-environment.dpapi.xml`, mã hóa DPAPI theo tài khoản Windows hiện hành. Toàn bộ `artifacts/` bị Git bỏ qua.

Trên máy này, helper cục bộ `artifacts/isup-biometric/Run-Worker.ps1` dùng lại môi trường gốc; không đưa bí mật vào tham số dòng lệnh. Đổi runtime sau khi xác minh PID thực tế và `Busy=false`:

```powershell
Get-Process -Name NhatTanHRM.ISUP.Worker | Select-Object Id,Path
# Thay 12345 bằng PID vừa xác minh; không chạy đồng thời hai Worker.
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Switch-IsupBiometricWorker.ps1 -Mode Test -ExpectedProcessId 12345
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Switch-IsupBiometricWorker.ps1 -Mode Restore -ExpectedProcessId 12345
```

Hai lệnh chuyển runtime là lựa chọn riêng biệt; luôn lấy lại PID trước mỗi lần. Helper và tệp DPAPI là dữ liệu cục bộ của máy này, không có trong clone Git mới. Chuyển runtime phải dừng đúng tiến trình Worker và khiến các phiên ISUP kết nối lại; không tuyên bố không gián đoạn. Không dừng website, thay cấu hình thiết bị hoặc reset checkpoint. Nếu bản thử không khởi động, script thử chạy bản sao lưu. Việc khôi phục chạy binary gốc, không reset Git hoặc rollback database.

## Kiểm tra

- Mốc trước thử: 427 kiểm tra Authorization V2 offline đạt, không mở kết nối database.
- 27 kiểm tra sinh trắc học với buffer tổng hợp: allowlist chặn ghi nhân viên/đăng ký vân tay, metadata không có template, chất lượng/kích thước, XML độc hại, range/model, hủy trong hàng đợi, chống phiên cũ, độc lập thiết bị có hash trùng, giữ sự kiện chấm công bằng vân tay.
- 16 kiểm tra hồi quy đồng bộ lịch sử ISUP đạt, không chạy host/SDK/database.
- Bộ console `NhatTanHRM.AttendanceTests` đạt, kiểm parser Alarm, phiên ISUP, chống trùng, model/migration và tính chấm công offline.
- NuGet có cảnh báo NU1900 vì nguồn dữ liệu kiểm tra lỗ hổng không truy cập được, kể cả khi retry ngoài sandbox. Đây không phải lỗi biên dịch; chưa xác nhận được audit dependency trực tuyến.

Sau thử nghiệm đã chạy lại binary gốc từ thư mục sao lưu, PID **44004** khi kiểm cuối (luôn xác minh PID trước thao tác), chế độ sinh trắc học tắt. Log khôi phục không có stderr; có `History Completed` cho MCCTEST và các thiết bị hiện hữu, checkpoint MCCTEST tiến tới `2026-12-07T11:02:02Z`. Build thử và mã nguồn vẫn ở nhánh riêng để chạy lại khi cần; không ghi đè output Worker gốc, không publish website hoặc merge vào main.

Tài liệu tham chiếu giao thức: https://www.scribd.com/document/818735538/ISAPI-Developer-Guide-FingerPrint-Terminals-Ultra-Series-2024-05-29 . Kết quả endpoint/body ở trên đã được kiểm trên MCCTEST thực tế, không suy ra từ tài liệu đơn thuần.
