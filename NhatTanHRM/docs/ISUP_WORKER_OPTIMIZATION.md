# Tối ưu ISUP Worker

## Phạm vi và trạng thái

Đợt này chỉ sửa mã nguồn và kiểm thử bằng dữ liệu giả lập. Không kết nối MCC, không dừng tiến trình đang chạy, không áp dụng migration và không ghi dữ liệu giả lập vào `HRM_DB`. Worker mới chưa được triển khai.

## Kiến trúc sau tối ưu

- `AttendancePersistenceService` là ranh giới lưu dữ liệu dùng chung cho Alarm và History. Mỗi lần gọi tự tạo scope và `ApplicationDbContext` riêng.
- Alarm được gom theo `PersistenceBatchSize` (mặc định 100), dùng `AddRange` và một lần `SaveChangesAsync` cho đường đi thông thường.
- History lưu theo từng trang mà MCC trả về (mặc định 30), không chờ đủ 100 bản ghi.
- `AttendancePersistenceResult` phân biệt `Inserted`, `Duplicate`, `Ignored`, `Invalid`, `RetryableFailure` và `PermanentFailure`. `Unmapped` vẫn được lưu là sự kiện hợp lệ.
- History chỉ cập nhật `HistorySyncedUntil` sau khi toàn bộ các trang trong khoảng đã hoàn tất và kết quả không còn lỗi chưa xử lý. Cập nhật có điều kiện chỉ tiến về phía trước.
- History có `HistoryOverlapMinutes` mặc định 15 phút để lấy lại sự kiện đến muộn; khóa `(DeviceId, DeduplicationKey)` chống trùng.
- Các thiết bị được điều phối bằng `SemaphoreSlim` giới hạn `MaxConcurrentHistoryDevices`, mặc định 1 vì SDK native chưa được xác minh thread-safe. Mỗi thiết bị vẫn có checkpoint riêng và lỗi một thiết bị không dừng thiết bị khác.
- `DeviceSessionManager` bổ sung `Generation`; khóa trạng thái không còn giữ trong lúc gọi native. Mỗi thiết bị có gate riêng để tuần tự hóa ISAPI khi chưa xác minh SDK an toàn song song.
- Alarm có retry giới hạn, exponential backoff có jitter và file spool khi batch vẫn thất bại. Spool được đọc lại khi Worker khởi động.

## File đã sửa hoặc tạo

- `NhatTanHRM.ISUP.Worker/AttendancePersistenceService.cs`
- `NhatTanHRM.ISUP.Worker/AttendanceAlarmPersistenceWorker.cs`
- `NhatTanHRM.ISUP.Worker/AttendanceAlarmSpool.cs`
- `NhatTanHRM.ISUP.Worker/AttendanceAlarmQueue.cs`
- `NhatTanHRM.ISUP.Worker/IsupHistoryWorker.cs`
- `NhatTanHRM.ISUP.Worker/DeviceSessionManager.cs`
- `NhatTanHRM.ISUP.Worker/IsupOptions.cs`
- `src/NhatTanHRM.ISUP.Worker/Program.cs`
- `src/NhatTanHRM.ISUP.Worker/appsettings.json`
- `tests/NhatTanHRM.Tests/Attendance/FakeIsupSdk.cs`
- `tests/NhatTanHRM.Tests/Attendance/Suite.cs`

Không có migration mới trong đợt tối ưu này. Migration con trỏ lịch sử trước đó vẫn được giữ nguyên; không đặt lại checkpoint.

## Cấu hình mới

Các thuộc tính mới trong `Isup` giữ giá trị tương thích khi bỏ trống:

```json
{
  "HistoryPollMinutes": 10,
  "HistoryPageSize": 30,
  "HistoryWindowDays": 30,
  "HistoryOverlapMinutes": 15,
  "MaxConcurrentHistoryDevices": 1,
  "PersistenceBatchSize": 100,
  "MaxRetryAttempts": 3,
  "RetryInitialDelaySeconds": 2,
  "RetryMaxDelaySeconds": 60,
  "AlarmQueueCapacity": 1024,
  "AlarmSpoolDirectory": "isup-spool",
  "AlarmSpoolMaxFiles": 1000
}
```

Chỉ tăng `MaxConcurrentHistoryDevices` sau khi đã xác minh SDK Hikvision thật hỗ trợ gọi đồng thời. Mặc định 1 là chủ ý an toàn.

## Kiểm thử

Chạy test không cần native SDK hoặc MCC:

```powershell
dotnet run --project tests/NhatTanHRM.Tests -c Release --no-restore -p:UseAppHost=false -p:OutputPath=bin/OptimizationCheck/ -- --suite attendance
```

Test hiện đạt các nhóm: reconnect và generation, nhiều thiết bị giả lập, phân trang ACS, phản hồi sai cấu trúc, parser XML/JSON, DTD bị chặn, chống HTTP Push bị tái kích hoạt và các kiểm tra model/migration hiện có. Benchmark parser giả lập trên máy phát triển: 10.000 bản ghi khoảng 82 ms, 50.000 khoảng 394 ms, 100.000 khoảng 608 ms. Đây chỉ là benchmark parser, không phải benchmark tốc độ MCC hoặc SQL Server.

Build riêng đã thực hiện:

```powershell
dotnet build .\src\NhatTanHRM.ISUP.Worker\NhatTanHRM.ISUP.Worker.csproj -c Release --no-restore -p:UseAppHost=false -p:OutputPath=bin/OptimizationCheck/
dotnet build .\src\NhatTanHRM.Web\NhatTanHRM.csproj -c Release --no-restore -p:UseAppHost=false -p:OutputPath=bin/OptimizationCheck/
```

Hai build không ghi đè thư mục Worker đang chạy. Cảnh báo `NU1900` vẫn xuất hiện do NuGet không truy cập được nguồn kiểm tra lỗ hổng; không có lỗi biên dịch.

## Giới hạn còn lại

- Chưa có integration test SQL Server riêng cho race condition unique index, mất kết nối giữa transaction và `SaveChangesAsync`.
- File spool bảo vệ dữ liệu sau khi persistence worker nhận batch; khoảng thời gian native callback → channel vẫn là vùng có thể mất dữ liệu nếu tiến trình chết trước khi callback được xếp hàng. Không tuyên bố đảm bảo tuyệt đối không mất dữ liệu.
- Native SDK chưa được kiểm thử thread-safe với MCC thật, nên lịch sử mặc định tuần tự và ISAPI trên cùng thiết bị được tuần tự hóa.
- Chưa xác minh timeout/cancellation của native call; `CancellationToken` không thể cưỡng chế hủy lời gọi DLL đang treo. Worker chỉ giải phóng gate sau khi lời gọi trả về.
- Chưa kiểm thử CMS handshake, Alarm callback, ISAPI PassThrough, firmware reconnect và tốc độ truy vấn lịch sử trên thiết bị thật. Các mục này là `Pending Hardware Verification`.

## Chuyển đổi và rollback

Không thay DLL Worker đang chạy. Sau khi người quản trị xác nhận triển khai, dừng Worker cũ theo quy trình vận hành, sao lưu thư mục output cũ, rồi chạy DLL trong output tối ưu. Web App không cần khởi chạy Worker.

Rollback an toàn là dừng bản mới và khởi chạy lại bản Worker cũ từ thư mục đã sao lưu. Không xóa bảng, không xóa sự kiện và không thay đổi `HistorySyncedUntil`; cơ chế chống trùng cho phép bản cũ đọc lại khoảng overlap mà không tạo bản ghi mới.

## Kiểm thử sau khi có MCC

Xác minh lần lượt: cổng CMS/Alarm, Alarm thời gian thực, truy vấn History, reconnect, mất kết nối SQL, hai máy đồng bộ cùng lúc, sự kiện trùng Alarm/History và ánh xạ theo thời gian hiệu lực. Chỉ đánh dấu PASS sau khi có log và dữ liệu từ thiết bị thật.
