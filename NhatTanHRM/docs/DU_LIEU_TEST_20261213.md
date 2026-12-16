# Dữ liệu test đã thêm — 13/12/2026

## Trạng thái hiện tại: đã xóa theo yêu cầu

Ngày 13/12/2026, người dùng yêu cầu xóa dữ liệu test để chuẩn bị chuyển SQL lên VPS. Đã đối chiếu đúng ID trong báo cáo tạo và audit `CreateTestData`, kiểm tra tham chiếu rồi xóa trong transaction: **26 bản ghi mẫu** (4 ứng viên, 3 loại hợp đồng, 3 hợp đồng, 4 công việc, 3 bản tin, 3 thư mục và 6 tài liệu), **8 phiên bản/tệp tài liệu**, các liên kết/học vấn ứng viên, checklist và lịch sử thuộc công việc mẫu. Không xóa bằng tiền tố hàng loạt; truy vấn tiền tố sau thao tác chỉ để xác nhận không còn các bản ghi mẫu của batch này.

Giữ **HCNS, Tài chính kế toán, Kinh doanh** là danh mục sử dụng theo yêu cầu; giữ 135 nhân viên, 16 chi nhánh, 2 tài khoản, 92 migration history. Không xóa AuditLogs: giữ 3.830 dòng cũ và thêm 26 audit `DeleteTestData`, tổng 3.856 tại thời điểm dọn. Thư mục lưu tệp mẫu đã rỗng; không xóa thư mục hoặc đổi cấu hình storage. Không backup/restore hoặc triển khai VPS.

SQL Server nguồn đang dừng lúc bắt đầu. Đã bật WSL để khôi phục địa chỉ listener `172.26.32.1`, rồi bật MSSQLSERVER bằng quyền Administrator; không sửa cấu hình SQL. Công cụ dọn: `tools/sample-data/remove_requested_samples.ps1`; báo cáo kết quả: `artifacts/sample-data/removed-20261213.json`. Các báo cáo tạo/kiểm thử và nội dung bên dưới là lịch sử trước dọn. Không chạy lại `Program.cs --apply`, `--verify` hay các kiểm thử phụ thuộc dữ liệu mẫu trên HRM_DB sau lần dọn này.

Theo yêu cầu trực tiếp của người dùng, đã thêm dữ liệu vào **HRM_DB hiện hữu trên Windows**, không tạo database khác, nhân viên hoặc chi nhánh mới. Không gán lại phòng ban hay sửa hồ sơ nhân viên hiện có.

## Dữ liệu

| Nhóm | Số lượng | Nhận diện/trạng thái |
| --- | --- | --- |
| Phòng ban | 3 | HCNS (mã HCNS, ID 6); Tài chính kế toán (TCKT, ID 7); Kinh doanh (KD, ID 8). |
| Loại hợp đồng mẫu | 3 | Mã TEST261213-CT1 đến CT3; tên có [TEST]. |
| Ứng viên giả | 4 | TEST261213-UV01 đến UV04; trạng thái Mới/Sàng lọc/Phỏng vấn/Đề nghị tuyển, chưa chuyển thành nhân viên. Có học vấn giả và liên kết chi nhánh hiện hữu. |
| Hợp đồng mẫu | 3 | TEST-20261213-HD-01 đến HD-03, tất cả Draft; số tiền giả, chưa có hiệu lực, không phải bảng lương. |
| Công việc mẫu | 4 | TEST-20261213-CV-01 đến CV-04; tạm dừng, riêng tư, không hạn/ngày bắt đầu/tự thông báo. Có 8 mục checklist. |
| Bản tin mẫu | 3 | Tiêu đề bắt đầu [TEST 20261213], tất cả nháp, chưa công khai/gửi thông báo. |
| Thư mục tài liệu | 3 | HCNS, Tài chính kế toán và Kinh doanh; tên có [TEST 20261213], gắn chi nhánh hiện hữu và phòng ban mới. |
| Tài liệu mẫu | 6 | TEST-20261213-TL-01 đến TL-06; 5 đang sử dụng, 1 đã lưu trữ. |
| Tệp/phiên bản tài liệu | 8 | TXT, DOCX, XLSX, CSV thật có nội dung giả; 2 tài liệu có v1/v2 để thử lịch sử, giữ tải được bản cũ. |

Hợp đồng và công việc mẫu liên kết **nhân viên hiện hữu ID 1014**, được chọn từ tài khoản đang hoạt động có liên kết nhân viên. Không tạo tài khoản, nhân viên hoặc thay liên kết tài khoản. Công việc riêng tư chỉ hiện cho tài khoản liên kết phù hợp; SuperAdmin chưa gắn nhân viên không được vượt ranh giới riêng tư.

Các bản ghi gốc mới có audit `CreateTestData`, batch `TEST-20261213`. ID từng bản ghi được lưu trong `artifacts/sample-data/created-20261213.json`. Phòng ban là danh mục tạo đúng tên người dùng yêu cầu; các dữ liệu mô phỏng khác có TEST trong tên/mã/ghi chú. Không dùng dữ liệu mẫu làm dữ liệu nghiệp vụ chính thức.

## Schema và tệp

Đã áp riêng migration `20261213003148_AddCompanyDocuments` để lưu tài liệu mẫu; không áp lại migration cũ hoặc cấp grants. HRM_DB hiện **92 migration history, không còn pending** ở lần đối chiếu này. Không backup/restore, tạo database mới hay triển khai VPS.

Tệp mẫu lưu ngoài publish ở:

```text
C:\Users\hoang\AppData\Local\NhatTanHRM\DevelopmentData\Documents
```

Windows Development đọc đường dẫn qua User Secrets `Documents:StoragePath`; Linux Development dùng cùng thư mục qua đường dẫn `/mnt/c/...` trong cấu hình riêng ngoài repo. Không có tệp mẫu hoặc bí mật trong mã nguồn/Git.

## Kiểm chứng thực tế

- Nhân viên: **135 trước / 135 sau**. Chi nhánh: **16 trước / 16 sau**.
- Transaction chỉ thêm bản ghi; có khóa chống chạy trùng và kiểm không có Employee/Branch ở trạng thái Added/Modified/Deleted.
- Truy vấn service tài liệu trên SQL Server thật đã đọc đúng 5 tài liệu hoạt động, 1 đã lưu trữ và đủ 8 tệp. Kiểm độ dài tệp và tải từng phiên bản thành công.
- Web Development được cập nhật tại **http://localhost:5086**. Worker Linux giữ nguyên PID **6587**; không dừng/chạy lại Worker hoặc cập nhật Production.
- 19 kiểm tra web thật đạt: danh sách phòng ban, loại hợp đồng, ứng viên, hợp đồng, bản tin, thư mục/tài liệu, lưu trữ, lịch sử v1/v2 và tải đủ 8 tệp. File Office tải về có cấu trúc ZIP hợp lệ.
- Smoke các chức năng hiện hữu, đăng nhập/đăng xuất, CSRF và ranh giới tài khoản chưa liên kết nhân viên đều đạt. Không gửi email, thông báo công khai hoặc lệnh thiết bị.

Tìm **TEST** trong các màn hình để nhận diện dữ liệu mô phỏng. Mở `/Documents` để thử tài liệu. Log kết quả tại `artifacts/sample-data/verified-20261213.json`, `live-checks.json` và `dev-web-refresh.json`.

Công cụ thao tác một lần tại `tools/sample-data/`; không gọi từ startup. Không xóa theo tiền tố hàng loạt; nếu có yêu cầu dọn dữ liệu sau này, đối chiếu đúng ID và các tham chiếu phát sinh.
