# Hướng dẫn chấm công

> **Lưu trữ:** Phần hướng dẫn HTTP Push bên dưới mô tả luồng đã được gỡ khỏi ứng dụng. Hiện chỉ còn danh mục thiết bị, trạng thái ISUP CMS và dữ liệu chấm công đã lưu; ISUP CMS chưa tiếp nhận sự kiện chấm công. Xem `ISUP_CMS_WORKER.md` để cấu hình kết nối CMS.

## SuperAdmin

1. Mở **Quản lý chấm công → Thiết bị**. Thêm thiết bị theo chi nhánh và đặt ngưỡng cảnh báo nhận dữ liệu của thiết bị. Mã thiết bị là mã dùng cho gateway và được giữ cố định khi sửa.
2. Mở **ID nhân viên trên máy**. Nhập một ID dùng chung trên mọi máy, chọn nhân viên tương ứng và thời gian hiệu lực theo giờ Việt Nam. Ví dụ ID trên máy `6` có thể ánh xạ tới nhân viên có ID hệ thống `1`. Thời điểm bắt đầu được tính vào khoảng hiệu lực; thời điểm kết thúc không nằm trong khoảng. Chỉ người có quyền phạm vi toàn công ty được quản lý ánh xạ chung.
3. Mở **Dữ liệu chấm công** để kiểm tra sự kiện, heartbeat, lỗi tiếp nhận và các mục chưa ánh xạ. Có thể lọc và xuất Excel tối đa 10.000 dòng theo bộ lọc hiện tại.
4. Dùng **Ánh xạ** trên một sự kiện để gán nhân viên và ghi lý do. Sau khi tạo ánh xạ đúng, dùng **Xử lý lại sự kiện** để cập nhật những lượt chưa ánh xạ thuộc khoảng hiệu lực, mỗi lần tối đa 200 lượt. Hệ thống lưu người thực hiện và thời điểm.

Trạng thái thiết bị dựa trên lần cuối có dữ liệu được xác thực. Mốc liên hệ gần nhất có thể được cập nhật bởi heartbeat hoặc lỗi tiếp nhận đã xác thực. Vượt ngưỡng nhận dữ liệu là cảnh báo trên trang thiết bị, không tự động kết luận máy mất kết nối.

## Quản trị hệ thống và gateway

- Endpoint thử nghiệm là `POST /api/attendance/gateway/{deviceCode}` qua HTTPS. Cấu hình khóa ngẫu nhiên riêng cho từng thiết bị trong nguồn bí mật với tên `Attendance__GatewayKeys__{DEVICE_CODE}`. Gateway gửi khóa qua `Authorization: Bearer …`. Thiếu khóa hoặc thiết bị bị ngừng sử dụng thì yêu cầu bị từ chối.
- Gửi `multipart/form-data` với một phần `event_log` chứa đối tượng JSON UTF-8, dạng trường văn bản hoặc tệp JSON. Giới hạn tổng request 96 KiB và phần JSON 64 KiB. Gateway cần bỏ phần đính kèm ảnh và dữ liệu sinh trắc học trước khi chuyển tiếp.
- `gateway_metadata` là hợp đồng do ứng dụng này định nghĩa, khác với cấu trúc gốc của Hikvision. Các trường cho phép là `kind` (`punch`, `heartbeat`, `other`), `eventId`, `employeeCode`, `timestamp`, `method`. Sự kiện chấm công yêu cầu mã nhân viên và thời điểm có độ lệch rõ ràng, ví dụ `2026-11-30T08:00:00+07:00`. Đồng nhất ID nguồn qua các lần gửi lại và cả lần thiết bị khởi động lại. Nếu không có ID, chỉ phát hiện được lần gửi lại có cùng nội dung JSON.
- Thiếu metadata thì ghi nhận trạng thái **Chưa phân loại**. Ứng dụng lưu dữ liệu vận hành được chọn lọc, thời điểm, dấu vết và SHA-256 của `event_log`. Hiện chưa lưu payload gốc đầy đủ và chưa thể trích lại trường chưa được xác định từ dấu vết này.
- Đặt gateway trong mạng thiết bị được quản lý hoặc VPN, xác minh từng thiết bị ở gateway theo khả năng firmware và cấu hình mạng đã thử nghiệm. Khóa Bearer là cơ chế giữa gateway và HRMS. Chưa xác nhận DS-K1T342DX gốc có thể gửi khóa này, chưa cung cấp phần mềm cầu nối và chưa kích hoạt kết nối sản xuất.
- Tài liệu Hikvision xác nhận dòng DS-K1T342 có cấu hình HTTP Listening và giao thức HTTP/HTTPS. Cần mẫu multipart đã ẩn danh của đúng firmware cho lượt chấm công, heartbeat, sự kiện khác, sự kiện phát lại và kết quả thử xác thực. [Hướng dẫn chính thức Hikvision](https://www.hikvision.com/content/dam/hikvision/products/S000000001/S000000080/S000000103/S000000107/OFR000141/M000054133/User_Manual/UD25849B-C_Baseline_DS-K1T342-Series-Face-Recognition-Terminal_User-Manual_V3.0_20240219.pdf)

## Nhân viên và quản lý chi nhánh

Chấm công cá nhân, kết quả đối chiếu lịch và yêu cầu điều chỉnh thuộc Giai đoạn 2. Phạm vi truy cập cho quản lý chi nhánh sẽ được cấp sau khi chính sách quyền được duyệt.
