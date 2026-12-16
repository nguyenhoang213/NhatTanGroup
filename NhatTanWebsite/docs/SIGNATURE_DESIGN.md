# Nhật Tân Signature — giao diện website công khai

Thiết kế ngày 14/12/2026. Phong cách hospitality sang trọng: ivory, xanh trầm, đỏ thương hiệu, champagne; ảnh lớn, bố cục editorial, nhiều khoảng thở. Font Noto Serif hỗ trợ tiếng Việt được phục vụ từ chính website, có bản quyền SIL OFL kèm trong thư mục font. Nội dung thân bài tiếp tục dùng Be Vietnam Pro.

## Phạm vi

- Trang chủ VI/EN được lưu **bản nháp** trên WEBSITE_DB local, có đầy đủ GrapesJS Project JSON, HTML và CSS. Có thể mở lại, sửa chữ/ảnh, kéo và resize trong Studio. Thiết kế gốc co giãn theo bố cục responsive; các thành phần có chế độ kéo tự do. Các chi tiết trang trí không tham gia phép đo chiều cao kéo thả để tránh khối tự tăng chiều cao.
- Trang lĩnh vực, thương hiệu, tin tức, tuyển dụng, liên hệ, các trang chi tiết và trang lỗi dùng cùng bộ nhận diện, Header/Footer, typography, thẻ nội dung và biểu mẫu. Các trang danh sách có ảnh mở đầu bất đối xứng. Giao diện chung này đã chạy trên ứng dụng local.
- Menu CMS đã xuất bản vẫn được ưu tiên. Khi menu trống, hiện các đường dẫn module sẵn có thay vì để Header trống. Các thông tin liên hệ/cơ sở thật vẫn lấy từ CMS; không tạo số điện thoại, địa chỉ hoặc thành tích giả.
- Tuyển dụng, hồ sơ ứng viên, liên hệ và quyền truy cập giữ luồng nghiệp vụ hiện có. Không có JavaScript tùy ý trong nội dung thiết kế.

## Mở thiết kế

Đăng nhập [CMS local](https://localhost:7240/admin), mở **Trang chủ → Thiết kế → Xem trước**.

- [Chỉnh sửa VI](https://localhost:7240/admin/designer/a9925ac8-595b-4e6d-9fc3-8966f07d448b).
- [Chỉnh sửa EN](https://localhost:7240/admin/designer/08d24477-61d3-4c69-a681-ce8e4e520c34).
- [Xem trước VI](https://localhost:7240/admin/designer/preview/a9925ac8-595b-4e6d-9fc3-8966f07d448b).
- [Xem trước EN](https://localhost:7240/admin/designer/preview/08d24477-61d3-4c69-a681-ce8e4e520c34).
- [Trang liên hệ](https://localhost:7240/vi/contact), [thương hiệu](https://localhost:7240/vi/brands), [tin tức](https://localhost:7240/vi/news).

Không có thao tác xuất bản nội dung trang chủ trong đợt này. Bản trang chủ đang hoạt động được giữ nguyên; bản nháp trước khi thiết kế có trong lịch sử CMS và bản sao `artifacts/signature-design/before-save.json`. Không Git, không triển khai production, không thay đổi schema/migrate/seed.

Mẫu tái sử dụng **Nhật Tân Signature · Trang chủ** có ID `4c44a358-fec1-4878-bb91-08008225716b`. Tùy chọn **Dùng Header / Footer chung** mặc định bật cho nội dung cũ; tắt cho trang chủ Signature vì thiết kế chứa Header/Footer riêng. Lưu mẫu toàn trang giữ tùy chọn này, tránh hiện Header/Footer hai lần.

## Nguồn và hình ảnh

Mã thiết kế: [HTML](../tools/design-studio/signature-home.html), [CSS](../tools/design-studio/signature-home.css), [bản dịch](../tools/design-studio/english-copy.json). Công cụ tạo bản nháp dùng API CMS có đăng nhập/CSRF và kiểm tra phiên bản trước khi ghi; không có thông tin đăng nhập trong tệp.

Ba ảnh **minh họa ý tưởng**, không phải ảnh xác nhận cơ sở kinh doanh thực tế, được tạo bằng **built-in image_gen** theo [bộ prompt đầy đủ](../tools/design-studio/prompts.json):

| Ảnh gốc đã lưu | Mục đích | Bản WebP công khai |
| --- | --- | --- |
| [signature-hero-v1.png](../tools/design-studio/assets/signature-hero-v1.png) | Kiến trúc nghỉ dưỡng lúc chạng vạng, ảnh Hero | `/images/signature/hero.webp` |
| [signature-lobby-v1.png](../tools/design-studio/assets/signature-lobby-v1.png) | Sảnh đón tiếp, giới thiệu, liên hệ | `/images/signature/lobby.webp` |
| [signature-dining-v1.png](../tools/design-studio/assets/signature-dining-v1.png) | Nhà hàng, trang mở đầu | `/images/signature/dining.webp` |

Ảnh được tải qua MediaService hiện có để tạo WebP/thumbnail. Ba bản WebP khoảng **771 KB tổng cộng**, so với khoảng 7,6 MB PNG gốc. Trong Page Builder ảnh dùng Media Library; các trang Razor dùng bản WebP tĩnh tương ứng để không phụ thuộc ID database cụ thể. Có thể thay ảnh minh họa bằng ảnh chính thức trong CMS. Logo vẫn là tài sản Nhật Tân đã có trong dự án.

## Kiểm chứng

- Debug/Release: 0 lỗi, 0 cảnh báo.
- 118 kiểm tra offline, gồm mặc định tương thích nội dung cũ và lưu/mở lại tùy chọn Header/Footer riêng.
- **185 điều kiện giao diện Signature đạt**, không lỗi JavaScript; **290 kiểm tra hồi quy website/CMS đạt** trên dữ liệu thử nghiệm cô lập, không truy cập SQL. Bao gồm trang chi tiết, form liên hệ/ứng tuyển, CV riêng tư, quyền truy cập và giới hạn tần suất.
- Bộ kiểm tra Signature: `dotnet run --project tests/NhatTanWebsite.Tests.csproj -c Release --no-build -- --signature-design`; thông tin đăng nhập chỉ truyền qua biến môi trường phiên chạy.
- Kiểm tra tại 1440/768/390px: trang chủ nháp VI/EN, 5 trang module × 2 ngôn ngữ, ảnh tải thành công, không tràn ngang, font tiếng Việt, menu mobile, noindex/no-store và mở lại Project trong Studio. Không gửi biểu mẫu nghiệp vụ thật hoặc xuất bản nội dung thật trong bộ này.
- WEBSITE_DB local kết nối được, không còn migration chờ. Đã mở lại ứng dụng và xác nhận bản nháp vẫn tồn tại.

Kết quả chính xác và ảnh: [results.json](../artifacts/signature-design/results.json), [ảnh desktop](../artifacts/signature-design/home-1440-first-fold.png), [ảnh mobile](../artifacts/signature-design/home-390.png), [liên hệ](../artifacts/signature-design/vi-contact-1440.png), [Studio](../artifacts/signature-design/studio-desktop.png).
