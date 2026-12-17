# Nghiệm thu thẻ điện tử – 16/12/2026

## Cập nhật chạy localhost theo chỉ dẫn mới

Đợt chuẩn hóa sidebar, bổ sung hiển thị số dư của tôi tại NCC và mặc định hoa hồng trên doanh thu đã hoàn thành sau bản này; xem [SIDEBAR_VA_SO_DU.md](SIDEBAR_VA_SO_DU.md) để có kết quả và ảnh mới nhất.

Người dùng đã cho phép cập nhật trực tiếp database localhost hiện có, không tạo thêm database, hạn chế build và không upload VPS. Đã kết nối bằng tài khoản Windows của người dùng tới `localhost/NhatTanCard_DB` và áp dụng migration mới qua EF CLI `--no-build`.

- Sao lưu COPY_ONLY/CHECKSUM, SQL Server xác minh hợp lệ: `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\NhatTanCard_DB_before_electronic_20261216_132433.bak`.
- Đối chiếu 27 bảng cũ trước/sau: số dòng và checksum dữ liệu giữ nguyên, bao gồm 3 chứng từ thẻ giấy. Điện tử chưa có giao dịch cũ để kiểm tra backfill trên dữ liệu thực.
- 16 kiểm tra chỉ đọc trên SQL thật đạt: schema, báo cáo mọi loại, lọc theo công ty/đối tác/sản phẩm, kho, số dư, hoa hồng và toàn bộ nhóm báo cáo thẻ giấy. Log: `artifacts/local-redesign-read-checks.log`. Chế độ `--localhost-check` không migrate hoặc ghi fixture.
- Một lần build cấu hình Redesign để sửa đoạn migration và thêm kiểm tra chỉ đọc, 0 lỗi/cảnh báo build. Không chạy lại vòng build khi khởi động.
- Bản mới đang chạy trực tiếp tại `http://127.0.0.1:5081/ElectronicCards`, dùng SQL hiện có. Không tạo database, không upload hoặc publish VPS.

Script SQL ban đầu bị SQL Server từ chối ở bước biên dịch trước khi thay đổi schema; đã xác minh các cột/bảng mới chưa xuất hiện. Đã sửa đoạn chuyển dữ liệu để biên dịch sau ALTER, áp dụng thành công bằng EF từng lệnh. Script rà soát nay sinh với `--idempotent` để index lọc trên cột mới cũng được biên dịch đúng.

Chưa xác nhận cạnh tranh ghi/chi trả và backfill với giao dịch điện tử cũ trên SQL do database thật đang trống phần điện tử và không chèn fixture theo chỉ dẫn. Kết quả 133 kiểm tra nghiệp vụ trước đó vẫn là lượt ngoại tuyến; không trình bày chúng như kiểm thử ghi trực tiếp trên SQL này. Các mục bên dưới ghi lại trạng thái trước lần cập nhật localhost này.

## Phạm vi đã sửa trong mã nguồn

| Nhóm | Kết quả |
| --- | --- |
| Sidebar và giao diện | Nhóm thẻ giấy/thẻ điện tử rõ ràng, đủ sáu menu và hoa hồng; bỏ tab điều hướng dư trong trang điện tử; dùng chung layout, bảng, bộ lọc, hộp thoại và thanh nút lưu |
| Phiếu | Đầu phiếu/chi tiết nhiều sản phẩm, nháp/sửa/ghi sổ/hủy; Pincode nhập số lượng, Topup nhập mệnh giá; chiết khấu tự động và sửa theo quyền; tổng tiền ngang, kiểm tra số dư |
| Nhiều công ty | Mặc định công ty trên header; chọn công ty khi tạo; dữ liệu tài chính, quyền và tài khoản đối tác cách ly; báo cáo tổng hợp theo phạm vi quyền |
| Kho và giá vốn | FIFO, giữ giá vốn thực tế từng phân bổ; kiểm tra nhiều dòng cùng sản phẩm; trả một phần, hoàn giá vốn; không xuất vượt tồn hoặc dùng lượng trả từ ngày tương lai |
| Tiền và công nợ | Chứng từ khởi tạo/nạp/hoàn/điều chỉnh, lý do và nhật ký; số dư chạy theo đối tác; không âm nếu chưa cho phép công nợ |
| Hoa hồng | Ba tab; chính sách cố định/mốc đạt/lũy tiến/thủ công; chọn chính sách ưu tiên; snapshot khi chốt; chi từng phần qua ví/tiền mặt/ngân hàng; điều chỉnh sau trả/hủy; chống ghi trùng và chi vượt |
| Báo cáo | Thẻ giấy/Topup/Pincode/tất cả; lọc công ty, ngày, nguồn nhập, khách, mạng, sản phẩm; tồn và số dư riêng; giá vốn hàng bán, lợi nhuận trước/sau hoa hồng; năm biểu đồ và Excel đúng bộ lọc/quyền |
| Danh mục và kiểm soát | Dùng chung danh tính đối tác/nhà mạng/công ty/người dùng; snapshot chiết khấu, decimal, transaction, khóa ghi, rowversion, CSRF và nhật ký; không xóa lịch sử tài chính |

Mã PIN/serial điện tử thực tế không nằm trong phạm vi phiên bản này: Pincode theo dõi giao dịch và số lượng. Kho sêri thẻ giấy được giữ riêng.

## Migration

Migration mới: `20261216055151_RedesignElectronicDocumentsAndCommissions`, tiếp sau `20261216024406_AddElectronicCards` đã có trước đó.

- Thêm đầu phiếu, nhật ký, trả/hoàn phân bổ, chính sách, kỳ chốt, điều chỉnh và chi trả hoa hồng.
- Mỗi giao dịch cũ được ánh xạ một đầu phiếu; giữ ID dòng và liên kết FIFO, tiền, ngày, đối tác, người tạo và trạng thái hủy. `DocumentId` chỉ chuyển sang bắt buộc sau khi điền dữ liệu cũ.
- Liên kết danh mục chung bằng mã/tên; khi trùng mã khác danh tính, tạo mã chung tránh xung đột, giữ nguyên tài khoản điện tử cũ. Không gộp số dư công ty.
- Chính sách công nợ mới mặc định tắt, không sửa số dư lịch sử. Cần đối chiếu tài khoản đang âm để cấp chính sách phù hợp hoặc nạp tiền trước khi phát sinh thêm.
- Có chặn rollback khi đã có nghiệp vụ mới cần chuyển đổi; không xóa dữ liệu tài chính để hạ phiên bản.

SQL đã sinh để rà soát: `artifacts/redesign-migration-review.sql`. EF xác nhận model không còn thay đổi chưa có migration. **Chưa chạy migration mới trên Production, chưa publish, chưa đổi bản ứng dụng SQL đang chạy.** Khi triển khai cần sao lưu, dừng bản cũ, áp dụng schema và đổi bản ứng dụng cùng đợt; bản cũ không hỗ trợ đầu phiếu bắt buộc.

## Build và kiểm thử đã chạy

- Build `tests/NhatTanCard.Tests.csproj`, cấu hình `Redesign`: thành công, 0 lỗi và 0 cảnh báo build. Không ghi đè DLL của ứng dụng đang chạy.
- **133 kiểm tra đạt**, gồm nghiệp vụ thẻ giấy cũ, điện tử, hoa hồng, HTTP/Razor, quyền, CSRF và Excel. Log: `artifacts/redesign-tests.log`.
- **28 kiểm tra giao diện đạt** ở 1440×1000 và 390×844: không tràn toàn trang, dòng Pincode/Topup, Enter, kết quả kiểm tra cũ không ghi đè tổng tiền mới, ẩn/hiện trường chính sách phù hợp. Log: `artifacts/redesign-ui-checks.log`.
- Đã kiểm tra giá vốn hợp nhất và tồn thẻ giấy không chứa lãi chuyển nội bộ; điện tử không sửa chứng từ, dải sêri hoặc bảng chiết khấu thẻ giấy.
- Đã kiểm tra trả/hủy sau chốt không sửa kỳ hoặc tiền đã chi, chi trả không trừ lợi nhuận hai lần, sửa chính sách không sửa snapshot; chia tiền lẻ không tạo phần dư âm.

## Ảnh đối chiếu

Ảnh lấy từ HTML do MVC/Razor thật sinh trong lượt kiểm thử, tự chứa CSS/JS của dự án. Dùng dữ liệu kiểm thử, không phải ảnh Production hay bằng chứng chạy SQL. File HTML chặn submit và fetch tới ứng dụng. Không mở bản web demo RAM cho người dùng.

- [Thẻ giấy – desktop](../artifacts/redesign-ui/paper-editor-desktop.png)
- [Thẻ điện tử – desktop](../artifacts/redesign-ui/electronic-editor-desktop.png)
- [Thẻ điện tử – mobile](../artifacts/redesign-ui/electronic-editor-mobile.png)
- [Báo cáo tổng hợp](../artifacts/redesign-ui/business-report-desktop.png)
- [Chính sách hoa hồng](../artifacts/redesign-ui/commission-policy-desktop.png)
- [Tổng hợp hoa hồng](../artifacts/redesign-ui/commission-summary-desktop.png)

Có tổng cộng 18 ảnh desktop/mobile cho danh sách, form, số dư, báo cáo, chính sách, tổng hợp và chi tiết hoa hồng trong `artifacts/redesign-ui`.

## Việc cần nghiệm thu trên SQL trước triển khai

1. Chạy migration trên bản sao SQL có dữ liệu điện tử cũ; đối chiếu số dòng, ID, tổng tiền, nguồn FIFO, tài khoản chung và số dư trước/sau.
2. Chạy bộ kiểm thử với `NHATTANCARD_TEST_SQL` trỏ database trống `NhatTanCard_Test_*`, xác minh truy vấn dịch SQL, transaction, rowversion và cạnh tranh ghi sổ/chi trả bằng nhiều kết nối.
3. Kiểm tra lại giao diện và một chu kỳ nghiệp vụ hoàn chỉnh trên ứng dụng kết nối SQL đã nâng cấp.

Phiên công cụ hiện tại không có Windows credential phù hợp để đăng nhập SQL tích hợp; vì vậy các mục trên **chưa được xác nhận đạt**. Kiểm thử InMemory không thay thế kết quả SQL. Không dùng database nghiệp vụ để chạy fixture và không suy diễn ảnh snapshot là ảnh bản SQL mới.

Hành vi cần biết: khoảng chọn cắt ngang kỳ hoa hồng đã chốt liên kết về kỳ gốc để đối chiếu chi trả; điều chỉnh giảm lớn hơn thưởng kỳ này chờ bù kỳ sau; thưởng thủ công chưa có doanh số không được tự phân bổ cho sản phẩm/nguồn nhập khi lọc hẹp.
