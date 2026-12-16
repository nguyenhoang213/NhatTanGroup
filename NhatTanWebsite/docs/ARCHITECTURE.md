# Kiến trúc

## Visual Page Builder

Khi chèn khối/mẫu mới, editor chờ ảnh giải mã (có thời gian chờ giới hạn), chụp tọa độ/kích thước toàn cây rồi chuyển component từ trong ra ngoài sang absolute. Cách này giữ bố cục ban đầu khi các thành phần con cùng mặc định tự do. Text node, định dạng inline và cấu trúc nội bộ bảng/danh sách/widget tương tác được giữ theo nhóm. Mẫu HTML có class free khi chèn lại được khôi phục cả dmode. Save/preview chờ các tác vụ chuẩn bị bố cục và xác định link bản đồ đang chạy.

Ảnh chưa có kích thước nhận khung dự phòng để không tạo component 0px. Khi nội dung động/ảnh hoặc kích thước thay đổi, khối chứa được tăng min-height theo giới hạn dưới của nội dung. Public dùng ResizeObserver và requestAnimationFrame trong visual-page.js để giữ phần tử tự do nằm trong chiều cao khối chứa; không tải GrapesJS.

`MapEmbed` chuẩn hóa địa chỉ, link địa điểm/tìm kiếm Google Maps và mã iframe thành URL nhúng HTTPS. Link có !3d/!4d dùng tọa độ ghim trước tọa độ viewport. Link rút gọn chỉ được tra tại endpoint Designer có quyền edit; HTTP client không tự redirect/cookie, kiểm host từng bước, giới hạn 8 giây và cache kết quả 24 giờ. Chỉ các host Google Maps cho phép mới được gọi; không cung cấp proxy tới URL tùy ý. URL chuẩn hóa nằm trong data-nt-map và Project JSON, không đổi schema. Renderer công khai không thực hiện HTTP tới dịch vụ rút gọn. Bản nháp có thể giữ link lỗi để sửa; publish kiểm tra và từ chối link không hợp lệ/chưa xác định.

Nghiệm thu mở rộng dùng `--visual-builder-all` qua cùng tests/NhatTanWebsite.Tests.csproj: chèn từ UI từng loại component và từng mẫu, lưu/mở lại/xuất bản, kiểm tra ba chiều rộng. `--map-live` là kiểm tra Google Maps thật tùy chọn; có thể đọc link từ CMS local bằng thông tin đăng nhập qua environment, không sửa nội dung CMS. Bộ tự động thường giả lập nội dung iframe Google để tách lỗi ứng dụng và phụ thuộc mạng; kiểm tra thật có báo cáo/ảnh riêng.

Mã web nằm trong `src/NhatTanWebsite.Web/`; solution ở root và mọi kiểm thử dùng duy nhất `tests/NhatTanWebsite.Tests.csproj`. App_Data, AssemblyName/RootNamespace `NhatTanWebsite` và UserSecretsId được giữ nguyên khi chuyển cấu trúc.

GrapesJS Core 0.23.9 và giấy phép BSD-3-Clause được lưu tại wwwroot/lib/grapesjs. Chỉ trang Designer tải thư viện này. Public dùng Razor, visual-page.css/js và stylesheet có phạm vi riêng theo content ID; không dựng GrapesJS lúc khách truy cập.

`ContentDocument.VisualPage` lưu Project JSON, HTML/CSS đã kiểm tra và lựa chọn hiển thị tiêu đề/ảnh. `GlobalDesign` lưu các thiết lập chung. Cả hai nằm trong DraftJson/PublishedJson và revision có sẵn, không bổ sung bảng/cột hoặc migration. Legacy renderer tiếp tục dùng khi chưa có VisualPage. Bootstrap editor chuyển HTML legacy sang component trên bộ nhớ; không tự chuyển đổi database hàng loạt.

`VisualPageSecurity` kiểm tra HTML, CSS và Project JSON phía server: giới hạn kích thước/độ sâu, allowlist component/tag/attribute/CSS, bỏ scripts/events/config tài nguyên ngoài và khóa widget động. CSS được scope theo trang, không chấp nhận import, font-face hoặc JavaScript tùy ý. Media upload tiếp tục dùng pipeline kiểm MIME, kích thước và tối ưu ảnh sẵn có.

`PageModelService` và `VisualPageRenderer` dùng chung cho public/editor/preview. Widget dữ liệu chỉ đọc nguồn đã xuất bản; widget form/menu/bản đồ/ngôn ngữ do server dựng. Cache công khai có invalidation qua dịch vụ nội dung. CSS công khai có ETag; CSS nháp đi qua endpoint có quyền và no-store.

DesignerController kiểm quyền module ở backend. Save dùng optimistic Version; apply kiểm cả Version và SHA-256 của toàn snapshot đã xem trước, trả 409 khi cũ. Publish giữ bản đang hoạt động trong revisions, khôi phục chỉ ghi nháp. Preview có noindex/no-store, không analytics, iframe không allow-forms, CSP form-action none và script chặn submit; không chia sẻ cache với public. Global Styles có lưu nháp/áp dụng riêng theo quyền settings.

Luồng nghiệm thu và ảnh chụp: [trạng thái Visual Builder](VISUAL_BUILDER_STATUS.md). Hướng dẫn nhân viên: [Nhật Tân Studio](VISUAL_PAGE_BUILDER.md).

Một ứng dụng MVC, một WEBSITE_DB, không microservices. Các module CMS chia theo loại nội dung và controller của Areas/Admin; chia sẻ Domain, EF context, Identity, ContentService và MediaService. Không có dependency vào solution hoặc mã nguồn HRM. Các adapter API cho HRM/Finance sẽ được bổ sung dưới Services/Integrations khi hợp đồng API, xác thực và phạm vi dữ liệu được xác nhận; không dùng shared DbContext hay truy vấn chéo database.

## Dữ liệu

- `Contents`: khóa ổn định, module, language, TranslationKey, slug công khai/nháp/hẹn giờ, snapshot nháp/công khai/hẹn giờ, thời điểm xuất bản và Version concurrency token.
- `ContentRevisions`: snapshot từng lần lưu, người sửa và thời điểm. FK Restrict, không xóa khi lưu trữ nội dung.
- `Media`: metadata và các tên tệp do server tạo. Thư mục/alt/mô tả có thể sửa; tên đường dẫn tệp không dùng dữ liệu người dùng.
- `Submissions`: liên hệ hoặc ứng tuyển, tham chiếu ID công việc, thông tin liên lạc, CV riêng, trạng thái và ghi chú nội bộ.
- `Activity`: nhật ký các thao tác quản trị; không có UI xóa audit.
- `Redirects`: URL nguồn duy nhất và URL đích.
- Identity: user/role/claims; các claim `permission` chứa `module.operation`. PermissionHandler mặc định từ chối, kiểm tài khoản đang hoạt động. Tất cả quản lý tài khoản cần SuperAdmin.

Nội dung dạng JSON theo schema C# ContentDocument/Section để các template linh hoạt mà không cần migration cho mỗi thuộc tính trình bày. Chỉ nhận loại section, nền, căn lề, khoảng cách, bố cục và URL trong allowlist. Rich HTML được làm sạch phía server, loại script/event/style/iframe. Public Razor chỉ render HTML đã đi qua dịch vụ lưu. Browser editor cũng chỉ dựng lại các tag cho phép.

## Lưu nháp và xuất bản

Mỗi lần lưu tăng Version, lưu revision và audit trong cùng SaveChanges. EF dùng Version làm concurrency token. Publish chụp snapshot hiện tại; hẹn giờ chụp riêng ScheduledJson/ScheduledSlug. Public query chọn snapshot theo UTC; không sửa dữ liệu chỉ vì một người xem trang. Khi đặt lịch mới sau lịch đã tới hạn, snapshot đến hạn được giữ làm bản công khai nền. URL và ngày xuất bản công khai không thay đổi khi lưu bản nháp.

Cache dữ liệu public có version invalidation sau SaveChanges, TTL tối đa 30 giây và không vượt quá lịch hẹn tiếp theo. Không cache preview hay nội dung quản trị. Không cần background worker. Cache dành cho một process; nếu chạy nhiều process cần adapter invalidation chung.

## Lưu trữ và bảo mật

DataRoot đặt ngoài wwwroot và ngoài thư mục publish khi triển khai. Media gốc chỉ nằm trên đĩa; public action trả WebP/thumbnail theo GUID, không nhận đường dẫn. CV chỉ phục vụ qua action có quyền, Content-Disposition attachment và Cache-Control no-store. Không mount DataRoot làm static directory trong Nginx.

CSRF áp dụng mặc định cho MVC mutation; logout là POST. Rate limiter theo IP cho login và form; cookie riêng, HttpOnly/SameSite, HTTPS Secure ngoài Testing. Security stamp được kiểm mỗi request; thay đổi quyền/trạng thái cập nhật stamp. ForwardedHeaders chỉ tin proxy loopback mặc định, không mở tin cậy mọi proxy. CSP không cho JavaScript tùy ý; phần Analytics chỉ nhận Measurement ID hợp lệ.

SQL Server provider chỉ nhận database WEBSITE_DB. Không tự migrate/seed ở startup, không đọc cấu hình HRM. Migration được tạo offline qua design factory; tạo script không truy cập SQL Server. `--initialize` là thao tác chủ động cần cấu hình bootstrap riêng. Testing sử dụng InMemory và bootstrap tạm riêng, không phải database thứ hai cho Development/Production.
