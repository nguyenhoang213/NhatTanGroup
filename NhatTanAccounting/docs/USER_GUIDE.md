# Hướng dẫn sử dụng

## Chuẩn bị công ty

Đăng nhập bằng `admin` sau khi chạy seed có chủ đích. Vào Thiết lập để kiểm tra pháp nhân, thêm cơ sở và kỳ. Seed chỉ tạo kỳ của năm hiện tại cho công ty khởi tạo; công ty mới cần tài khoản, kỳ và danh mục riêng. Cây tài khoản có thể mở rộng trước khi phát sinh chứng từ. Nhóm Category quyết định cách lên báo cáo; cấu hình cẩn thận và giữ nguyên khi đã sử dụng.

Tạo quỹ tiền mặt và tài khoản ngân hàng trong Danh mục. Khi chỉ có một quỹ / ngân hàng hợp lệ, bảng nhập tự xác định ở backend; khi nhiều quỹ, chọn từng bên dòng. Cấp quyền cho vai trò trong Phân quyền: View không tự bao gồm Create, Edit, Approve, Post, Unpost, Export hoặc Lock. Người chỉ có quyền cơ sở phải chọn cơ sở trước khi xem danh sách / báo cáo. Vai trò `SystemAdmin` dành cho quản trị tin cậy toàn hệ thống.

## Chứng từ

Chọn công ty / cơ sở ở header, mở phân hệ và chọn nghiệp vụ. Bộ tài khoản mặc định chỉ hỗ trợ nhập nhanh; kế toán chịu trách nhiệm chọn đúng tài khoản theo nghiệp vụ. Điền số, ngày và đối tượng, nhập các dòng Nợ / Có, số tiền, cơ sở và khoản mục. Có thể gắn phòng ban để phân bổ lương, gắn AssetId để theo dõi tài sản, hàng / kho / số lượng để cập nhật tồn.

Tab di chuyển ô; Enter chuyển cùng cột xuống dòng dưới, tự thêm dòng khi cần. Nút sao chép / xóa ở cuối dòng; thanh tổng tính đủ 4 chữ số thập phân. Dán nhiều ô Excel vào ô đang đứng theo đúng thứ tự cột bảng; tài khoản và danh mục nhận mã hoặc tên đang có. Dán số không có dấu phân cách hàng nghìn, dùng dấu chấm cho phần lẻ. Nút tạo nhanh đối tượng hoặc khoản mục / hàng / kho lưu danh mục vào backend rồi cập nhật lựa chọn.

Lưu nháp trước, gửi duyệt, người có Approve duyệt, người có Post ghi sổ. Công ty không dùng duyệt có thể Post trực tiếp nháp. Sau khi ghi sổ không sửa trực tiếp; dùng bỏ ghi sổ trong kỳ mở hoặc tạo nháp đảo. Chứng từ đảo phải được duyệt / ghi sổ riêng; hệ thống kiểm tra giữ nguyên số và chiều đối ứng gốc. Người duyệt vẫn cần View để truy cập màn hình.

## Các nghiệp vụ

| Nghiệp vụ | Cách thực hiện |
| --- | --- |
| Thu / chi tiền | Phiếu thu / chi trong Tiền mặt hoặc Ngân hàng; chọn quỹ / ngân hàng ở mỗi bên tài khoản tiền. |
| Chuyển giữa hai quỹ / ngân hàng cùng cơ sở | Cùng tài khoản Nợ / Có, chọn hai quỹ khác nhau. |
| Chuyển giữa các cơ sở | Hai dòng qua tài khoản trung gian (ví dụ 138): Nợ trung gian / Có tiền tại nguồn; Nợ tiền / Có trung gian tại đích. Cần quyền trên cả hai cơ sở. |
| Kiểm kê quỹ | Xem sổ quỹ, đối chiếu thực đếm; lập chứng từ kiểm kê điều chỉnh phần chênh với tài khoản xử lý thích hợp, đính kèm biên bản. Chưa có bảng mệnh giá tự tính chênh. |
| Mua / bán, trả hàng, chiết khấu | Chọn loại chứng từ tương ứng và nhập các dòng kế toán. Dòng hàng có thể mang kho / số lượng; doanh thu và giá vốn là các dòng độc lập. Chưa có bộ tính đơn giá / thuế / chiết khấu tự động theo hợp đồng. |
| Thanh toán / công nợ | Chọn cùng đối tượng và điền ID chứng từ gốc trong `ID CT đối trừ`; chỉ dùng chứng từ gốc đã ghi sổ. Không ghi vượt số còn lại. Báo cáo công nợ có ID, hạn và tuổi nợ. |
| Kho | Số lượng dương nhập, âm xuất; gắn hàng và kho. Giá trị dòng phải khớp giá bình quân khi xuất. Chuyển kho dùng hai dòng qua tài khoản trung gian. Kiểm kê nhập điều chỉnh số chênh sau đối chiếu thực đếm. |
| Tạm ứng | Hạch toán 141 theo nhân viên, hoàn ứng / quyết toán đối trừ vào ID chứng từ tạm ứng. Xem nhóm tài khoản 141 trong sổ chi tiết / báo cáo công nợ. |
| Tiền lương | Tiếp nhận nháp từ dữ liệu đã duyệt (mẫu JSON HRM), kiểm tra, phân bổ từng cơ sở / phòng ban, hạch toán 642 / 334; thanh toán 334 / 112. Chưa nhận dữ liệu HRM thật. |
| Tài sản / công cụ | Tạo hồ sơ, lập chứng từ ghi tăng có chọn tài sản ở cuối dòng, sau đó tạo nháp phân bổ theo tháng. Ghi sổ từng nháp; không lặp tháng. Điều chuyển hồ sơ thay đổi nơi phân bổ tương lai; muốn chuyển giá trị giữa cơ sở phải có chứng từ điều chuyển riêng. |
| Thanh lý | Lập chứng từ ghi giảm / xử lý hao mòn và thu thanh lý, chọn tài sản ở dòng liên quan; ngừng phân bổ hồ sơ khi phù hợp. |
| Số dư đầu kỳ | Lập chứng từ Opening cân đối bằng nhiều dòng với tài khoản vốn / đối ứng phù hợp, gắn đối tượng / hàng / quỹ để chi tiết số dư. |
| Kết chuyển | Kế toán tổng hợp → Tự động lập nháp kết chuyển; chọn cơ sở, khoảng ngày và số chứng từ, có tài khoản 911 / 421. Kiểm tra rồi duyệt / ghi sổ. |
| Ngân sách | Thiết lập công ty / cơ sở, khoản mục, khoảng thời gian và kế hoạch. Báo cáo chỉ so sánh ngân sách nằm trọn trong khoảng đang lọc; báo vượt khi Actual > Planned. |

## Excel, ngân hàng và báo cáo

File nhập chứng từ là một chứng từ nháp, tối đa 500 dòng, dùng mẫu tải tại danh sách; chưa chia nhiều chứng từ trong một workbook. Danh mục dùng file xuất làm mẫu, nhập mới mã chưa có. Nhập sao kê tại Ngân hàng → Sao kê & đối soát, mã tham chiếu duy nhất theo ngân hàng / công ty. Chọn ID chứng từ đã ghi sổ đúng ngân hàng, cơ sở và số tiền để đối soát. Bỏ đối soát trước khi bỏ ghi sổ chứng từ.

Bộ lọc từ / đến ngày hỗ trợ khoảng tháng, quý và năm; header có bộ chọn kỳ. Báo cáo kết quả có kỳ trước cùng độ dài và cùng kỳ năm trước. Sổ cái lọc tài khoản, sổ quỹ / ngân hàng lọc quỹ. Nợ dương / Có âm trong các cột số dư dạng thuần; bảng cân đối tài khoản tổng Nợ = Có. In bằng trình duyệt hoặc xuất XLSX.

Báo cáo tập đoàn chỉ lấy công ty được cấp quyền Reports toàn công ty, không chọn cơ sở. Đánh dấu loại trừ nội bộ khi cần; cần nhập Company đối ứng và mã cặp ở chứng từ hai bên, khớp ngày / tổng số tiền. Báo cáo chưa đối chiếu tự động cặp liên cơ sở trong một pháp nhân; các bút toán trung gian cần cân và đối chiếu trên sổ.

Giao diện có thể cài dưới dạng PWA. Ngoại tuyến chỉ hiển thị trang mất kết nối, không cho lưu nghiệp vụ để tránh xung đột / sai số liệu. Dữ liệu demo được đánh dấu rõ và mất khi khởi động lại.
