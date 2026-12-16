# Quy tắc nghiệp vụ và điểm xác nhận

## Phân quyền động — giai đoạn nền tảng

- Quyền hiệu lực mặc định từ chối; SuperAdmin được nhận diện qua vai trò Identity hiện có.
- Quyền trực tiếp của tài khoản có thể cho phép hoặc từ chối; từ chối chỉ ghi đè trong phạm vi cùng áp dụng.
- Phạm vi hiện hỗ trợ: toàn hệ thống, chi nhánh, phòng ban và dữ liệu của chính nhân viên liên kết.
- Giai đoạn này chưa thay thế `[Authorize]` cũ và chưa tạo giao diện chỉnh quyền. Không dùng PermissionService như ranh giới bảo mật cho endpoint cho tới khi endpoint được chuyển đổi và kiểm thử riêng.
- Không tự thay đổi/xóa tài khoản SuperAdmin khi chưa xác minh dữ liệu thực tế và chưa có quyết định của người quản trị.

## Chấm công

- Ánh xạ dùng cặp thiết bị và mã trên thiết bị, xét hiệu lực tại lúc sự kiện được ghi nhận. Mã trên máy có thể trùng giữa các thiết bị. Dùng giờ Việt Nam UTC+07:00 trên giao diện và lưu thời điểm tuyệt đối.
- Đồng bộ thấy lỗi không sửa hồ sơ nhân viên hoặc bản ghi lịch. Ánh xạ chỉ bổ sung kết quả xử lý và lịch sử, giữ định danh và thời điểm tiếp nhận của sự kiện.
- Xác nhận firmware, mã sự kiện, vòng đời mã chống trùng, thời gian thiết bị, xác thực tại gateway, lưu giữ dữ liệu thô, log và chính sách cảnh báo trước khi triển khai thật.
- Xác nhận cách ghép lượt cho từng khung giờ, cửa sổ vào/ra, xác định ca qua đêm và điều động trước Giai đoạn 2.

## Những quyết định nghiệp vụ cần xác nhận theo giai đoạn

| Giai đoạn | Quyết định |
| --- | --- |
| 3 | Nghỉ phép cấu hình trên danh mục. Giờ tính theo phần lịch giao với đơn, ngày nghỉ cả ngày chỉ tính ngày có giờ làm, công và ngày lẻ cần người duyệt xác nhận. Tăng ca yêu cầu giới hạn đã xác nhận theo chi nhánh và dùng bộ hệ số chung có phiên bản. Lương giờ và quy tắc làm tròn tiền thuộc phân hệ tiền lương. |
| 4 | Chính sách quy đổi giờ thành công, công hưởng lương, xử lý thiếu dữ liệu, điều chỉnh và quyền mở khóa kỳ công. |
| 5 | Phạm vi xem lương, hình thức trả lương, nguồn lương theo hiệu lực, công thức và phương thức tính thuế/bảo hiểm đã được người có thẩm quyền xác nhận. |
| 6 | Phân quyền giao việc liên chi nhánh, nghiệm thu, thay đổi deadline, lịch định kỳ và thông báo. |

Giờ làm, số công và số công hưởng lương là ba đại lượng riêng. Thời gian làm ngoài ca chỉ được đưa vào phần tăng ca trả lương sau khi xác nhận nghiệp vụ. Dữ liệu đã chốt cần snapshot và luồng điều chỉnh có kiểm toán.

## Phân loại và hệ số tăng ca

- Dùng giờ Việt Nam. Ban ngày từ 06:00 đến trước 22:00, ban đêm từ 22:00 đến trước 06:00. Tách theo nửa đêm, mốc giờ và vị trí nghỉ giữa giờ. Ngày lễ đang sử dụng được ưu tiên; ngày có ca đã công bố là ngày thường; ngày nghỉ được ghi rõ trên lịch là căn cứ nhận diện ngày nghỉ hằng tuần trong luồng hiện tại. Nếu vừa có ca vừa có ngày nghỉ hoặc thiếu lịch, cần kiểm tra. Không suy ra ngày nghỉ từ thứ trong tuần.
- Với ban đêm ngày thường, xét phần tăng ca ban ngày của cùng buổi tối hoặc khoảng đã xác nhận trước đó. Khi qua nửa đêm, phần buổi tối vẫn là căn cứ nhưng loại ngày và hệ số lấy theo ngày của từng khoảng.
- Hệ số nhập theo phần trăm, lưu `decimal(28,8)`. Mỗi lần lưu tạo một bản ghi có ngày hiệu lực và người cập nhật. Nếu cùng ngày hiệu lực, dùng phiên bản lưu sau. Phiên bản hiện hành chưa xác nhận sẽ chặn xác nhận tính lương; không lùi về bản cũ để bỏ qua bước này.
- Thành tiền bằng lương giờ nhân số giờ xác nhận nhân phần trăm chia 100. Mô-đun tăng ca giữ khoảng đã xác nhận và phiên bản hệ số; phát hành bảng lương sẽ lưu thêm lương giờ, thành tiền và quy tắc làm tròn đã duyệt. Không tự lấy số giờ/ngày hoặc số công/tháng.

SuperAdmin được khởi tạo một lần. Nếu có nhiều chủ sở hữu, cần xác nhận UserId trước khi sửa dữ liệu.

## Quy tắc phân quyền động (bổ sung 30/11/2026)

- Không có grant hợp lệ thì từ chối. SuperAdmin được nhận diện bởi Identity role hiện hữu, có quyền toàn hệ thống và không chịu ảnh hưởng của UserPermission deny/scope.
- Cộng quyền từ nhiều role và quyền cấp thêm trực tiếp. Từ chối riêng chỉ chặn trong tài nguyên/phạm vi bị từ chối; grant ở phạm vi khác không bị xóa.
- Company bao phủ toàn hệ thống; Branch/Department phải có ID đã tồn tại; Self chỉ áp dụng cho EmployeeID liên kết từ tài khoản trên máy chủ. Không tin ID phạm vi do client gửi.
- Tài khoản không hoạt động hoặc đang bị khóa không được cấp quyền bởi PermissionService.
- Quyền được đọc từ DB mỗi request, không lưu thành role/permission claim cố định. Sau thay đổi, request kế tiếp phải dùng kết quả mới.
- Thao tác tạo/sửa/xóa vai trò, gán quyền/role và phục hồi SuperAdmin có transaction/audit; không ghi mật khẩu hay token vào audit.
- Chỉ SuperAdmin quản lý role/quyền trong giai đoạn hiện tại. Vai trò hệ thống cũ Admin/Employee được giữ lại và seed quyền tương thích; các role system được bảo vệ khỏi xóa/đổi tên trong UI.
- Không tự động lựa chọn khi có nhiều SuperAdmin. Migration phải dừng trước khi thay đổi schema/dữ liệu; quản trị viên xác minh UserId và xử lý riêng.
- Truy vấn danh sách phải áp scope ở DB trước khi phân trang/đếm/xuất. Nếu endpoint chưa lọc được phạm vi, phải từ chối; không tải toàn bộ rồi ẩn ở client.
- Thay quyền không thay đổi dữ liệu nghiệp vụ; việc gán role SuperAdmin bị cấm qua chức năng thường và có trigger DB bảo vệ một thành viên duy nhất.

### Vấn đề chưa xác nhận

Số SuperAdmin hiện có trong SQL Server đang dùng chưa truy vấn được. Chưa xác nhận quyền cũ Admin có thực sự cần phạm vi toàn công ty ở toàn bộ module nhạy cảm; migration giữ mapping tương thích với khả năng truy cập hiện tại. Chưa xác nhận việc cho phép tài khoản thường gán các quyền quản trị tài khoản ở ngoài SuperAdmin; UI role/user permissions hiện giữ quyền thay đổi phân quyền chỉ cho SuperAdmin.