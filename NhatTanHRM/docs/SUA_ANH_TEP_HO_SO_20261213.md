# Sửa ảnh và tệp trong hồ sơ cá nhân – 13/12/2026

Nguyên nhân rà soát:

- Form gửi cập nhật có input Avatar, nhưng POST bỏ qua và bước duyệt không áp dụng ảnh. Các lần gửi trước đó không lưu ảnh thành chi tiết yêu cầu, nên không thể khôi phục ảnh chưa được nhận từ trình duyệt.
- Chi tiết yêu cầu chỉ định dạng metadata thành chữ, thiếu xem ảnh và liên kết tải tệp.
- Duyệt tài liệu chuyển tệp sang vị trí chính thức nhưng JSON yêu cầu giữ đường dẫn chờ duyệt; cần đọc lại đúng vị trí sau duyệt.

Theo chỉ đạo mới: ảnh đại diện cho nhân viên tự đổi trực tiếp, không cần duyệt. Đã bổ sung `MyProfile/UpdateAvatar` POST + CSRF, dùng quyền PersonalProfile.RequestChange hiện có và luôn lấy nhân viên từ tài khoản hiện tại. Form ở Hồ sơ của tôi; trang gửi yêu cầu dẫn về mục đổi ảnh, không còn input ảnh đề xuất. Mẫu/giấy tờ và các trường hồ sơ khác vẫn dùng quy trình duyệt hiện hành.

Các sửa đổi:

- EmployeeChangeFiles kiểm định 5 MB/tệp, định dạng và nội dung ảnh PNG/JPEG/WEBP, giải mã ảnh để loại ảnh hỏng, giới hạn 24 triệu điểm ảnh; kiểm nội dung tài liệu PDF/Office/ảnh.
- Lưu tên vật lý ngẫu nhiên và đường dẫn portable; lỗi lưu được dọn đúng tệp vừa tạo. Tên tệp trình duyệt Windows được chuẩn hóa. Lỗi tệp trả lại form cùng thông tin đã điền.
- Hai action RequestFile dùng chính quyền xem yêu cầu hiện hữu của nhân viên/người duyệt, kiểm chi tiết thuộc đúng yêu cầu và không nhận đường dẫn vật lý từ trình duyệt. Ảnh inline chỉ cho định dạng raster; tải tệp private/no-store, nosniff.
- Shared partial hiển thị thumbnail trước/sau nếu có ảnh và liên kết tải; báo rõ tệp bị thiếu. Yêu cầu đã duyệt đọc từ đường dẫn chính thức khi đường dẫn chờ đã được chuyển.
- Giữ ảnh cũ và snapshot lịch sử; hỗ trợ duyệt/xem ảnh trong yêu cầu cũ nếu dữ liệu ảnh thực sự đã được lưu. Không tạo migration hoặc sửa dữ liệu yêu cầu cũ.
- Ngày hiện tại trong Lịch của tôi có kích thước 24×24 px, không kéo ngang thành hình oval; kiểm mobile 390px và desktop 1280px đạt.

Kiểm tra:

- 792 kiểm tra Authorization V2/offline đạt. 18 kiểm tra mới gọi luồng controller thật với InMemory và tệp tạm: ảnh đổi trực tiếp không tạo yêu cầu, giữ audit/ảnh cũ, tài liệu chờ duyệt, đọc ảnh/tệp trước và sau duyệt, từ chối tài khoản khác/chi tiết không thuộc yêu cầu/đường dẫn vượt kho, dọn tệp khi lỗi.
- Chrome mobile mô phỏng hiển thị cả hai trang chi tiết: 2 ảnh trước/sau, liên kết tải, metadata tiếng Việt, HTML được encode và không tràn chiều ngang.
- Tệp ảnh/PDF giả phục vụ preview đã xóa đúng 6 tệp sau kiểm tra, đối chiếu tên và nội dung trước xóa; không thay đổi ảnh nhân viên có sẵn.
- Publish linux-x64 và đóng gói thành công. Chưa khởi tạo host hoặc ghi HRM_DB khi kiểm thử.

Tình trạng triển khai: bản đã sẵn sàng trong `artifacts/vps-deployment/nhattangroup-web-update.tar.gz`; đang chờ xác thực SSH để chạy kiểm tra cô lập trên VPS và cập nhật Web. Không cần đổi cấu hình SMTP, Worker, khóa bảo vệ hoặc database.


B? sung theo y?u c?u m?i: RemoveAvatar POST + CSRF d?ng c?ng quy?n t? ch?nh h? s? v? ch? l?y nh?n vi?n t? t?i kho?n ?ang ??ng nh?p. X?a li?n k?t ?nh kh?i h? s?, gi? ?nh ???c tham chi?u trong l?ch s?; kh?ng t?o y?u c?u duy?t m?i. T?ng ki?m tra offline ??t 796; 22 ki?m tra lu?ng ?nh/t?p ??t, g?m g? ?nh. Chrome mobile ki?m tra modal th?m/thay/x?a, x?c nh?n x?a v? CSRF; desktop ki?m tra hover d?u +/b?t, ?n icon khi kh?ng hover v? keyboard focus. ?? tri?n khai b?n cu?i t? `/opt/nhattangroup/staging/web-update-4TO4kN`. Login v? CSS hover m?i HTTP 200; GET RemoveAvatar tr? 405 (ch? nh?n POST), upload kh?ng ??ng nh?p tr? 401. Web v? Worker active. Kh?ng s?a schema ho?c d? li?u h? s? th?t ?? th? nghi?m.


## Sửa đường phục vụ ảnh tải lên sau publish

Ảnh đã lưu nhưng không hiển thị vì MapStaticAssets chỉ có manifest lúc publish. AuthorizationUploadBoundaryV2 nay trả PhysicalFileResult sau kiểm tra quyền hiện hữu, giới hạn đường dẫn và loại nội dung. Giữ private/no-store và nosniff.

801 kiểm tra offline đạt. Năm kiểm tra HTTP mới đạt trên Windows và Linux bằng hrm với InMemory: ảnh tạo sau khi host chạy trả đúng nội dung cho chủ sở hữu; khách 401; người khác, tệp thiếu metadata và đường dẫn ngoài kho 404. Tệp thử đã dọn, không ghi HRM_DB.

Đã triển khai Web tại /opt/nhattangroup/staging/web-update-kX1sQy. Login HTTP 200; Web/Worker active. Đối chiếu chỉ đọc xác nhận ảnh thật tồn tại và hrm đọc được. Chưa xác nhận GET ảnh Production bằng phiên đăng nhập người dùng; cần tải lại hồ sơ. Không sửa schema, dữ liệu ảnh hoặc Worker.


## Thay ảnh trên mobile, ảnh top bar và xóa ảnh trong sửa nhân viên

Đã triển khai Web từ `/opt/nhattangroup/staging/web-update-2p0m38`. Form ảnh cá nhân dùng image/*, chuẩn bị ảnh tại trình duyệt thành JPEG cạnh tối đa 1600px, rồi gửi multipart kèm CSRF. Giữ giới hạn và xác thực nội dung ở máy chủ. Có trạng thái đang lưu, chống gửi trùng, lỗi hiện trong modal và cho thử lại; thành công tải lại trang để cập nhật hồ sơ, menu và top bar. Định dạng thư viện điện thoại chỉ chuyển đổi nếu trình duyệt đọc được; nếu không, yêu cầu chọn JPG/PNG rõ ràng, không gửi tệp chưa được kiểm tra.

Top bar lấy AvatarPath của nhân viên liên kết với chính tài khoản hiện tại mỗi lần render; tài khoản chưa có ảnh hiện biểu tượng mặc định. Xóa ảnh cá nhân cũng cập nhật top bar sau redirect.

Trang sửa nhân viên có nút Xóa ảnh với xác nhận và lưu cùng form Edit hiện hữu. Giữ phân quyền/phạm vi Edit, CSRF và audit; giữ tệp vật lý để không mất lịch sử. Từ chối chọn đồng thời xóa và tải ảnh thay thế. Không đổi schema hoặc Worker.

803 kiểm tra offline đạt; 24 kiểm tra luồng ảnh/tệp đạt, gồm JSON trả lỗi và URL sau lưu. WebKit mô phỏng iPhone 13 và Chrome mô phỏng Pixel 7 đều đạt: chọn ảnh, gửi ảnh nguồn trên 6MB thành JPEG dưới 5MB kèm CSRF, báo lỗi và thử lại, tải lại sau lưu, top bar có/không có ảnh và xác nhận xóa trong sửa nhân viên. Chưa kiểm thử trên thiết bị iPhone/Android vật lý. Host preview chỉ InMemory đã dừng, không ghi HRM_DB để thử.

Sau triển khai: Login 200, JS ảnh mới 200 đúng nội dung nguồn, ảnh riêng tư không đăng nhập 401; Web và Worker active. Chưa xác nhận thao tác ảnh Production bằng phiên đăng nhập thật của người dùng.
