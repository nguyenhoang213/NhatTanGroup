# NhatTanCard

- Ứng dụng sử dụng SQL Server `NhatTanCard_DB`. Theo yêu cầu của người dùng, không khởi động bản web mẫu RAM hoặc chế độ `--browser`; dùng bản kết nối database thật để người dùng xem và thao tác.
- Người dùng đã cho phép sửa trực tiếp CSDL trong phạm vi công việc được giao. Kiểm tra đúng server, database và dữ liệu liên quan trước khi thay đổi; không áp dụng fixture kiểm thử lên database nghiệp vụ.
- Phân hệ thẻ điện tử Topup/Pincode tách dữ liệu khỏi phần thẻ mã/sêri. Giữ nguyên các quy tắc phân quyền và CSRF.
- Tất cả kiểm thử dùng project `tests/NhatTanCard.Tests.csproj`. Dữ liệu mô phỏng của kiểm thử không thay thế database chạy ứng dụng.
- Đặc tả hoàn thiện ngày 16/12/2026 yêu cầu chuẩn bị migration bảo toàn dữ liệu nhưng chưa tự cập nhật database Production hoặc publish. Không dùng quyền sửa CSDL trước đó để vượt giới hạn này.
- Cập nhật chỉ dẫn ngày 16/12/2026: người dùng cho phép tiếp tục chạy trực tiếp với database localhost hiện có, không tạo database mới, hạn chế build và không upload VPS. Được nâng cấp `localhost/NhatTanCard_DB` sau khi sao lưu và kiểm tra đúng đích; không chạy fixture kiểm thử vào database nghiệp vụ. Phạm vi cho phép này không bao gồm server bên ngoài.
