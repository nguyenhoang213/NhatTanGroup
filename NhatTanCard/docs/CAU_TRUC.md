# Cấu trúc NhatTanCard

NhatTanCard là một ứng dụng ASP.NET Core MVC `net10.0` với EF Core, SQL Server và ASP.NET Core Identity. Dữ liệu nghiệp vụ nằm trong database `NhatTanCard_DB`.

Phân hệ Topup/Pincode và hoa hồng dùng `ElectronicCards`, `ElectronicDocuments`, `ElectronicReturns`, `ElectronicWallets`, `ElectronicCommissions`; `BusinessReports` tổng hợp hai phân hệ. Tài liệu nghiệp vụ và migration: [THE_DIEN_TU.md](THE_DIEN_TU.md); kết quả và giới hạn nghiệm thu: [NGHIEM_THU_DIEN_TU.md](NGHIEM_THU_DIEN_TU.md).

| Thư mục | Nội dung |
| --- | --- |
| Controllers | Danh mục, tài khoản, chứng từ, tồn kho, tra cứu, báo cáo |
| Models, ViewModels | Thực thể và dữ liệu nhận từ biểu mẫu |
| Views, wwwroot | Razor, giao diện, biểu đồ và xử lý biểu mẫu |
| Services | Nghiệp vụ dải sêri, phân quyền, tổng hợp SQL, xuất chứng từ |
| Data, Migrations | DbContext, khởi tạo và lược đồ SQL Server |
| tests | Nghiệm thu nghiệp vụ và màn hình |

## Sêri và chứng từ

Danh tính một thẻ gồm nhà mạng, độ dài và chuỗi sêri. Giữ nguyên số 0 đầu. Mỗi dải dùng hai chuỗi chữ số cùng độ dài, tối đa 38 chữ số. Giới hạn 500 dải mỗi phiếu và 1.000.000.000.000 thẻ mỗi dải. Số lượng được tính bằng số nguyên `BigInteger`.

`CardRange` lưu các khoảng hiện tại. Khoảng có thể thuộc công ty hoặc đã ra khỏi kho. `Movement` ghi các lần thay đổi quyền sở hữu, liên kết về phiếu nhập gốc và lưu giá vốn trước/sau giao dịch. Khi xuất một phần, khoảng được tách ngay trong transaction. Phiếu chuyển sinh cặp xuất/nhập liên kết và cập nhật cả hai công ty trong cùng transaction. Sau khi xác nhận, chứng từ có thể được điều chỉnh bằng phiếu trả hàng hoặc đảo giao dịch nếu các dải còn đủ điều kiện.

`sp_getapplock` tuần tự hóa thao tác ghi kho theo từng database. Việc kiểm tra và ghi dải chạy trong cùng transaction. Phiếu nháp dùng `rowversion` để phát hiện dữ liệu cũ. SQL dùng collation nhị phân cho sêri và index theo nhà mạng, khoảng, công ty, ngày và lô.

## Giá và quyền

Tiền dùng `decimal`. Chiết khấu có tối đa bốn chữ số thập phân. Giá vốn đơn vị giữ tối đa sáu chữ số. Tổng tiền làm tròn hai chữ số theo quy tắc nửa đơn vị ra xa 0. Báo cáo cộng giá trị chi tiết rồi làm tròn tổng.

Doanh số riêng một công ty gồm giao dịch chuyển ra của công ty đó. Tổng hợp tất cả công ty loại doanh số chuyển nội bộ và dùng giá gốc cho giá vốn hàng bán và giá trị tồn. Công ty nhận dùng giá chuyển làm giá vốn riêng. Phiếu trả hàng và đảo giao dịch bù trừ theo giao dịch gốc.

Identity quản lý đăng nhập. Mỗi quyền nhân viên gắn với một công ty. Quản trị viên khởi tạo quản lý toàn hệ thống và tạo công ty. Tệp đính kèm được lưu trong SQL Server và tải qua endpoint kiểm tra quyền chứng từ.

