# Đo hiệu năng backend

## Kết quả kiểm tra ngày 30/11/2026

Phép đo chỉ đọc trên SQL Server cục bộ `HRM_DB`, tài khoản Admin hiện có, lần lượt kiểm tra 22 mã quyền mà sidebar/Layout thường dùng. Mỗi lượt tạo một DI scope mới; không dùng cache giữa các request. Thời gian tính bằng `Stopwatch`; số truy vấn và thời gian SQL tính từ EF Core `DbCommandInterceptor`.

| Phép đo quyền | Truy vấn SQL | SQL (ms) | Tổng (ms) |
| --- | ---: | ---: | ---: |
| Trước, Debug, lượt đầu | 176 | 109,9 | 483,5 |
| Trước, Debug, hai lượt warm | 176 | 71,9 / 70,4 | 157,7 / 162,1 |
| Sau, Debug, lượt đầu | 5 | 42,5 | 332,3 |
| Sau, Debug, hai lượt warm | 5 | 2,9 / 2,9 | 6,7 / 6,3 |
| Sau, Release, lượt đầu | 5 | 45,1 | 356,7 |
| Sau, Release, hai lượt warm | 5 | 3,1 / 3,3 | 7,7 / 6,8 |

Lượt đầu ở bảng là lượt đầu của **phép đo dịch vụ** sau khi khởi động tiến trình; đây chưa phải phép đo cold start đầy đủ của ứng dụng web. Chênh lệch Debug/Release trong các lượt warm nhỏ ở môi trường và dữ liệu này; không suy diễn cho tải thực tế.

Danh sách Employee hiện có 2 bản ghi. Truy vấn SQL chỉ đọc với các cột hiển thị và ba bảng danh mục có `STATISTICS TIME` khoảng 2 ms, không có physical read; tại thời điểm kiểm tra không có request bị blocking trong database. Kế hoạch thực thi hiện dùng scan Employees, sort theo EmployeeCode và join danh mục. Với 2 bản ghi, đây chưa phải bằng chứng để thêm index hoặc thay đổi lược đồ. Danh sách tài khoản và danh sách phân quyền tài khoản trước đây chạy một truy vấn tải tài khoản cộng một truy vấn vai trò cho từng tài khoản; mã mới tải tài khoản và liên kết vai trò bằng hai truy vấn tổng cộng.

## Đo từng request web

Bật tạm thời cấu hình `PerformanceDiagnostics:Enabled=true` (ví dụ biến môi trường `PerformanceDiagnostics__Enabled=true`) trên môi trường thử nghiệm và khởi động lại ứng dụng. Log `RequestPerf` ghi tên controller/action, trạng thái HTTP, lần đầu của route trong tiến trình, tổng thời gian, thời gian action, thời gian render kết quả, số lệnh SQL và tổng thời gian thực thi lệnh SQL. Log không ghi URL chứa ID, dữ liệu SQL hay thông tin cá nhân. Tắt sau khi đo để tránh log không cần thiết.

Thực hiện ít nhất một lượt đầu và nhiều lượt warm cùng tài khoản, cùng URL `/Employee/Index`, cùng bộ lọc, sau đó so sánh Debug và Release. `TotalMs` là thời gian backend trong pipeline sau routing; `ActionMs` và `ResultMs` là các phần MVC, còn phần chênh lệch bao gồm xác thực cookie, kiểm tra quyền, filter và middleware. `SqlMs` đo thời gian thực thi lệnh do EF báo cáo, không bao gồm toàn bộ thời gian đọc/materialize kết quả. TTFB trên trình duyệt còn có mạng, proxy và thời gian gửi byte đầu tiên.

Chưa có phiên đăng nhập thử nghiệm được cung cấp cho tiến trình đo độc lập, nên chưa đo được TTFB `/Employee/Index` sau sửa. Không coi mục tiêu dưới 300 ms là đã đạt.

## Bảo mật và giới hạn

`PermissionService` là scoped và chỉ giữ ảnh chụp quyền trong **một request**. Request sau luôn đọc lại database; quyền bị thu hồi và trạng thái khóa vẫn có hiệu lực. `SecurityStampValidator.ValidationInterval = TimeSpan.Zero` được giữ nguyên vì bảo đảm kiểm tra cookie mỗi request; việc nới khoảng kiểm tra cần một cơ chế thu hồi phiên tương đương trước khi thay đổi.

Chưa chạy tải đồng thời hoặc kiểm tra execution plan trên dữ liệu quy mô lớn. Chưa tối ưu các module chấm công tiếp nhận thiết bị theo phạm vi yêu cầu này. Không có migration hoặc thay đổi dữ liệu.
