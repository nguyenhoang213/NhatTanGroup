# Nhân viên thử việc — 09/12/2026

## Chức năng đã triển khai

- Hồ sơ ứng viên ở trạng thái đã tuyển dụng có thao tác **Chuyển thử việc**. Chọn họ/tên, giới tính, chi nhánh, phòng ban, chức vụ và ngày bắt đầu; ngày kết thúc dự kiến tùy chọn.
- Tạo đúng một nhân viên thử việc, giữ liên kết với ứng viên. Sao chép thông tin cá nhân, địa chỉ và snapshot địa chỉ, học vấn, ảnh, CV. Tệp ứng viên gốc được giữ nguyên; bản sao đặt tại `PrivateUploads/Recruitment`, phục vụ qua action có phân quyền.
- Không tự tạo tài khoản, hợp đồng hoặc mức lương. Không tự chuyển chính thức khi đến ngày kết thúc dự kiến.
- Menu **Nhân viên thử việc** dưới Nhân viên: tìm kiếm, lọc chi nhánh/trạng thái, phân trang, xuất Excel, xem hồ sơ và xác nhận chính thức.
- Xác nhận chính thức yêu cầu ngày hiệu lực không sau hôm nay/không trước thử việc và ghi chú đánh giá. Giữ nguyên mã nhân viên, hồ sơ, tài liệu, ngày thử việc và lịch đã xếp; lưu audit nghiệp vụ.
- Trang sắp xếp lịch hiện tại có **div Lịch thử việc dưới bảng Lịch nhân viên**. Cùng bộ lọc/khoảng ngày, thao tác phân ca/lưu nháp/gửi duyệt/công khai. Sau xác nhận chính thức, nhân viên chuyển lên bảng lịch chính ở lần tải lại; không chuyển hoặc tạo lại bản ghi lịch.
- Dữ liệu nhân viên cũ giữ giai đoạn `Existing=0`, vẫn trong danh sách Nhân viên, không suy diễn lịch sử thử việc.

## Dữ liệu và phân quyền

Migration `20261208164236_AddCandidateProbationConversion` **đã áp thành công lên HRM_DB**. Chỉ thêm 9 cột ở Employees/CandidateApplicants, 2 check constraint, unique filtered index và FK Restrict. Không seed, cấp quyền, xóa bảng hoặc sửa lịch sử nghiệp vụ. SQL sinh ra tại `artifacts/candidate-probation/migration.sql`.

Tái sử dụng `Candidates.View/Edit` và `Employees.Create` theo phạm vi nguồn/đích khi chuyển; `Employees.View/Edit` khi xác nhận. File riêng kiểm quyền xem hồ sơ hoặc đúng chủ sở hữu. Giữ CSRF, RowVersion, transaction Serializable, bảo vệ chức vụ có quyền toàn công ty, audit và chống chuyển lặp. Ứng viên đã chuyển không được xóa hoặc đổi khỏi trạng thái đã tuyển; nhân viên còn liên kết nguồn không được xóa.

## Kết quả kiểm tra

| Bộ kiểm tra | Kết quả |
| --- | --- |
| Release build website | 0 lỗi, 0 cảnh báo |
| Authorization V2/nghiệp vụ, RAM | 529 đạt, không mở SQL; thêm kiểm ứng viên chưa gắn chi nhánh và chức vụ được bảo vệ |
| MVC/Identity/CSRF và luồng hệ thống, RAM | 747 đạt, 0 lỗi, 2 giới hạn provider; 48 controller; gồm hồi quy biểu mẫu tăng ca cũ và trừ phút nghỉ |
| Nghiệp vụ lịch làm việc | 83 đạt |
| Nghiệp vụ chấm công offline | 150 đạt |
| Giao diện thử việc, Razor/Edge | 30 đạt, 1366/390 px; chia bảng, picker, lưu nháp, chuyển bảng sau chính thức, form và CSRF |
| Giao diện hồi quy lịch/duyệt/bản tin/cá nhân | 46 đạt |
| SQL chỉ đọc, tài khoản hiện có | 77 đạt, 13 không được cấp quyền, 0 lỗi; interceptor chặn ghi SQL |
| Website Development thực | Đăng nhập, trang cơ bản, quyền, CSRF, đăng xuất đạt; chạy bản Release mới tại localhost:7191/5058 |

Log/ảnh trong `artifacts/candidate-probation`. EF xác nhận không có thay đổi model so với migration cuối; danh sách migration không còn pending. Đã sửa thêm chú thích lịch bị co thành cột chữ trên mobile. Phần thử việc hoàn thành 100% trong phạm vi triển khai và kiểm tra mô tả ở đây; không dùng tỷ lệ này để thay nghiệm thu ghi/đồng thời SQL thật.

Các kiểm tra ghi nghiệp vụ trên là RAM, không thay thế kiểm thử transaction/đồng thời SQL bằng bản ghi thật. Không tạo nhân viên/ứng viên/lịch thử trong HRM_DB. Không kiểm kết nối máy chấm công theo yêu cầu vì toàn bộ máy offline. Không publish Production, không sửa ISUP Worker. Working tree còn các thay đổi từ đợt trước; không reset hoặc loại bỏ chúng.

Rà soát mobile toàn hệ thống theo yêu cầu bổ sung: [BAO_CAO_MOBILE_2026-12-09.md](BAO_CAO_MOBILE_2026-12-09.md). Kết quả và ảnh tại `artifacts/mobile-review-20261209`.
