# Nghiệm thu Visual Page Builder local

Ngày 14/12/2026. Phạm vi: workspace NhatTanWebsite và WEBSITE_DB local. Không thao tác Git, không deploy production, không áp migration; tính năng lưu trong JSON hiện có.

## Kết quả

| Bộ kiểm tra | Kết quả | Bằng chứng |
| --- | --- | --- |
| Build Debug và Release | 0 lỗi, 0 cảnh báo | artifacts/visual-builder/build-map-and-templates.txt và build-map-and-templates-debug.txt |
| Offline, bảo mật, snapshot, quyền, xử lý link bản đồ | 116 kiểm tra đạt, không truy cập SQL | artifacts/visual-builder/unit-map-and-templates.txt |
| Visual Builder mở rộng trên Edge headless | 683 điều kiện đạt, không có lỗi JavaScript/CSP ghi nhận | [results.json](../artifacts/visual-builder/results.json) |
| Danh mục thành phần/mẫu qua UI | 38 thành phần + 12 mẫu × VI/EN = 62 trường hợp; 186 khung nhìn 1440/768/390px đạt | [tổng hợp](../artifacts/visual-builder/catalogue-summary.json), [chỉ mục ảnh](../artifacts/visual-builder/catalogue/README.md) |
| Google Maps thật | Link từ CMS local tải đúng khung Google và ghim Nhật Tân; không sửa nội dung CMS | [báo cáo](../artifacts/visual-builder/google-map-live.json), [ảnh](../artifacts/visual-builder/google-map-live.png) |
| SQL Server nghiệp vụ | 13 kiểm tra đạt, fixture đã dọn | artifacts/visual-builder/sql-map-and-templates.log |
| Visual Builder trên WEBSITE_DB qua restart | 16 điều kiện trình duyệt + 8 kiểm tra SQL/dọn fixture đạt | [browser](../artifacts/cms-local/cms-local-6594ddeda90542bf8d8a99f5c9cdd08b/results.json), [SQL](../artifacts/cms-local/cms-local-6594ddeda90542bf8d8a99f5c9cdd08b/sql-results.json) |
| Hồi quy website/CMS hiện có | 290 điều kiện đạt trên Edge trong đợt nâng cấp | [kết quả](../artifacts/browser/results.json) |
| CMS local đang chạy | 9 kiểm tra đăng nhập/tài khoản/logo/mobile/public đạt | [kết quả](../artifacts/accounts/results.json) |

Số điều kiện là các assertion trong bộ nghiệm thu, không phải số kịch bản nghiệp vụ độc lập. Lượt mới nhất kiểm tra từng loại qua chèn UI, lưu, tải lại Project Data, xuất bản trên host Testing riêng và chụp ba chiều rộng. Hồi quy 290 điều kiện cũng đã chạy lại trong đợt sửa bản đồ/mẫu này. Bộ widget tự động giả lập nội dung iframe Google để kiểm tra URL/tọa độ/kích thước ổn định; kiểm tra Google thật riêng dùng link từ CMS local và tải iframe thực, có ảnh ghim địa điểm. Không áp dụng/xuất bản nháp của người dùng trong các kiểm tra này.

## Kết quả rà soát toàn bộ mới nhất

- Các thành phần con của mẫu mới chèn cùng mặc định tự do: tiêu đề, văn bản, ảnh, nút và container. Chụp tọa độ toàn cây trước khi chuyển từ trong ra ngoài để giữ khoảng cách ban đầu; giữ nhóm định dạng và widget tương tác. Mẫu tái sử dụng giữ đúng dmode khi chèn lại.
- Sửa bảng tọa độ không ghi đè giá trị X/Y đang nhập khi iframe đổi kích thước. Bố cục chờ ảnh giải mã có giới hạn thời gian, có kích thước dự phòng và được hoàn tất trước khi lưu/preview để không tạo ảnh 0px.
- Sửa menu nhúng tràn mobile; kiểm tra lại ba chiều rộng cho toàn bộ danh mục. Liên kết của mẫu mới theo VI/EN đang chỉnh.
- Sửa bản đồ coi cả URL là chuỗi tìm kiếm: chuẩn hóa link địa điểm, mã nhúng, tra link rút gọn có kiểm host/timeout. Kiểm tra tọa độ ghim ưu tiên hơn tâm viewport, lưu/mở lại, iframe đổi theo kích thước, từ chối xuất bản URL không hợp lệ. Google thật đã tải từ liên kết CMS local; không chỉnh sửa bản nháp của người dùng.

Các phần dưới ghi lại các mốc nghiệm thu trước khi mở rộng lên 683 điều kiện.

## Di chuyển tự do

Đợt tinh chỉnh tiếp theo đạt **160 điều kiện**: mặc định tự do cho khối mới từ click/drag/mẫu; giữ bố cục bên trong mẫu và nội dung đã lưu; tám tay nắm kéo rộng/cao thực tế bằng chuột, tự tăng chiều cao khối chứa, Undo/Redo và lưu/mở lại kích thước. Thẻ mới 360px dùng placeholder trung tính; placeholder logo tự sinh trong thẻ cũ được đổi khi mở editor, chưa tự ghi database. Ảnh thật từ Media và logo nhận diện được giữ.

Kiểm tra bảng màu mở sát ô chọn, bám theo panel khi cuộn, giữ trong viewport sau thay kích thước cửa sổ. Gradient gồm sáu preset, hai màu, góc, tuyến tính/tỏa tròn; đã kiểm tra áp dụng/bỏ và CSS gradient lưu được qua sanitizer/backend. Bằng chứng: [kéo giãn](../artifacts/visual-builder/designer-resize-text.png), [thẻ với ảnh giữ chỗ](../artifacts/visual-builder/designer-card-placeholder.png), [bảng màu](../artifacts/visual-builder/designer-color-picker.png). Build Debug/Release 0 lỗi, 0 cảnh báo tại build-editor-refinements.txt và build-editor-refinements-debug.txt trong artifacts/visual-builder. Bản local đã mở lại; không chạy migration hoặc deploy production.

Đã thêm chế độ theo từng thành phần: kéo native absolute theo cả hai chiều, X/Y chính xác, lớp 0–100, đưa trước/sau và trở về bố cục thường. Thành phần cấp trang nhận khối chứa được lưu cùng Project Data. Tùy chọn tự xếp dọc mặc định tại 768px trở xuống có thể tắt riêng.

Bộ Visual Builder hiện đạt **139 điều kiện** sau bổ sung này, gồm giữ vị trí khi bật chế độ, kéo bằng chuột, Undo/Redo, chọn thành phần bị che từ cây cấu trúc, chồng lớp, bật/tắt responsive, lưu/mở lại Project JSON, preview, public Desktop/Mobile và khối chứa cấp trang. Debug/Release đạt 0 lỗi, 0 cảnh báo; log build-free-placement.txt và build-free-placement-debug.txt trong artifacts/visual-builder. Không sửa schema, không migrate/seed hoặc ghi chuyển đổi nội dung thật.

Ảnh: [Studio di chuyển tự do](../artifacts/visual-builder/designer-free-position.png), [public mobile tự xếp](../artifacts/visual-builder/public-free-position-mobile.png). Ảnh Studio cố ý đặt hai văn bản trùng tọa độ để kiểm chứng chồng lớp.

## Đã kiểm tra thực tế

Sửa bổ sung trạng thái hover: bỏ nền đỏ đặc trên lớp gjs-highlighter, giữ nền trong suốt và viền đánh dấu. Đã tái hiện lỗi, kiểm tra bằng chuột trên chữ/ảnh/section và khi chọn thành phần; bộ Visual Builder chạy lại đạt 119 điều kiện. Ảnh: [hover sau sửa](../artifacts/visual-builder/designer-hover-section.png), [chọn văn bản](../artifacts/visual-builder/designer-selected-text.png). Bộ hồi quy public 290 điều kiện thuộc lần nghiệm thu trước thay đổi CSS riêng của Studio này.

- Tạo trang, kéo thả bằng chuột vào component lồng nhau, sửa văn bản trực tiếp, đổi ảnh/upload, undo/redo, di chuyển/ẩn hiện và ba kích thước.
- 38 component, 12 mẫu có sẵn, lưu/chèn mẫu tái sử dụng, Project JSON mở lại, ký tự tiếng Việt và ký tự đặc biệt.
- Autosave, draft/public tách biệt, preview dùng renderer/layout chung, noindex/no-store, so sánh, áp dụng đúng snapshot, từ chối phiên bản cũ, khôi phục lịch sử.
- Dữ liệu động cập nhật theo nội dung nguồn đã xuất bản; thiết kế chi tiết lĩnh vực/thương hiệu/tin tức; giữ thông tin chung và SEO; VI/EN liên kết.
- Header/Footer, kéo thả menu lồng nhau, chuyển ngôn ngữ theo trang; Global Styles có nháp và áp dụng riêng.
- Quyền sửa và quyền xuất bản riêng; CSRF; upload/HTML/CSS/Project JSON được kiểm tra; preview không phát sinh POST biểu mẫu.
- WEBSITE_DB giữ độc lập bản nháp, bản công khai, bản hẹn giờ, URL, component order, CSS/Project JSON, revisions/audit sau restart. Chỉ tạo fixture riêng và đã dọn cả tài khoản, claim, nội dung, revision, audit.

Ảnh thực tế: [Studio desktop](../artifacts/visual-builder/designer-desktop.png), [tablet](../artifacts/visual-builder/designer-tablet.png), [mobile](../artifacts/visual-builder/designer-mobile.png), [so sánh](../artifacts/visual-builder/preview-compare.png), [component công khai](../artifacts/visual-builder/public-components.png), [Studio SQL sau restart](../artifacts/cms-local/cms-local-f67fe77c01884104940c559b4ac65cd3/visual-after-restart.png). Ảnh chứa dữ liệu fixture nghiệm thu.

## Phạm vi còn cần nghiệm thu theo môi trường

Chưa chạy runtime Ubuntu, kiểm thử tải production hoặc kiểm thử xâm nhập chuyên sâu. Chưa kiểm tra toàn bộ trình duyệt ngoài Edge. Việc giữ giao diện cũ đã kiểm tra với fixture và renderer dùng chung, chưa có đối chiếu pixel toàn bộ nội dung doanh nghiệp thật. Nội dung/ảnh/bản dịch chính thức vẫn cần đơn vị quản trị rà soát; không tự xuất bản lại dữ liệu đang có.

## Chạy lại

Tại workspace root, dùng PowerShell:

```powershell
./scripts/Build.ps1 -Configuration Debug
./scripts/Build.ps1 -Configuration Release
./scripts/Test.ps1 -Suite Offline
./scripts/Test.ps1 -Suite VisualBuilder
./scripts/Test.ps1 -Suite VisualBuilderAll
./scripts/Test.ps1 -Suite SqlServer
./scripts/Test.ps1 -Suite VisualBuilderSql
```

`VisualBuilderAll` bao gồm lượt UI cho 38 thành phần và 12 mẫu ở VI/EN, chụp ba chiều rộng và ghi chỉ mục ảnh. `./scripts/Test.ps1 -Suite MapLive` kiểm tra Google Maps thật; nếu truyền CMS_VERIFY_USERNAME/CMS_VERIFY_PASSWORD qua environment, bài kiểm tra đăng nhập CMS local và đọc liên kết bản đồ đang có, không sửa nội dung. Không lưu thông tin đăng nhập vào tệp. Kết quả thực tế đã chạy qua chính tests/NhatTanWebsite.Tests.csproj bằng --map-live.

Hai bộ SQL chỉ nhắm WEBSITE_DB local; không migrate/seed. VisualBuilder dùng host Testing/InMemory riêng, VisualBuilderSql dùng tài khoản và trang fixture riêng trên SQL rồi restart host riêng. Đóng host local nếu đang khóa output build trước khi build lại.
