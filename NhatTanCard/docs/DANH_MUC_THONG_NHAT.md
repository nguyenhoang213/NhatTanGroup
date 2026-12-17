# Danh mục đối tác, nhà mạng và sản phẩm – 16/12/2026

## Giao diện

Trang `Catalog/Products` dùng một bảng toàn chiều ngang với bảy cột: mã, tên, nhà mạng, loại, mệnh giá, trạng thái, thao tác. Có thống kê nhỏ và bốn tab lọc Tất cả/Thẻ giấy/Topup/Pincode; bộ lọc nhà mạng, trạng thái và tìm kiếm trên một hàng. Bảng có vùng cuộn riêng và tiêu đề cố định, không còn hai bảng nhà mạng/thẻ giấy song song.

Nhà mạng được quản lý trong modal riêng bằng các thao tác thêm/sửa, bật/tắt và thứ tự hiện có. Các loại sản phẩm cùng dùng danh mục nhà mạng này.

Modal sản phẩm dùng chung, chọn loại ngang và tự ẩn trường không phù hợp. Có mã/tên (tự tạo nếu để trống), công ty/tất cả công ty và trạng thái. Thẻ giấy giữ mệnh giá/ngưỡng tồn/sêri; Topup giữ dịch vụ trả trước/trả sau, không dùng mệnh giá cố định/số lượng/sêri; Pincode có mệnh giá và lựa chọn tồn số lượng hoặc chỉ doanh số.

Theo xác nhận của người dùng, kho Pincode là **tồn theo số lượng**, không quản lý từng serial/PIN trong đợt này. Chế độ chỉ doanh số không kiểm tra tồn và không tạo phân bổ kho. Có thể ghi giá vốn thực tế trên dòng xuất theo quyền; nếu chưa có, trạng thái giá vốn chưa biết được lưu riêng và báo cáo không giả định giá vốn bằng 0 để tính lợi nhuận. Trả hàng hoàn theo tiền bán/giá vốn gốc, không tạo tồn cho chế độ này.

## Đối tác và tài khoản công ty

Đối tác có hai thuộc tính độc lập:

- Vai trò **Đại lý (nhà cung cấp) / Khách hàng / Cả hai**. Giá trị vai trò và nghiệp vụ nhập/xuất cũ được giữ nguyên; chỉ đổi nhãn theo cách gọi người dùng xác nhận.
- Loại thẻ **Thẻ giấy / Thẻ điện tử / Cả hai**, lọc tại các màn hình lập phiếu và kiểm tra lại phía server.

Nút **Thiết lập theo công ty** trên từng đối tác tạo tài khoản điện tử cho đúng công ty được chọn, dùng dịch vụ chung với route thiết lập cũ. Chống tạo trùng tài khoản. Danh tính đối tác chung không đồng nghĩa dùng chung tiền.

**Số dư khách hàng và số dư nhà cung cấp luôn riêng theo công ty, tài khoản đối tác và chiều giao dịch.** Nạp tiền ở công ty A không làm tăng số dư ở B. Không bù số dư nhà cung cấp vào tiền khách hàng, không chuyển/gộp số dư khi sửa danh mục hoặc phạm vi sản phẩm.

## Mô hình và bảo toàn dữ liệu

Không gộp các bảng vật lý và không thay ID đang được chứng từ tham chiếu. `Products` tiếp tục phục vụ thẻ giấy; `ElectronicProducts` giữ bản ghi theo công ty cho giá, FIFO, hoa hồng và giao dịch. Các bản ghi điện tử dùng chung có `CatalogKey` chung và chỉ hiện một dòng trong danh mục; vẫn giữ ID tài chính riêng ở từng công ty.

Sản phẩm chung được tạo bản ghi sử dụng cho các công ty hiện có; công ty tạo sau cũng nhận các sản phẩm dùng chung. Khi thu hẹp phạm vi, bản ghi ngoài phạm vi được ngừng, không bị xóa hoặc đổi ID. Không đổi nhà mạng/mệnh giá/chế độ kho khi đã được sử dụng theo các kiểm tra hiện có và mới bổ sung. Không thêm thao tác xóa sản phẩm.

Migration **20261216072725_UnifiedProductCatalogAndPartnerScopes** thêm metadata phạm vi, tên/trạng thái, khóa nhóm điện tử và cờ giá vốn. Các sản phẩm điện tử cũ được giữ phạm vi công ty ban đầu; sản phẩm giấy cũ giữ trạng thái bật và phạm vi dùng chung; đối tác cũ mặc định cả hai loại thẻ để không mất khả năng sử dụng cũ. Downgrade bị chặn nếu đã có metadata mới cần bảo toàn.

Đã áp dụng lên database localhost hiện có sau bản sao lưu COPY_ONLY/CHECKSUM được SQL Server xác minh:

`C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\NhatTanCard_DB_before_catalog_20261216_142937.bak`

Đối chiếu 35 bảng cho thấy số dòng và checksum các cột cũ giữ nguyên. Database có 32 sản phẩm giấy, 4 đối tác và 3 chứng từ giấy; không chèn sản phẩm/đối tác mẫu vào database nghiệp vụ. Không tạo database mới, không upload VPS.

## Kiểm tra và ảnh

- Build thành công, 0 lỗi/cảnh báo build; model khớp migration.
- **161 kiểm tra hồi quy đạt**: thẻ giấy cũ, điện tử, phân loại đối tác, sản phẩm dùng chung, chống trùng, giữ ID khi đổi phạm vi, Pincode chỉ doanh số/giá vốn/trả hàng, và số dư độc lập cho cùng khách hàng/nhà cung cấp tại hai công ty.
- **28 kiểm tra SQL/Razor chỉ đọc đạt**, cùng **16 kiểm tra giao diện** desktop/mobile. Các thao tác ghi nghiệp vụ vẫn được kiểm thử trong bộ ngoại tuyến; không dùng fixture ghi vào database thật.
- Ảnh lấy từ Razor dựng với dữ liệu localhost trong ngữ cảnh kiểm tra chỉ đọc, chặn submit/fetch; không tạo tài khoản đăng nhập thử nghiệm trong ứng dụng thật.

[Danh mục desktop](../artifacts/redesign-ui/products-unified-desktop.png) · [Topup](../artifacts/redesign-ui/products-topup-dialog.png) · [Pincode](../artifacts/redesign-ui/products-pincode-dialog.png) · [Đối tác](../artifacts/redesign-ui/partners-role-scope.png) · [Tài khoản theo công ty](../artifacts/redesign-ui/partners-company-accounts.png) · [Mobile](../artifacts/redesign-ui/products-unified-mobile.png).

Log: `catalog-regression.log`, `catalog-local-checks.log`, `catalog-ui-checks.log`, `catalog-migration.log`, `catalog-backup.log` trong artifacts. Bản SQL rà soát: `artifacts/catalog-migration-review.sql`.

Bản mới chạy tại `http://127.0.0.1:5081/Catalog/Products`, cấu hình `CatalogReady`; đăng nhập bằng tài khoản ứng dụng hiện có.
