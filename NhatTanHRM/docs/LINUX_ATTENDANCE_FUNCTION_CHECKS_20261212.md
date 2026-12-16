# Kiểm tra máy chấm công trên Linux – 12/12/2026

Web Development chạy localhost:5086, Worker chạy Linux/WSL, dùng HRM_DB hiện hữu. Không tạo database, không áp migration, không chạy Worker Production hoặc xóa dữ liệu để kiểm thử.

## Kết quả trên máy thật

| Chức năng | Kết quả |
| --- | --- |
| Đăng ký, xác thực, duy trì kết nối | MCCNH và MCCTEST2 online. Đã cho phép đủ 12 Device ID đang hoạt động; 10 máy còn lại offline nên chưa thử trực tiếp. MCCTEST cũ đã gỡ không được mở lại. |
| Đồng bộ hồ sơ nhân viên | Hàng đợi đã xử lý lệnh và có các hồ sơ được đọc lại xác nhận. Đợt tổng có cả hồ sơ hoàn tất, mẫu không tương thích, lỗi và mục cần đối chiếu; không coi toàn bộ đợt là thành công. |
| Đổi tên ID 6 trên MCCTEST2 | Đã ghi tên theo hồ sơ được người vận hành xác nhận. Dùng thao tác sửa riêng tên, đọc lại tên và giữ nguyên các thuộc tính quyền cùng mẫu trên máy. |
| Thu và lưu vân tay trên web | Phiên người dùng tại vị trí 4 nhận 512 byte, chất lượng 86/100; Save hoàn tất và đọc lại đúng mẫu trên máy lúc 22:08. Các lần đồng bộ về sau có thể yêu cầu đối chiếu nếu mẫu tại máy đã khác. |
| Thu vân tay từ Worker | Vị trí 5 nhận 512 byte, chất lượng 88/100. Mẫu được lưu mã hóa ở trung tâm. Máy từ chối đăng ký thêm vì vân tay đã tồn tại ở ID 6; không ép ghi đè hoặc xóa vị trí khác để vượt kiểm tra trùng. |
| Đọc thẻ | Đã đọc và đối chiếu danh sách thẻ của ID 6. Danh sách không có thẻ; chưa thử quẹt thẻ và ghi/xóa thẻ thật. |
| Khuôn mặt MCCNH | Máy xác nhận hỗ trợ thu và đăng ký khuôn mặt; đã đọc xác nhận hồ sơ ID 6 và mẫu khuôn mặt đang có. Đã mở đường truyền ảnh tạm trong LAN. Chưa thử một lượt thu khuôn mặt mới với người đứng trước máy. |
| Nhận công MCCNH | Có sự kiện mới về hệ thống; đồng hồ tại thời điểm kiểm tra đúng UTC+7. |
| Nhận công MCCTEST2 | Phát hiện máy đặt UTC+8, lệch gần 59 phút. Người dùng tự chỉnh giờ. Sau đó đã nhập hai lượt ID 6 lúc 22:21:00 và 22:21:02, nhận lúc 22:22:34; lượt lịch sử không có lỗi lưu. |
| Kênh sự kiện MCCTEST2 | Đã xác nhận nhận bằng đọc lịch sử; chu kỳ kiểm thử Linux là 1 phút. Chưa xác nhận callback thời gian thực của máy vân tay. |

## Các sửa chữa cần thiết

- Bật riêng `LinuxBiometricTrial` trong Development Linux để xử lý hàng đợi; vẫn giữ mặc định tắt và các giới hạn IP, cổng, Device ID.
- Giữ khóa tiến trình Windows; Linux dùng khóa tệp độc quyền và quyền owner-only. Đã thử loại trừ giữa hai tiến trình thật và giải phóng khi kết thúc.
- Hàng đợi Linux chỉ xử lý máy hoạt động trong danh sách được phép, gồm nhận IPC, phục hồi và tự gửi lại. Probe/ReadUsers có thể được phục hồi sau khi mất thông báo IPC.
- Bật bộ điều phối đồng bộ hàng loạt cho phiên Development Linux được bật rõ ràng. Development thông thường không tự chạy luồng này; Production giữ cách đăng ký hiện có.
- Chuẩn hóa khả năng dùng chung kho khóa qua API Data Protection: giữ ID khóa, mã hóa khóa trên Linux bằng chứng thư và trên Windows bằng DPAPI. Không xuất, sao chép hay thay thế dữ liệu sinh trắc trong CSDL để chuyển khóa. Các fallback khóa thiết bị dạng rõ đã được loại khỏi cấu hình riêng sau khi xác minh cả 12 khóa đọc được trực tiếp.
- Bổ sung chi tiết lỗi thu mẫu an toàn, lỗi giải mã rõ nguyên nhân, và xử lý graph EF sau lỗi lưu để tránh lặp lại dữ liệu lỗi khi ghi trạng thái.
- Trong quá trình chuyển khóa đã có thao tác xử lý nhầm tệp khóa Linux. Khóa gốc đã được khôi phục, sau đó kiểm tra đọc dữ liệu thực tế trên cả hai hệ điều hành; không xóa bản ghi sinh trắc. Không giữ bản sao database hoặc tệp khóa không mã hóa.

## Kiểm tra tự động

| Bộ kiểm tra | Kết quả |
| --- | --- |
| Nghiệp vụ sinh trắc trên Linux | 326 đạt: thu/lưu/đồng bộ, đối chiếu danh tính, chống trùng, thẻ, khuôn mặt, ghi đè có xác nhận, hủy/timeout, quyền và dữ liệu nhạy cảm. Dùng dữ liệu mô phỏng trong RAM. |
| Chấm công trên Linux | 150 đạt; không dùng thiết bị hoặc ghi fixture lên HRM_DB. |
| Authorization V2 | 615 đạt; không mở kết nối CSDL thật. |
| Tương thích Linux và native ABI | 160 đạt tại lượt kiểm tra trước khi mở sinh trắc thực tế; có đối chiếu cấu trúc SDK với header Linux, callback từ luồng native, khóa tiến trình và IPC thực. |
| Giải mã mẫu hiện hữu | Đã kiểm tra đọc từng mẫu đang hoạt động trên Windows và Linux, chỉ xuất số đếm; byte mẫu được xóa khỏi bộ nhớ sau khi kiểm tra. Xem hai tệp kết quả trong artifacts/isup-linux-probe/templates-readable-*.json. |

Những nhánh xóa, thay nhân viên và ghi đè dữ liệu đã được kiểm bằng mô phỏng; không thực hiện xóa/ghi đè mẫu cũ trên máy thật chỉ để thử. Các bản ghi lịch sử, ánh xạ và nhật ký của MCCTEST cũ được giữ lại. Bản ghi mẫu ID 4 vẫn tồn tại và được người dùng cập nhật qua web sang nguồn MCCTEST2; không suy diễn việc đổi nguồn thành xóa mẫu.

## Giới hạn còn lại

- Cần người vận hành và thiết bị phù hợp để thử thu khuôn mặt mới, quẹt thẻ, ghi/xóa thẻ thật.
- Cần các máy còn lại online để kiểm tra trực tiếp từng model/firmware.
- Các mục `Conflict`, `OverwriteConfirmationRequired`, `VerificationRequired` cần đối chiếu; không tự ép ghi đè khi chỉ được xác nhận đổi tên.
- Tiện ích chuyển khóa chỉ phục vụ chuyển tiếp hiện tại. Cần xét lại đồng bộ khóa nếu tiếp tục chạy đồng thời Windows/Linux tới đợt xoay khóa tự động tiếp theo.

Web và Worker được giữ chạy để tiếp tục kiểm tra thực tế; không có commit, push hoặc thay đổi migration.
