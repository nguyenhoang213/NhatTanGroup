# Quản lý tài liệu

Phân hệ lưu văn bản, biểu mẫu và tài liệu nội bộ tại `/Documents`, tích hợp menu và Authorization V2 hiện có.

## Sử dụng

Danh sách có cây **Toàn bộ → Chi nhánh → Phòng ban**. Toàn bộ hiển thị tài liệu được phép xem; chọn chi nhánh bao gồm tài liệu chung của chi nhánh và mọi phòng ban bên trong, chọn phòng ban chỉ lấy đúng cặp chi nhánh/phòng ban. Số lượng trên cây theo cùng từ khóa và trạng thái đang chọn. Bộ lọc tổ chức được giữ khi tìm kiếm, đổi trạng thái và phân trang; tạo thư mục từ nhánh đang chọn sẽ điền sẵn đơn vị.

Chỉ chi nhánh **Văn phòng** có cấp phòng ban; các chi nhánh khác hiển thị trực tiếp tài liệu, không có nhánh con phòng ban. Dùng cấu hình `Branch.WorkScope` hiện có: Văn phòng đang là `Department`, 15 chi nhánh còn lại là `Branch`; không gắn cứng mã, tên hay ID đơn vị. Form thư mục chỉ cho chọn phòng ban khi chọn Văn phòng, tự bỏ lựa chọn phòng ban khi chuyển sang đơn vị khác; máy chủ cũng kiểm cấu hình này khi lưu. Tài liệu phân loại theo đơn vị của thư mục chứa nó. Nhánh đang hoạt động chưa có tài liệu vẫn hiển thị số 0; nhánh không còn hoạt động được giữ khi có thư mục thuộc phạm vi. Bổ sung cây này không thay đổi lược đồ hay di chuyển dữ liệu/tệp.

1. Mở **Quản lý tài liệu → Thư mục**, tạo thư mục và chọn chi nhánh/phòng ban phù hợp với phạm vi tài khoản.
2. Chọn **Tải tài liệu lên**, nhập tên, số/ký hiệu, ngày ban hành, mô tả và chọn thư mục/tệp.
3. Tìm theo tên, số/ký hiệu, mô tả hoặc tên tệp; lọc thư mục, trạng thái và phân trang 25/50/100 dòng. Tìm kiếm hiện áp dụng metadata/tên tệp.
4. Mở chi tiết để tải phiên bản được phép xem. Chỉnh sửa thông tin hoặc tải tệp mới để tạo phiên bản tiếp theo; các tệp trước không bị ghi đè.
5. **Lưu trữ** đưa tài liệu khỏi danh sách đang sử dụng; có thể xem lại và khôi phục ở danh sách đã lưu trữ. Chỉ lưu trữ thư mục khi không còn tài liệu đang sử dụng; khôi phục thư mục trước khi khôi phục tài liệu bên trong.

Mỗi tệp tối đa 20 MiB. Hỗ trợ PDF, DOC/DOCX, XLS/XLSX, PPT/PPTX, TXT, CSV, PNG, JPG/JPEG và ZIP. Máy chủ kiểm kích thước thực, tên và dấu hiệu định dạng; Office Open XML được kiểm container và từ chối macro. Tệp luôn tải xuống dạng attachment, không phục vụ bằng URL tĩnh công khai.

## Phân quyền

| Quyền | Hành vi |
| --- | --- |
| `Documents.View` | Xem danh sách, thư mục và thông tin tài liệu trong phạm vi. |
| `Documents.Create` | Tạo tài liệu mới trong thư mục được phép. |
| `Documents.Edit` | Sửa metadata, chuyển giữa thư mục được phép và thêm phiên bản. |
| `Documents.Archive` | Lưu trữ/khôi phục tài liệu, giữ tệp và phiên bản. |
| `Documents.Download` | Tải tệp của phiên bản thuộc tài liệu được phép xem. |
| `Documents.ManageFolders` | Tạo, sửa, lưu trữ/khôi phục thư mục trong phạm vi. |

Các quyền thao tác đều phụ thuộc `Documents.View`. Scope sử dụng chính cơ chế V2: toàn công ty, chi nhánh mình, phòng ban trong chi nhánh mình, các chi nhánh được chọn hoặc bản thân theo nhân viên tạo thư mục. Scope được kiểm lại tại service cho truy vấn, tải tệp theo ID phiên bản, nguồn và đích khi chuyển thư mục. Phân loại chi nhánh/phòng ban không tự cấp quyền cho tài khoản.

Không cấp grants hoặc quyền mặc định tự động khi thêm module. SuperAdmin quản lý quyền qua trang phân quyền hiện có. Thay đổi đơn vị thư mục áp dụng cho toàn bộ tài liệu bên trong và có audit.

## Dữ liệu và vận hành

- Ba bảng mới: `CompanyDocumentFolders`, `CompanyDocuments`, `CompanyDocumentVersions`; FK Restrict, RowVersion cho thư mục/tài liệu và chỉ mục duy nhất số phiên bản trong mỗi tài liệu.
- Thao tác ghi dùng transaction SQL, kiểm RowVersion và ghi AuditLogs metadata trước/sau. Lịch sử phiên bản bất biến qua giao diện; không có thao tác xóa vật lý tệp đã lưu.
- Tệp mặc định ở `PrivateUploads/Documents`; tên vật lý GUID opaque `.bin`, tên gốc chỉ là metadata. Có thể đặt `Documents:StoragePath` ngoài publish; cấu hình nằm trong wwwroot bị từ chối.
- Production dùng `/var/lib/quanlynhansu/data/PrivateUploads/Documents` qua cấu hình ngoài thư mục publish. Không cấu hình Nginx alias vào đây.
- Khi lỗi trước bước commit, chỉ dọn tệp vừa tạo. Nếu mất xác nhận commit, giữ tệp để đối chiếu thay vì có nguy cơ xóa tệp đã được SQL tham chiếu.
- Migration nguồn: `20261213003148_AddCompanyDocuments`, chỉ thêm ba bảng cùng metadata sáu quyền và năm quan hệ phụ thuộc. Không seed/grant, không thay các bảng nghiệp vụ cũ.

**Đã áp migration này vào HRM_DB ngày 13/12/2026 theo yêu cầu tạo dữ liệu test.** Đã có sáu tài liệu mẫu và kiểm đọc/tải tệp qua SQL/web thật; xem [dữ liệu test](DU_LIEU_TEST_20261213.md). Chưa triển khai VPS. Không tự cấp grants cho tài khoản khác; Startup giữ kiểm pending migration, không tự nâng cấp database.

## Kiểm tra

- 40 ca mới trong bộ Authorization V2: CRUD metadata, lưu phiên bản, tải bản cũ, archive/restore, scope chi nhánh/phòng ban/bản thân, thu hồi quyền, RowVersion, giả định dạng, kích thước, path traversal, giữ tệp và audit. Tổng bộ: 655 đạt.
- MVC/Razor/Identity/CSRF chạy RAM trên Ubuntu 24.04: 799 đạt, 0 lỗi, 2 giới hạn provider của bộ kiểm tra chung. Có multipart upload, download byte thực, attachment/no-store/nosniff, HTML encoding, cấm ID khác nhánh, không có quyền và CSRF.
- Các kiểm tra này không ghi HRM_DB hoặc thay thế nghiệm thu đồng thời SQL/di chuyển dữ liệu thật.

Mã chính: `Controllers/DocumentsController.cs`, `Services/CompanyDocumentService.cs`, `Services/CompanyDocumentStorage.cs`, `Models/CompanyDocument.cs`, `Data/ApplicationDbContext.CompanyDocuments.cs`, `Views/Documents/` và `wwwroot/js/documents.js`.
