# Hướng dẫn quản trị CMS
## Bắt đầu từ đâu?

CMS là nơi nhập và quản lý nội dung; website công khai là nơi khách xem nội dung đã xuất bản. Mở `https://localhost:7240/admin` để quản trị, `https://localhost:7240/vi` để xem website. Ô Tài khoản/Email nhận tên đăng nhập hoặc email. Mật khẩu tối thiểu 8 ký tự, có chữ hoa, chữ thường, số và ký tự đặc biệt. Tài khoản `hoang2103` đã được tạo quyền SuperAdmin; tài liệu không lưu mật khẩu.

Nếu mới bắt đầu, chỉ cần làm trang chủ trước:

1. Vào **Trang chủ**, chọn **Thiết kế** trên trang đã có hoặc tạo thiết kế mới, chọn tiếng Việt.
2. Nhập tiêu đề. Slug trang chủ là `home`, website vẫn mở ở `/vi`.
3. Trong Studio, mở **Mẫu** để chèn Banner trang chủ, hoặc kéo các thành phần từ panel trái. Nhấn đúp văn bản để sửa; nhấn đúp ảnh để chọn ảnh bằng thumbnail.
4. Bấm **Xem trước**: hệ thống lưu nháp trước khi mở preview. Kiểm tra Desktop/Tablet/Mobile, Header/Footer và so sánh với phiên bản hiện tại.
5. Bấm **Áp dụng bản nháp**, xác nhận rồi mở `/vi` kiểm tra. Chỉ tài khoản có quyền xuất bản mới áp dụng được.

Xem [hướng dẫn Nhật Tân Studio](VISUAL_PAGE_BUILDER.md) cho toàn bộ chức năng thiết kế, dữ liệu động, ảnh, mẫu và Global Styles. Các hướng dẫn Section Builder bên dưới dành cho biểu mẫu nội dung cũ; trang đã lưu bằng Studio tiếp tục chỉnh trong Studio.

Chỉ lưu nháp thì website chưa thay đổi. Muốn sửa nội dung đã công khai, chỉnh và lưu nháp, xem trước rồi xuất bản lần nữa. Mỗi lần lưu có phiên bản để khôi phục. Khôi phục chỉ đưa nội dung về nháp; cần xuất bản nếu muốn đưa bản đó ra website.

**Các mục bên trái dùng làm gì?**

| Mục | Công việc |
| --- | --- |
| Trang chủ | Xếp các khối nội dung của trang đầu website |
| Trang nội dung | Tạo Giới thiệu, Chính sách và các trang riêng |
| Lĩnh vực hoạt động / Thương hiệu thành viên | Nhập lĩnh vực và thông tin các đơn vị |
| Tin tức / Tuyển dụng | Viết bài, đăng vị trí tuyển dụng |
| Thư viện hình ảnh | Tải ảnh lên trước khi chọn ảnh cho nội dung |
| Menu và Footer | Thêm liên kết xuất hiện ở đầu và cuối website |
| Cài đặt website | Nhập giới thiệu doanh nghiệp, địa chỉ, điện thoại và email |
| Hồ sơ ứng viên / Liên hệ | Xem thông tin khách gửi qua các biểu mẫu |
| Tài khoản và phân quyền | Tạo tài khoản và cấp quyền cho người quản trị |

Trang riêng hoặc bài viết mới không tự tạo mục trên menu. Vào **Menu và Footer**, tạo hoặc sửa mục slug `header`, thêm nhãn và đường dẫn, rồi lưu/xuất bản menu. Mỗi nội dung, menu, cài đặt và bản tiếng Anh được xuất bản riêng. Danh sách trống nghĩa là chưa có nội dung trong mục đó; dùng **Thêm nội dung**. CLI tạo tài khoản không tự tạo bài, trang mẫu hoặc xuất bản nội dung.

Logo mặc định đã lấy nguyên tệp từ HRM theo yêu cầu và được lưu riêng trong website. Có thể chọn logo công khai khác bằng ảnh đại diện của cài đặt `group` nếu cần.


## Đăng nhập và phân quyền

Vào `/admin`, đăng nhập bằng tài khoản đã được tạo qua lệnh initialize hoặc bởi SuperAdmin. SuperAdmin quản lý tài khoản và quyền; Admin quản lý nội dung website; Editor chỉ thao tác với từng quyền được đánh dấu. Các quyền được kiểm tra phía server. Quyền sửa không tự cấp quyền xuất bản. Không thể xóa, hạ quyền hoặc vô hiệu hóa SuperAdmin qua CMS; không thể tự vô hiệu hóa tài khoản đang dùng. Tạo tài khoản mới cần mật khẩu mạnh riêng.

## Chuẩn bị website lần đầu

1. Tải logo/hình ảnh được phép công bố vào Thư viện hình ảnh; nhập Alt Text và thư mục.
2. Mở Cài đặt website, nội dung slug `group`, nhập giới thiệu, địa chỉ, điện thoại, email, bản đồ; chọn ảnh đại diện làm logo. Logo mặc định đã lấy từ HRM theo yêu cầu; website giữ bản sao riêng của tệp hình ảnh.
3. Mở Trang nội dung, cập nhật Giới thiệu, Liên hệ và Chính sách bảo mật. Trang Giới thiệu đã có các khối placeholder cho tổng quan, timeline, tầm nhìn/sứ mệnh, giá trị cốt lõi, lãnh đạo và thành tựu. Chỉ nhập lịch sử/số liệu được xác nhận.
4. Cập nhật Khách sạn, Nhà hàng, Cafe ở Lĩnh vực; tạo các thương hiệu có lĩnh vực, địa điểm, gallery, tiện ích, địa chỉ và liên kết đặt phòng/website.
5. Hoàn thiện trang chủ bằng Section Builder. Các số 9/2/11 theo yêu cầu ban đầu là dữ liệu nháp có thể sửa, đổi tên hoặc sắp xếp.
6. Menu và Footer: slug `header` cho đầu trang, `footer` cho liên kết nhanh, `footer-social` cho liên kết mạng xã hội. Chỉnh nhãn/URL, thêm mục con tối đa 3 cấp, đổi thứ tự bằng nút ↑ ↓. Liên kết nội bộ bắt đầu bằng `/vi/` hoặc `/en/`; liên kết ngoài dùng HTTPS.
7. Lưu nháp, xem trước, rà soát placeholder, liên kết và bản dịch; sau đó xuất bản từng nội dung. Cài đặt và menu cũng cần xuất bản riêng cho từng ngôn ngữ.

## Quy trình nội dung

Chọn module và ngôn ngữ → Thêm nội dung → nhập tiêu đề, slug, mô tả, nội dung, ảnh và SEO → Lưu bản nháp. Slug tự tạo từ tiêu đề, bỏ dấu tiếng Việt, có thể sửa nhưng không được trùng. Nội dung đã xuất bản vẫn giữ URL và nội dung cũ khi chỉnh nháp.

Xem trước mở trang thật bằng dữ liệu nháp **đã lưu**. Nút Xem mobile mở khung 390px. Khi xuất bản ngay, snapshot nháp trở thành công khai và cache được xóa. Hẹn giờ nhập theo **UTC**: ví dụ 09:00 giờ Việt Nam là 02:00 UTC. Khi đến thời điểm, truy vấn công khai dùng snapshot đã hẹn, độc lập với các chỉnh sửa nháp sau đó. Không cần Worker hay publish mã nguồn lại. Đặt lịch mới sau khi lịch cũ đã tới hạn giữ nguyên snapshot đang hiển thị.

Ẩn nội dung gỡ bản công khai và hủy lịch. Xóa/lưu trữ giữ lịch sử nhưng gỡ khỏi module và website. Lịch sử phiên bản → Khôi phục chỉ cập nhật bản nháp, vẫn cần xuất bản nếu muốn công khai. Nếu có người khác đã lưu, thông báo xung đột yêu cầu tải lại để không ghi đè thay đổi.

## Section Builder

Mở một khối để chỉnh sửa. Có 15 template: Hero, văn bản, ảnh, văn bản/ảnh, video, thống kê, lĩnh vực, thương hiệu, gallery, timeline, tin tức, tuyển dụng, CTA, bản đồ, khoảng cách.

- Thêm khối: chọn loại → Thêm section. Kéo khối để thay đổi thứ tự, hoặc dùng ↑ ↓.
- Nhân bản tạo ID section mới. Ẩn/Hiện không xóa nội dung. Xóa section chỉ tác động nháp đến khi xuất bản.
- Ảnh chọn từ thư viện dùng chung; gallery và hero chọn nhiều ảnh bằng Ctrl/⌘. Hero tự chuyển ảnh và có nút tiếp theo; người dùng giảm chuyển động sẽ không bị tự chuyển ảnh.
- Màu nền gồm kem/trắng/đen/đỏ; căn trái/giữa/phải; khoảng cách gọn/chuẩn/rộng; bố cục chuẩn/đảo cột/rộng. Đây là template cố định để giữ giao diện nhất quán.
- Thống kê và timeline có danh sách mục, thêm/xóa/đổi thứ tự trực tiếp. Các khối lĩnh vực/thương hiệu/tin tức/tuyển dụng lấy nội dung **đã xuất bản** của ngôn ngữ hiện tại.
- Video dùng URL tệp HTTPS hoặc nội bộ, không nhận mã embed tùy ý. Bản đồ dùng địa chỉ tìm kiếm Google Maps. Nút gồm nhãn và URL. Không có trình chèn JavaScript.

## Thư viện ảnh

Mỗi lượt tối đa 10 ảnh, 10MB/ảnh; JPEG, PNG hoặc WebP. Hệ thống kiểm nội dung ảnh, tạo bản WebP tối đa 2200px và thumbnail tối đa 600px, giữ bản gốc ngoài wwwroot. Thư mục là nhãn có thể nhập lúc upload hoặc đổi trên từng ảnh để di chuyển.

Cắt ảnh: mở “Cắt ảnh thành bản mới”, nhập rộng/cao 100–2200px; hệ thống cắt giữa ảnh theo tỷ lệ đó và tạo tài nguyên mới. Ảnh gốc và mọi nội dung đang dùng ảnh cũ không bị thay đổi. Bấm xem ảnh để mở bản lớn. Nhập tên/alt/mô tả rồi lưu. Không thể xóa ảnh còn được nội dung nháp, xuất bản, lịch hẹn hoặc lịch sử phiên bản sử dụng.

## Ngôn ngữ

Vào Ngôn ngữ & bản dịch để xem cặp VI/EN hoặc lọc phần thiếu bản dịch. “Tạo bản dịch” mở nội dung mới có cùng TranslationKey; nếu đã có thì mở bản dịch hiện tại. Nội dung, slug, SEO, section, menu/footer được nhập và xuất bản độc lập. Chuyển ngôn ngữ trên website giữ trang tương ứng khi bản dịch đã xuất bản; nếu chưa có, lựa chọn ngôn ngữ đó được vô hiệu hóa. Không tự dịch hoặc hiển thị nội dung tiếng Việt trong bản tiếng Anh.

## Tuyển dụng, ứng viên và liên hệ

Tin tuyển dụng nhập địa điểm, bộ phận, thương hiệu, mô tả công việc/yêu cầu/quyền lợi trong rich text, hạn nhận hồ sơ UTC. Tin chưa xuất bản hoặc hết hạn không nhận ứng tuyển. Ứng viên cần đồng ý xử lý dữ liệu và tải CV PDF tối đa 5MB. Hồ sơ và liên hệ được lưu ngay, không gửi email tự động.

Vào Hồ sơ ứng viên/Liên hệ → tìm kiếm/lọc trạng thái → đọc nội dung → nhập ghi chú nội bộ và đổi Mới/Đang xử lý/Hoàn tất/Từ chối. Tải CV cần quyền xem hồ sơ và được ghi nhật ký. URL tệp gốc không được công khai.

## SEO và theo dõi

SEO của nội dung có Meta Title/Description. Hệ thống tự tạo canonical, OG, hreflang, JSON-LD, sitemap và robots. Redirect 301 quản lý tại SEO, nhập đường dẫn nguồn và đích; chỉ áp khi URL nguồn không có trang đang tồn tại. Không redirect `/admin`.

Cài đặt `group` có Google Analytics Measurement ID dạng `G-…` và mã xác minh Search Console. Để trống để tắt. Không dán script. Quyết định bật Analytics cần đi cùng chính sách bảo mật đã được tổ chức phê duyệt; hệ thống chưa có trình quản lý consent cookie riêng.
