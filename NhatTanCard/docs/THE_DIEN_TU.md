# Thẻ điện tử: Topup, Pincode và hoa hồng khách hàng

Phân hệ dùng SQL Server, chung layout, bảng, bộ lọc, bộ chọn có tìm kiếm, hộp thoại và thanh lưu phiếu với thẻ giấy. Các bảng `Electronic*` lưu giao dịch, nguồn giá vốn và số dư riêng; không ghi vào kho sêri thẻ giấy. Công ty, danh tính đối tác, nhà mạng, người dùng và phân quyền dùng chung.

## Bắt đầu

1. Chọn công ty trên header. Trang danh sách không lặp lại ô chọn công ty. Báo cáo và số dư có thể xem toàn bộ công ty trong phạm vi quyền.
2. Trong **Danh mục điện tử**, sử dụng đối tác từ danh mục chung và tạo sản phẩm theo nhà mạng chung. Mỗi tài khoản đối tác thuộc một công ty, có số dư và chính sách công nợ riêng.
3. Trong **Bảng giá điện tử**, đặt chiều nhập/xuất, đối tác, sản phẩm, chiết khấu, ngày bắt đầu/kết thúc và trạng thái. Nhập `2.64` nghĩa là 2,64%.
4. Trong **Tiền nạp và số dư**, ghi số dư khởi tạo một lần cho mỗi đối tác/chiều, rồi ghi các khoản nạp, hoàn hoặc điều chỉnh thực tế. Ngày khởi tạo không sau giao dịch đầu tiên.

Không tự chuyển hoặc gộp tiền giữa công ty. Không tự nhập dữ liệu nghiệp vụ từ Excel vào database.

## Phiếu nhập và xuất

Trang chính có thống kê, bộ lọc thời gian/đối tác/sản phẩm/tìm kiếm, danh sách và nút tạo phiếu. Một phiếu có từ 1 đến 200 dòng sản phẩm; cùng công ty, đối tác, chiều và ngày ghi sổ.

| Loại | Nhập liệu | Tính toán |
| --- | --- | --- |
| Topup | Chọn sản phẩm và nhập tổng mệnh giá | Không nhập số lượng hoặc mã thẻ |
| Pincode | Chọn sản phẩm có nhà mạng/mệnh giá và nhập số lượng | Tổng mệnh giá = số lượng × mệnh giá |

Chiết khấu tự lấy từ bảng giá đang có hiệu lực. Người có quyền `electronic.rate` có thể thay trên dòng phiếu mà không sửa bảng giá. Tiền chiết khấu = mệnh giá × tỷ lệ/100; thành tiền = mệnh giá − chiết khấu. Tiền dùng decimal, làm tròn hai chữ số, nửa đơn vị ra xa 0.

Form nằm trên trang riêng, thông tin chung trên một hàng và bảng nhiều sản phẩm ở dưới. Có thêm/xóa dòng, định dạng hàng nghìn, Tab/Enter và kiểm tra tiền/số dư. Ghi chú, tham chiếu không bắt buộc. Màn hình nhỏ cuộn ngang bảng; tổng tiền và nút lưu luôn ở cuối phiếu.

- **Nháp:** được sửa, chưa ảnh hưởng tiền, tồn hoặc doanh số.
- **Ghi sổ:** kiểm tra quyền, tồn, số dư và lưu tất cả trong cùng transaction; chốt chiết khấu và tiền của từng dòng. Giá mới không sửa phiếu cũ.
- **Hủy:** bắt buộc lý do, giữ lịch sử và hoàn nguyên nghiệp vụ. Phiếu nhập đã dùng phải đảo các phiếu xuất phụ thuộc trước. Phiếu có trả hàng phải hủy khoản trả trước.
- **Trả/giảm:** trên chi tiết phiếu xuất, trả một phần Pincode hoặc giảm mệnh giá Topup, theo giá bán và nguồn giá vốn gốc. Không trả quá phần chưa trả. Hủy khoản trả phải kiểm tra lại tồn theo thời gian và tiền.

Pincode quản lý số lượng, không bắt nhập serial/PIN vì đây là nghiệp vụ ghi nhận giao dịch. Topup theo dõi mệnh giá nguồn mua và giá vốn, không áp dụng kho serial. Giá vốn xuất dùng FIFO theo ngày và ID phiếu nhập. Phiếu xuất không lấy nguồn mua sau ngày xuất hoặc lượng chỉ được trả lại sau ngày xuất. Để giữ phân bổ các phiếu đã ghi, ghi lùi ngày có thể bị từ chối khi nguồn còn lại đã được dành cho phiếu sau.

## Tiền nạp và số dư

Số dư = khởi tạo + tiền nạp + điều chỉnh + hoa hồng cộng ví − tiền hoàn − giao dịch thực tế + tiền hoàn từ trả/giảm giao dịch. Nhà cung cấp trừ tiền mua; khách hàng trừ tiền bán. Hai chiều và từng công ty tách biệt.

Mặc định không được âm. Chỉ đối tác đã được cho phép công nợ mới sử dụng vượt trả trước. Thay chính sách công nợ cần quyền điều chỉnh và lý do. Kiểm tra số dư theo ngày để ghi lùi ngày không làm âm các ngày sau. Số dư âm biểu thị công nợ, không phải hàng tồn.

Không sửa số dư trực tiếp. Điều chỉnh là chứng từ có lý do, người ghi, thời gian và mã chống trùng. Chi tiết đối tác có lịch sử biến động, số dư chạy và liên kết phiếu. Hoa hồng cộng ví chỉ được tạo qua chức năng chi trả, không tạo bằng phiếu tiền thủ công.

## Hoa hồng khách hàng

Menu có ba tab **Chính sách hoa hồng**, **Tổng hợp hoa hồng**, **Lịch sử chi trả**.

Chính sách chọn công ty, khách hàng hoặc tất cả, sản phẩm/nhà mạng/tất cả điện tử, thời gian hiệu lực, kỳ tháng hoặc khoảng chọn, cơ sở mệnh giá/doanh thu thực tế. Có tỷ lệ cố định, tỷ lệ theo mốc và thưởng thủ công. Mốc hỗ trợ tỷ lệ đạt trên toàn doanh số hoặc lũy tiến từng bậc.

Không cộng dồn chính sách. Ưu tiên khách hàng riêng trước toàn bộ khách; trong cùng mức khách hàng ưu tiên sản phẩm, rồi nhà mạng, rồi tất cả. Cùng phạm vi không được có thời gian hiệu lực chồng nhau. Chính sách đã dùng được ngừng và thay bằng chính sách mới để giữ khả năng tra cứu.

Tổng hợp mặc định tháng, chỉ lấy phiếu xuất đã ghi sổ, trừ trả/giảm, loại hủy. Có chi tiết giao dịch cấu thành. Điều chỉnh thủ công cần lý do và kỳ chưa chốt. **Chốt** lưu snapshot doanh số, chính sách, hoa hồng và điều chỉnh; không thay lịch sử khi sửa chính sách.

Trạng thái: chưa chốt → đã chốt → chi trả một phần → đã chi trả. Chi toàn bộ hoặc một phần bằng cộng số dư khách hàng, tiền mặt hoặc chuyển khoản. Cộng ví tạo đúng một chứng từ liên kết. Chống chi trùng, chốt trùng/chồng kỳ và chi quá phần còn lại.

Hủy hoặc trả hàng sau chốt tạo khoản điều chỉnh tự động riêng theo chính sách snapshot, bù vào kỳ chưa chốt tiếp theo. Không sửa khoản đã chi. Khoản giảm lớn hơn hoa hồng kỳ mới được giữ lại chờ bù, không tạo kỳ chi trả âm. Khoảng báo cáo cắt ngang kỳ đã chốt chỉ hiển thị doanh số/hoa hồng thuộc khoảng; các khoản chi không phân bổ được liên kết về kỳ gốc.

## Báo cáo và Excel

**Báo cáo điện tử** mở báo cáo chung với loại Topup/Pincode. Có thể chuyển sang thẻ giấy, Topup, Pincode hoặc toàn bộ; lọc công ty, thời gian, nhà cung cấp, khách hàng, nhà mạng và sản phẩm.

Tiền mua trong kỳ khác giá vốn của hàng đã bán. Lợi nhuận gộp = doanh thu thực tế − giá vốn thực tế. Lợi nhuận sau hoa hồng = lợi nhuận gộp − hoa hồng tương ứng; chi trả/cộng ví không trừ chi phí lần thứ hai. Khi hợp nhất thẻ giấy, loại doanh số chuyển nội bộ và dùng giá vốn gốc, giữ nguyên nghiệp vụ báo cáo thẻ giấy hiện có.

Nhà cung cấp lọc nguồn nhập/phân bổ FIFO; khách hàng lọc phiếu bán. Tồn và số dư là số đến cuối kỳ, độc lập với doanh số trong kỳ. Tiền thưởng thủ công không có doanh số chưa thể phân bổ cho sản phẩm/nhà cung cấp; báo cáo lọc hẹp sẽ cảnh báo và không trình bày lợi nhuận sau hoa hồng thiếu căn cứ.

Có biểu đồ theo thời gian, công ty, nhà mạng, tỷ trọng loại thẻ và lợi nhuận. Excel theo đúng bộ lọc/quyền, gồm `Doanh số`, `Tồn và nguồn giá vốn`, `Số dư đối tác`, `Điều kiện báo cáo`.

## Quyền và nhật ký

| Quyền | Công việc |
| --- | --- |
| electronic.view / electronic.export | Xem nghiệp vụ / xuất Excel điện tử |
| electronic.edit | Danh mục, bảng giá, phiếu nháp, phiếu nạp |
| electronic.confirm / electronic.cancel | Ghi sổ / hủy phiếu đã ghi sổ |
| electronic.rate / electronic.adjust | Sửa chiết khấu / trả, giảm, điều chỉnh tiền và công nợ |
| commission.view / commission.policy | Xem hoa hồng / cấu hình chính sách |
| commission.adjust / commission.close / commission.pay | Điều chỉnh / chốt / chi trả |

Quản trị viên có đầy đủ quyền. Không tự cấp quyền mới cho nhân viên. Từng quyền gắn với công ty. Báo cáo thẻ giấy tiếp tục áp dụng `report`, `cost`, `profit`, `stock`; Excel không tiết lộ giá vốn bị ẩn. Các thao tác ghi dùng POST/CSRF, transaction, khóa ghi chung, rowversion và mã yêu cầu chống trùng. Lưu nhật ký và snapshot trước/sau khi sửa phiếu; chứng từ tài chính không bị xóa trực tiếp.

## Migration và nghiệm thu

`20261216055151_RedesignElectronicDocumentsAndCommissions` thêm đầu phiếu/chi tiết, nhật ký, liên kết danh mục chung, trả hàng và hoa hồng. Migration ánh xạ mỗi giao dịch cũ thành một phiếu đã ghi sổ hoặc đã hủy, giữ ID dòng, tiền, phân bổ và dữ liệu cũ. Không gộp tài khoản giữa công ty. Rollback bị chặn nếu đã phát sinh nghiệp vụ mới cần chuyển đổi.

Theo chỉ dẫn mới, migration đã áp dụng vào database hiện có `localhost/NhatTanCard_DB` sau khi sao lưu và đối chiếu dữ liệu; bản mới chạy tại `http://127.0.0.1:5081/ElectronicCards`. Không tạo database khác, không upload VPS, không migrate ở startup. Bản SQL rà soát nằm tại `artifacts/redesign-migration-review.sql`; xem [kiểm thử](KIEM_THU.md) và [báo cáo nghiệm thu](NGHIEM_THU_DIEN_TU.md) để phân biệt kiểm tra SQL thật với kiểm thử ngoại tuyến. Không chạy web demo RAM.
