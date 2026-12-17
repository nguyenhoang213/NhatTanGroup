# Chiết khấu và hoa hồng thẻ giấy

- `Discount.BaseRate`: chiết khấu thật để tính tiền hàng.
- `Discount.Rate`: chiết khấu bù, để trống thì dùng chiết khấu thật. Các mức cũ được giữ nguyên ở cột này.
- Khi chưa thiết lập chiết khấu thật, giữ cách tính cũ bằng mức bù hiện có. Số 0 khác với ô trống.
- Chiết khấu bù cao hơn chiết khấu thật tạo phần hoa hồng chênh lệch; không cộng hai tỷ lệ với nhau.
- Phiếu nhập ghi tiền hàng theo chiết khấu thật và hoa hồng nguồn nhập riêng. Tiền thực trả = tiền hàng − hoa hồng nguồn nhập.
- Lô tồn lưu riêng giá vốn thật và hoa hồng nguồn nhập. Báo cáo ghi nhận hoa hồng nguồn nhập theo số lượng thực tế đã bán, không đưa toàn bộ hoa hồng của tồn chưa bán vào lợi nhuận.
- Phiếu bán ghi tiền bán theo chiết khấu thật và phần bù trả khách riêng.
- Lợi nhuận cuối = tiền bán − giá vốn thật + hoa hồng nguồn nhập của lượng đã bán − hoa hồng bù trả khách − hoa hồng điện tử dự kiến/đã chốt. Khoản đã chi trả không bị trừ lần thứ hai.
- Trả hàng và đảo phiếu hoàn lại hoa hồng theo chứng từ gốc. Chuyển nội bộ giữ hoa hồng gốc để báo cáo hợp nhất không đếm trùng.
- Migration chỉ thêm dữ liệu và cho phép bỏ trống mức bù. Phiếu đã xác nhận trước migration giữ nguyên giá trị tài chính; không tự tính lại theo cấu hình mới.
- Theo yêu cầu người dùng, localhost áp dụng chiết khấu thật nhập từ Viettel 2,5%, Thu Huyền 2,41% cho Nhật Tân và HLP. Không cập nhật server bên ngoài.
- Theo yêu cầu bổ sung ngày 17/12/2026, đã chuẩn hóa 3 phiếu nhập và 5 phiếu xuất cũ đang có trên localhost. Giữ mức cũ thành chiết khấu bù; cập nhật đồng bộ tiền hàng, giá vốn và hoa hồng trên dòng phiếu, biến động kho và lô sêri. Mỗi phiếu có bản chụp trước/sau trong lịch sử sửa. Tiền thực thu/trả, sêri, số lượng và lợi nhuận cuối không đổi.
- Chiết khấu thật xuất cho Lâm Anh, Ốc Ta, Simaz và Telme là 2,39%; chiết khấu bù là 3,4% ở cả Nhật Tân và HLP.
