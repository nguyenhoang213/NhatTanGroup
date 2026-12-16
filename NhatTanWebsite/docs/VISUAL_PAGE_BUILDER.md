# Hướng dẫn Nhật Tân Studio

## Mở trình thiết kế

Chạy `scripts/Run-Local.ps1`, mở https://localhost:7240/admin và đăng nhập bằng tài khoản CMS. Chọn Trang chủ hoặc Trang nội dung rồi chọn **Thiết kế**. Với Lĩnh vực, Thương hiệu và Tin tức, tiếp tục sửa thông tin chung/SEO trong biểu mẫu và mở Studio để thiết kế phần nội dung chi tiết. Tuyển dụng, hồ sơ ứng viên, liên hệ và cài đặt giữ nghiệp vụ hiện tại.

Trang mới cần tên và đường dẫn. Đường dẫn, thông tin SEO và các trường nghiệp vụ vẫn quản lý trong **Thông tin chung**. Nút VI/EN trên thanh công cụ mở bản dịch tương ứng hoặc tạo bản dịch liên kết; mỗi ngôn ngữ có bản nháp và bản xuất bản riêng.

## Thiết kế trang

1. Chọn **Thành phần** hoặc **Mẫu** ở bên trái. Kéo vào vị trí muốn chèn, hoặc nhấn để thêm. Có bố cục 1–4 cột, thành phần cơ bản, slideshow, gallery, tabs, accordion, bản đồ và biểu mẫu liên hệ.
2. Nhấn đúp vào văn bản để sửa trực tiếp. Chọn thành phần để sửa **Nội dung**, **Kiểu dáng**, **Nâng cao** bên phải. Tab **Cấu trúc** cho phép chọn và sắp xếp thành phần lồng nhau.
3. Dùng các nút lên/xuống, nhân bản, ẩn/hiện, xóa trên panel phải. Thành phần bị ẩn vẫn còn trong cấu trúc để bật lại. Hoàn tác/làm lại nằm trên thanh công cụ.
4. Nhấn đúp ảnh để mở thư viện có thumbnail. Tìm kiếm, lọc thư mục hoặc upload ảnh; chỉnh Alt Text, tỷ lệ, vị trí và cách hiển thị trong thuộc tính ảnh. Có thể kéo ảnh từ tab Ảnh vào trang.
5. Kiểm tra Desktop, Tablet, Mobile. Hai panel có thể thu gọn. Trang nội dung cho phép bật/tắt tiêu đề và ảnh đại diện có sẵn khi thiết kế cần bố cục riêng.

Thư viện có 12 mẫu Nhật Tân Group. **Lưu mẫu** lưu thành phần đang chọn hoặc toàn bộ bố cục để dùng lại; mẫu được chèn thành bản sao có thể chỉnh độc lập. Mẫu không phải trang công khai.

### Đặt vị trí tự do và chồng lớp

Khối được thêm mới bằng nhấn chọn, kéo từ thư viện hoặc chèn mẫu mặc định dùng **Tự do · có thể chồng lớp**, gồm cả tiêu đề, văn bản, ảnh, nút và container lồng bên trong mẫu. Studio ghi lại tọa độ trước khi chuyển để giữ vị trí và khoảng cách ban đầu. Định dạng trong cùng đoạn văn, cấu trúc bảng/danh sách và phần bên trong widget tương tác được giữ thành nhóm để tiếp tục hoạt động. Mẫu đã lưu khi chèn lại cũng được bật di chuyển tự do.

Với thành phần đã lưu trong trang, chọn thành phần rồi đổi **Cách di chuyển** ở đầu panel phải nếu muốn chuyển chế độ. Giữ nút di chuyển ✥ trên khung thành phần để kéo theo mọi hướng trong khối chứa. Nhập **X/Y** để đặt tọa độ chính xác; dùng **Lên trước / Xuống sau** hoặc ô **Lớp** để sắp chồng. Thành phần bị che có thể chọn trong tab **Cấu trúc**.

Vị trí được tính từ khối cha. Thành phần cấp trang được tạo khối chứa riêng khi chuyển sang tự do. Các thành phần đang có chỉ thay đổi khi người dùng bật chế độ này. Đổi về **Theo bố cục** để bỏ tọa độ và kích thước cố định, trở lại cách xếp bình thường.

Mặc định bật **Tự xếp dọc trên Tablet/Mobile** tại chiều rộng 768px trở xuống. Khi đang tự xếp, X/Y tạm khóa; chuyển về Desktop để chỉnh vị trí hoặc bỏ tùy chọn này nếu muốn giữ bố cục chồng lớp ở kích thước nhỏ. Luôn xem trước cả ba kích thước trước khi xuất bản. Tọa độ, lớp và chế độ di chuyển được lưu trong cùng bản nháp, Project JSON và lịch sử phiên bản.

### Kéo đổi kích thước

Nhấn chọn văn bản, ảnh, nút hoặc khối nội dung để hiện tám tay nắm ở góc và cạnh. Kéo góc để đổi cả chiều rộng/cao, kéo cạnh để đổi một chiều. Thay đổi kích thước khung văn bản không tự đổi cỡ chữ; cỡ chữ chỉnh trong **Kiểu dáng**. Khối chứa tự tăng chiều cao khi cần để chứa thành phần tự do vừa kéo giãn. Kích thước lưu cùng bản nháp, có thể Undo/Redo và mở lại. Khi bật tự xếp trên màn hình nhỏ, chiều rộng/cao tự thích ứng để đọc nội dung; kiểm tra ở Desktop hoặc tắt tự xếp để thiết kế kích thước riêng.

### Màu đơn và dải chuyển màu

Trong **Kiểu dáng**, nhấn ô màu để mở bảng chọn màu. Bảng mở cạnh ô đã chọn và bám theo khi cuộn panel; khi ô màu cuộn ra ngoài vùng nhìn, bảng tự đóng.

Kéo xuống **Nền chuyển màu** để chọn một trong sáu dải màu có sẵn. Nhấn mẫu sẽ áp dụng cho thành phần đang chọn. Có thể tự chọn **Màu đầu/Màu cuối**, chọn **Tuyến tính** rồi nhập góc 0–360 độ, hoặc **Tỏa tròn**, sau đó bấm **Áp dụng dải màu**. **Bỏ dải màu** chỉ bỏ nền chuyển màu. Dải màu được lưu vào CSS của bản nháp và dùng chung trong preview/public sau khi xuất bản.

### Ảnh minh họa trong thẻ

Thẻ nội dung và các khối ảnh mới dùng ảnh giữ chỗ trung tính **Chọn hình ảnh**. Nhấn đúp để chọn ảnh thật từ thư viện. Các thẻ cũ dùng logo làm ảnh giữ chỗ tự sinh được đổi sang ảnh trung tính khi mở Studio; chỉ lưu vào bản nháp khi người dùng lưu/chỉnh sửa. Ảnh đã chọn từ Media Library và logo nhận diện của Header/Footer được giữ nguyên. Website công khai tiếp tục dùng bản đã xuất bản cho đến khi áp dụng bản nháp.

### Bản đồ từ địa chỉ hoặc liên kết

Thêm **Bản đồ**, chọn khối rồi nhập vào **Nội dung → Địa chỉ / Link Google Maps**. Có thể dùng địa chỉ, tọa độ, link địa điểm Google Maps, link rút gọn maps.app.goo.gl hoặc mã iframe nhúng. Studio chuyển liên kết thành URL nhúng an toàn; ô nhập có thể đổi sang URL đã chuẩn hóa sau khi xác định vị trí. Link có tọa độ địa điểm sẽ dùng tọa độ ghim, thay vì tọa độ tâm khung nhìn.

Đợi thông báo đang xác định vị trí kết thúc trước khi kiểm tra bản đồ. Lưu và preview cũng chờ việc xác định liên kết đang chạy. Nếu mạng không tải được link rút gọn, dùng địa chỉ hoặc link nhúng đầy đủ. Google hướng dẫn lấy mã nhúng qua **Share or embed map → Embed a map → Copy HTML** trong [trợ giúp Google Maps](https://support.google.com/maps/answer/7101463?hl=en).

Kéo tay nắm trên khối bản đồ để đổi kích thước; iframe bên trong đổi theo khung. Mặc định bản đồ cao 400px, tự xếp trên màn hình nhỏ cao 320px. Trong Studio, nhấp vào bản đồ dùng để chọn khối; thao tác bản đồ thực tế kiểm tra trong preview. Link không hợp lệ hiển thị thông báo; có thể giữ trong nháp nhưng cần sửa trước khi xuất bản. Chỉ địa chỉ nhúng Google đã kiểm tra mới được đưa vào iframe; không cho chèn JavaScript hoặc iframe tùy ý.

Các khối **Dữ liệu CMS** lấy nội dung đã xuất bản: chọn nguồn, danh mục, số lượng, thứ tự và bố cục. Khi nguồn thay đổi và được xuất bản, trang dùng khối dữ liệu sẽ cập nhật. Nội dung nháp của nguồn không được đưa lên website.

Header/Footer dùng chung thiết kế trong module Menu. Khối Điều hướng lấy danh sách menu hiện tại; sửa và kéo thả thứ tự/cấp menu ở phần thông tin chung. Khối Ngôn ngữ tạo liên kết theo trang và ngôn ngữ đang hiển thị.

## Lưu, xem trước và áp dụng

Studio tự lưu sau khi chỉnh sửa; xem trạng thái lưu ở chân trình thiết kế. **Lưu bản nháp** lưu ngay. Nếu có lỗi lưu hoặc xung đột phiên bản, giữ tab đang mở và xử lý thông báo trước khi thoát.

**Xem trước** lưu bản nháp trước khi mở tab mới. Trang xem trước dùng layout, Header/Footer, CSS, font và renderer của website. Thanh trên cùng ghi rõ **Bạn đang xem bản nháp. Nội dung này chưa được xuất bản.** Chọn kích thước Desktop/Tablet/Mobile hoặc chuyển giữa bản hiện tại, bản nháp và so sánh cạnh nhau. Biểu mẫu trong preview bị chặn gửi thật; liên kết và các tương tác giao diện vẫn có thể kiểm tra.

Nhấn **Áp dụng bản nháp**, kiểm tra modal rồi xác nhận xuất bản. Hệ thống kiểm tra quyền, nội dung, phiên bản và dấu vân tay của chính bản vừa xem. Nếu bản nháp đã thay đổi, phải tải lại preview; không tự xuất bản bản mới hơn. Khi điều hướng iframe sang trang khác, quay về bản nháp gốc trước khi áp dụng. Website cập nhật ngay và làm mới cache, không cần build ứng dụng.

**Lịch sử** cho phép khôi phục một phiên bản vào bản nháp. Sau khôi phục, xem trước và áp dụng để đưa phiên bản đó lên website. Bản đang hoạt động được giữ trong lịch sử. Lưu nháp và xem trước không thay đổi nội dung công khai.

## Thiết kế toàn website và phân quyền

Mở **Thiết kế toàn website** để chỉnh màu thương hiệu, chữ/nền, font, cỡ H1–H6, container, khoảng cách và góc nút. Lưu bản nháp trước; áp dụng Global Styles là thao tác riêng và ảnh hưởng toàn website. Thành phần kế thừa thiết lập chung khi chưa có tùy chỉnh riêng.

Tài khoản phải có quyền sửa module để dùng Studio và preview; quyền xuất bản được kiểm tra riêng tại backend. Upload cần quyền tạo Media; quản lý mẫu và Global Styles cần quyền tương ứng. Preview yêu cầu đăng nhập, không được lập chỉ mục và không dùng cache công khai.

## Dữ liệu hiện có

Trang chưa dùng Studio tiếp tục hiển thị renderer cũ. Khi mở Studio, nội dung cũ được dựng thành component để chỉnh sửa; chỉ lưu khi người dùng thao tác. Không tự ghi chuyển đổi hàng loạt. Thông tin chung, ảnh, bản dịch và SEO vẫn được giữ. Project JSON, HTML/CSS đã làm sạch và Global Styles nằm trong snapshot JSON hiện có, không cần thay đổi schema database.

Không cho chèn JavaScript tùy ý, iframe tùy ý hoặc mã HTML/CSS không an toàn. Bản đồ, biểu mẫu và dữ liệu động dùng component do server dựng. GrapesJS chỉ tải trong trình thiết kế, không tải trên website công khai.
